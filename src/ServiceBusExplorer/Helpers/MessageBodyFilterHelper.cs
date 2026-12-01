using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ServiceBusExplorer.Helpers
{
    internal static class MessageBodyFilterHelper
    {
        internal const int MaxSuggestions = 512;

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            DateParseHandling = DateParseHandling.None,
            MaxDepth = 64
        };

        private static JToken Parse(string body)
        {
            var text = body?.TrimStart();
            if (string.IsNullOrEmpty(text) || (text[0] != '{' && text[0] != '[')) return null;
            try { return JsonConvert.DeserializeObject<JToken>(text, JsonSettings); }
            catch (JsonException) { return null; }
        }

        internal static bool Matches(string body, string text, string path, string value, bool caseSensitive)
        {
            var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            if (text.Length > 0 && (body == null || body.IndexOf(text, comparison) < 0)) return false;
            if (path.Length == 0) return true;
            var root = Parse(body);
            return root != null && root.SelectTokens(path).Any(match =>
                value.Length == 0 || match.ToString().IndexOf(value, comparison) >= 0);
        }

        internal static void DiscoverPaths(string body, ISet<string> paths)
        {
            var root = Parse(body);
            if (root != null) AddPaths(root, string.Empty, paths);
        }

        private static void AddPaths(JToken token, string path, ISet<string> paths)
        {
            if (paths.Count >= MaxSuggestions) return;
            if (token is JObject obj)
            {
                foreach (var property in obj.Properties())
                {
                    if (paths.Count >= MaxSuggestions) return;
                    var name = property.Name;
                    var simple = name.Length > 0 && name.All(c => char.IsLetterOrDigit(c) || c == '_');
                    var child = simple
                        ? (path.Length == 0 ? name : path + "." + name)
                        : path + "['" + name.Replace("\\", "\\\\").Replace("'", "\\'") + "']";
                    paths.Add(child);
                    AddPaths(property.Value, child, paths);
                }
            }
            else if (token is JArray array)
            {
                var elements = path + "[*]";
                paths.Add(elements);
                foreach (var item in array)
                {
                    if (paths.Count >= MaxSuggestions) return;
                    AddPaths(item, elements, paths);
                }
            }
        }
    }

    // Each loaded list has its own cache. Uncached bodies still participate in the current scan.
    internal sealed class MessageBodyCache<T>
    {
        private readonly Dictionary<T, string> bodies = new Dictionary<T, string>();
        private readonly long limit;
        private long bytes;
        private int exceeded;
        private int reported;

        internal MessageBodyCache(long limit = 64L * 1024 * 1024) => this.limit = limit;

        internal string Read(T message, Func<T, string> decode)
        {
            lock (bodies)
            {
                if (bodies.TryGetValue(message, out var body)) return body;
                body = decode(message) ?? string.Empty;
                // Include an allowance for the key, dictionary entry and string object.
                var cost = 96L + 2L * body.Length;
                if (cost <= limit - bytes)
                {
                    bodies.Add(message, body);
                    bytes += cost;
                }
                else Volatile.Write(ref exceeded, 1);
                return body;
            }
        }

        internal bool TakeLimitWarning() =>
            Volatile.Read(ref exceeded) != 0 && Interlocked.Exchange(ref reported, 1) == 0;
    }
}
