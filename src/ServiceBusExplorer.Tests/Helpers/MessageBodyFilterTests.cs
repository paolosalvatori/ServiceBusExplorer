using System;
using System.Collections.Generic;
using System.Linq;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Tests.Helpers
{
    public class MessageBodyFilterTests
    {
        [Fact]
        public void DiscoveredPathsDistinguishLiteralKeysAndMatchEveryArrayElement()
        {
            const string body = @"[{""a.b"":{""a'b\\c"":""needle""},""a"":{""b"":""nested""},""Id"":1,""id"":2,"""":3,
                ""items"":[[{""name"":""early""}],[{""name"":""LATE""}]]}]";
            var paths = new HashSet<string>(StringComparer.Ordinal);
            MessageBodyFilterHelper.DiscoverPaths(body, paths);
            foreach (var path in paths)
                Assert.True(MessageBodyFilterHelper.Matches(body, "", path, "", false), path);

            void Check(string path, string value)
            {
                Assert.Contains(path, paths);
                Assert.True(MessageBodyFilterHelper.Matches(body, "", path, value, false));
            }
            Check(@"[*]['a.b']['a\'b\\c']", "needle");
            Check("[*].a.b", "nested");
            Check("[*].Id", "1");
            Check("[*].id", "2");
            Check("[*]['']", "3");
            Check("[*].items[*][*].name", "late");
            Assert.False(MessageBodyFilterHelper.Matches(body, "", "[*].items[*][*].name", "late", true));
            Assert.False(MessageBodyFilterHelper.Matches(body, "", "[*].a.b", "needle", false));
            Assert.False(MessageBodyFilterHelper.Matches(body, "absent", "[*].Id", "1", false));
        }

        [Fact]
        public void PathsOutsideTheSuggestionLimitCanStillBeEntered()
        {
            var last = MessageBodyFilterHelper.MaxSuggestions;
            var body = "{" + string.Join(",", Enumerable.Range(0, last + 1).Select(i => $"\"key{i}\":{i}")) + "}";
            var paths = new HashSet<string>(StringComparer.Ordinal);
            MessageBodyFilterHelper.DiscoverPaths(body, paths);
            Assert.Equal(last, paths.Count);
            Assert.DoesNotContain("key" + last, paths);
            Assert.True(MessageBodyFilterHelper.Matches(body, "", "key" + last, last.ToString(), true));
        }

        [Theory]
        [InlineData("plain TEXT", "text", "", "", true)]
        [InlineData("plain TEXT", "", "id", "", false)]
        [InlineData("{invalid", "INVALID", "", "", true)]
        [InlineData("{invalid", "", "id", "", false)]
        [InlineData("[1,2,3]", "", "[*]", "3", true)]
        [InlineData("{\"when\":\"2026-03-31T21:37:12.345Z\"}", "", "when", "T21:37:12.345Z", true)]
        [InlineData("{\"v\":null}", "", "v", "", true)]
        public void MatchesLoadedContent(string body, string text, string path, string value, bool expected) =>
            Assert.Equal(expected, MessageBodyFilterHelper.Matches(body, text, path, value, false));

        [Fact]
        public void OverBudgetBodiesAreStillEvaluatedAndTheLimitIsReportedOnce()
        {
            var cache = new MessageBodyCache<int>(100);
            var reads = 0;
            string Decode(int n) { reads++; return n == 0 ? "ok" : "beyond limit"; }
            Assert.Equal("ok", cache.Read(0, Decode));
            Assert.Equal("ok", cache.Read(0, Decode));
            Assert.False(cache.TakeLimitWarning());
            Assert.True(MessageBodyFilterHelper.Matches(cache.Read(1, Decode), "beyond", "", "", false));
            Assert.True(cache.TakeLimitWarning());
            Assert.Equal("beyond limit", cache.Read(1, Decode));
            Assert.False(cache.TakeLimitWarning());
            Assert.Equal(3, reads);
        }
    }
}
