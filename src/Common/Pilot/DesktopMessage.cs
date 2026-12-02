using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json;
using Azure.Core.Amqp;
using Azure.Messaging.ServiceBus;

namespace ServiceBusExplorer.Helpers
{
    /// <summary>An editable desktop projection. Received delivery state belongs to the broker.</summary>
    public sealed class DesktopMessage
    {
        private readonly ServiceBusMessage message;
        private readonly ServiceBusReceivedMessage received;

        internal Newtonsoft.Json.Linq.JObject FileTemplate { get; set; }
        internal string SourceBatchPath { get; set; }

        public DesktopMessage(ServiceBusMessage message)
        {
            this.message = message ?? throw new ArgumentNullException(nameof(message));
        }

        public DesktopMessage(ServiceBusReceivedMessage received)
        {
            this.received = received ?? throw new ArgumentNullException(nameof(received));
            // The SDK strips delivery-only annotations while retaining the original AMQP body kind.
            message = new ServiceBusMessage(received);
        }

        public string MessageId { get => message.MessageId; set => message.MessageId = value; }
        public string Label { get => message.Subject; set => message.Subject = value; }
        public string ContentType { get => message.ContentType; set => message.ContentType = value; }
        public string CorrelationId { get => message.CorrelationId; set => message.CorrelationId = value; }
        public string SessionId { get => message.SessionId; set => message.SessionId = value; }
        public string ReplyTo { get => message.ReplyTo; set => message.ReplyTo = value; }
        public string ReplyToSessionId { get => message.ReplyToSessionId; set => message.ReplyToSessionId = value; }
        public string To { get => message.To; set => message.To = value; }
        public string PartitionKey { get => message.PartitionKey; set => message.PartitionKey = value; }
        public TimeSpan TimeToLive { get => message.TimeToLive; set => message.TimeToLive = value; }
        public long? SequenceNumber => received?.SequenceNumber;
        public DateTime? EnqueuedTimeUtc => received?.EnqueuedTime.UtcDateTime;
        public long Size => message.GetRawAmqpMessage().ToBytes().ToMemory().Length;

        [Browsable(false)]
        public IDictionary<string, object> Properties => message.ApplicationProperties;

        [Browsable(false)]
        public string BodyText
        {
            get
            {
                var body = message.GetRawAmqpMessage().Body;
                if (body.BodyType == AmqpMessageBodyType.Data)
                    return message.Body.ToString();
                if (body.TryGetValue(out var value))
                    return value is string text ? text : JsonSerializer.Serialize(value);
                if (body.TryGetSequence(out var sequence))
                    return JsonSerializer.Serialize(sequence);
                throw new NotSupportedException($"Cannot display AMQP body kind {body.BodyType}.");
            }
            set => message.Body = BinaryData.FromString(value ?? string.Empty);
        }

        public DesktopMessage CopyForSend()
        {
            // Copy every AMQP section, including Value and Sequence bodies, before applying editor changes.
            var source = message.GetRawAmqpMessage();
            var copy = AmqpAnnotatedMessage.FromBytes(source.ToBytes());
            if (source.Header.TimeToLive.HasValue)
            {
                // Serializing a TTL synthesizes timestamps. Keep the editor's original properties.
                copy.Properties.CreationTime = source.Properties.CreationTime;
                copy.Properties.AbsoluteExpiryTime = source.Properties.AbsoluteExpiryTime;
                copy.Header.TimeToLive = source.Header.TimeToLive;
            }
            return new DesktopMessage(new ServiceBusMessage(copy)) { FileTemplate = FileTemplate, SourceBatchPath = SourceBatchPath };
        }

        public ServiceBusMessage ToServiceBusMessage() => message;
    }
}
