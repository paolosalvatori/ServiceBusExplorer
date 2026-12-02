using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Azure.Core.Amqp;
using Azure.Messaging.ServiceBus;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ServiceBusExplorer.Utilities.Helpers;

namespace ServiceBusExplorer.Helpers
{
    /// <summary>Reads Framework display templates and complete AMQP wire messages.</summary>
    public static class DesktopMessageFile
    {
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        public static IReadOnlyList<DesktopMessage> Load(string path)
        {
            if (IsAmqp(path))
            {
                var raw = AmqpAnnotatedMessage.FromBytes(new BinaryData(File.ReadAllBytes(path)));
                return new[] { new DesktopMessage(new ServiceBusMessage(raw)) };
            }

            using var stream = File.OpenText(path);
            using var reader = new JsonTextReader(stream) { DateParseHandling = DateParseHandling.None };
            var root = JToken.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            if (reader.Read()) throw new InvalidDataException("Unexpected content after the message template.");
            if (root is not JArray array) return new[] { ReadTemplate(root) };
            var messages = array.Select(ReadTemplate).ToArray();
            if (messages.Length > 1)
                foreach (var item in messages) item.SourceBatchPath = Path.GetFullPath(path);
            return messages;
        }

        public static void Save(string path, DesktopMessage message)
        {
            ArgumentNullException.ThrowIfNull(message);
            var destination = Path.GetFullPath(path);
            if (string.Equals(destination, message.SourceBatchPath, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Save this individual message under another name to preserve the other messages in the source file.");
            var bytes = IsAmqp(path)
                ? message.ToServiceBusMessage().GetRawAmqpMessage().ToBytes().ToArray()
                : StrictUtf8.GetBytes(WriteTemplate(message).ToString(Formatting.Indented));

            // Finish serialization and write the full temporary file before replacing an existing export.
            var temporary = Path.Combine(Path.GetDirectoryName(destination), Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllBytes(temporary, bytes);
                File.Move(temporary, destination, true);
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        private static bool IsAmqp(string path)
        {
            var extension = Path.GetExtension(path);
            if (string.Equals(extension, ".amqp", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(extension, ".json", StringComparison.OrdinalIgnoreCase)) return false;
            throw new InvalidDataException("Select a Framework JSON message template (.json) or an AMQP message (.amqp).");
        }

        private static DesktopMessage ReadTemplate(JToken token)
        {
            if (token is not JObject data || !data.TryGetValue("body", out var body))
                throw new InvalidDataException("Expected a Service Bus Explorer message template with a body.");
            string text = body.Type switch
            {
                JTokenType.String => (string)body,
                JTokenType.Object or JTokenType.Array => body.ToString(Formatting.None),
                _ => throw new InvalidDataException("The message template body must be a string, JSON object or array.")
            };
            var sdk = new ServiceBusMessage(text);
            if (data.Value<string>("messageId") is string id) sdk.MessageId = id;
            if (data.Value<string>("sessionId") is string session) sdk.SessionId = session;
            if (data.Value<string>("partitionKey") is string partition) sdk.PartitionKey = partition;
            if (data.Value<string>("viaPartitionKey") is string via) sdk.TransactionPartitionKey = via;
            if (data.Value<string>("correlationId") is string correlation) sdk.CorrelationId = correlation;
            if (data.Value<string>("label") is string label) sdk.Subject = label;
            if (data.Value<string>("contentType") is string contentType) sdk.ContentType = contentType;
            if (data.Value<string>("to") is string to) sdk.To = to;
            if (data.Value<string>("replyTo") is string replyTo) sdk.ReplyTo = replyTo;
            if (data.Value<string>("replyToSessionId") is string replySession) sdk.ReplyToSessionId = replySession;
            string ttlText = data.Value<string>("timeToLive");
            if (!string.IsNullOrWhiteSpace(ttlText))
            {
                var ttl = int.TryParse(ttlText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seconds)
                    ? TimeSpan.FromSeconds(seconds) : TimeSpan.Parse(ttlText, CultureInfo.InvariantCulture);
                if (ttl != TimeSpan.MaxValue) sdk.TimeToLive = ttl;
            }

            var scheduleText = data.Value<string>("scheduledEnqueueTimeUtc");
            if (!string.IsNullOrWhiteSpace(scheduleText))
            {
                var time = int.TryParse(scheduleText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var delay)
                    ? DateTimeOffset.UtcNow.AddSeconds(delay)
                    : DateTimeOffset.Parse(scheduleText, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
                if (time > DateTimeOffset.MinValue) sdk.ScheduledEnqueueTime = time;
            }
            if (data["properties"] is JArray properties)
            {
                foreach (var property in properties)
                {
                    var key = (string)property["key"];
                    var type = (string)property["type"];
                    var valueText = (string)property["value"];
                    var value = type == "String" ? valueText : ConversionHelper.MapStringTypeToCLRType(type, valueText);
                    sdk.ApplicationProperties.Add(key, value);
                }
            }
            else if (data["properties"] != null && data["properties"].Type != JTokenType.Null)
                throw new InvalidDataException("The template properties must be an array.");
            return new DesktopMessage(sdk) { FileTemplate = data };
        }

        private static JObject WriteTemplate(DesktopMessage message)
        {
            var sdk = message.ToServiceBusMessage();
            var raw = sdk.GetRawAmqpMessage();
            if (raw.Body.BodyType != AmqpMessageBodyType.Data || !raw.Body.TryGetData(out var chunks))
                throw UnsupportedTemplate();
            var segments = chunks.ToArray();
            if (segments.Length != 1) throw UnsupportedTemplate();
            // The Framework reader ignores transfer-via keys and interprets a schedule as a relative delay.
            if (sdk.TransactionPartitionKey != null || sdk.ScheduledEnqueueTime != DateTimeOffset.MinValue)
                throw UnsupportedTemplate();
            string body;
            try { body = StrictUtf8.GetString(segments[0].Span); }
            catch (DecoderFallbackException) { throw UnsupportedTemplate(); }

            var data = (JObject)message.FileTemplate?.DeepClone() ?? new JObject();
            data["body"] = body;
            data["messageId"] = sdk.MessageId;
            data["sessionId"] = sdk.SessionId;
            data["partitionKey"] = sdk.PartitionKey;
            data["viaPartitionKey"] = sdk.TransactionPartitionKey;
            data["correlationId"] = sdk.CorrelationId;
            data["label"] = sdk.Subject;
            data["contentType"] = sdk.ContentType;
            data["to"] = sdk.To;
            data["replyTo"] = sdk.ReplyTo;
            data["replyToSessionId"] = sdk.ReplyToSessionId;
            // The original Framework template importer accepts an integer TTL in seconds.
            if (sdk.TimeToLive == TimeSpan.MaxValue) data["timeToLive"] = null;
            else if (sdk.TimeToLive.Ticks % TimeSpan.TicksPerSecond == 0 && sdk.TimeToLive.TotalSeconds <= int.MaxValue)
                data["timeToLive"] = (int)sdk.TimeToLive.TotalSeconds;
            else throw UnsupportedTemplate();

            data["scheduledEnqueueTimeUtc"] = null;
            var properties = new JArray();
            foreach (var property in sdk.ApplicationProperties)
            {
                var value = property.Value ?? throw UnsupportedTemplate();
                var type = value.GetType().Name;
                // Use the same CLR conversion as the Framework sender and refuse values its template cannot express.
                var text = value switch
                {
                    DateTime time => time.ToString("O", CultureInfo.InvariantCulture),
                    double number => number.ToString("R", CultureInfo.CurrentCulture),
                    float number => number.ToString("R", CultureInfo.CurrentCulture),
                    _ => Convert.ToString(value, CultureInfo.CurrentCulture)
                };
                if (!Equals(value, ConversionHelper.MapStringTypeToCLRType(type, text))) throw UnsupportedTemplate();
                var original = (data["properties"] as JArray)?.OfType<JObject>()
                    .FirstOrDefault(p => (string)p["key"] == property.Key);
                var row = (JObject)original?.DeepClone() ?? new JObject();
                row["key"] = property.Key;
                row["type"] = type;
                row["value"] = text;
                properties.Add(row);
            }
            data["properties"] = properties;
            // Do not silently discard unrepresented AMQP sections, typed identifiers, or binary metadata.
            var restored = ReadTemplate(data).ToServiceBusMessage().GetRawAmqpMessage();
            if (raw.Header.TimeToLive != restored.Header.TimeToLive ||
                !TemplateComparisonBytes(raw).Span.SequenceEqual(TemplateComparisonBytes(restored).Span))
                throw UnsupportedTemplate();
            return data;
        }

        private static ReadOnlyMemory<byte> TemplateComparisonBytes(AmqpAnnotatedMessage raw)
        {
            // Framework JSON has only a relative TTL, never explicit creation or expiry timestamps.
            if (raw.Properties.CreationTime.HasValue || raw.Properties.AbsoluteExpiryTime.HasValue)
                throw UnsupportedTemplate();
            var wire = raw.ToBytes();
            if (!raw.Header.TimeToLive.HasValue) return wire.ToMemory();

            // The SDK stamps the clock into each wire encoding of a TTL. Compare the relative TTL
            // separately and the other sections without those generated timestamps.
            var copy = AmqpAnnotatedMessage.FromBytes(wire);
            copy.Header.TimeToLive = null;
            copy.Properties.CreationTime = null;
            copy.Properties.AbsoluteExpiryTime = null;
            return copy.ToBytes().ToMemory();
        }

        private static NotSupportedException UnsupportedTemplate() =>
            new NotSupportedException("This message cannot be represented by a Framework JSON template. Save it as .amqp to retain the complete wire message.");
    }
}
