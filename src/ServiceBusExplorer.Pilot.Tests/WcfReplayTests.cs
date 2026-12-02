using System;
using System.IO;
using System.Linq;
using System.ServiceModel.Channels;
using System.Text;
using System.Threading.Tasks;
using Azure.Core.Amqp;
using Azure.Messaging.ServiceBus;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Pilot.Tests
{
    public class WcfReplayTests
    {
        private const string Target = "queue";
        private const string Endpoint = "sb://example.servicebus.windows.net";
        private const string Connection = "Endpoint=" + Endpoint + ";SharedAccessKeyName=fixture;SharedAccessKey=synthetic";

        [Fact]
        public async Task ReplayOmitsRecoveryPropertiesWithoutChangingTheSource()
        {
            await using var connection = new DesktopServiceBusConnection(Connection);
            var draft = new DesktopMessage(new ServiceBusMessage("payload"));
            draft.Properties["deadletterreason"] = "reason";
            draft.Properties["DEADLETTERERRORDESCRIPTION"] = "description";
            draft.Properties["NServiceBus.Transport.Recovery"] = true;
            draft.Properties["tenant"] = "retained";

            var outbound = connection.PrepareForSend(Target, draft);

            var retained = Assert.Single(outbound.ApplicationProperties);
            Assert.Equal("tenant", retained.Key);
            Assert.Equal("retained", retained.Value);
            Assert.Equal(4, draft.Properties.Count);
            Assert.Equal("reason", draft.Properties["deadletterreason"]);
        }

        [Theory]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public async Task ChangeOnlyTheDestinationOfRecognizedSoap(bool binary, bool same)
        {
            var encoder = binary
                ? new BinaryMessageEncodingBindingElement().CreateMessageEncoderFactory().Encoder
                : new TextMessageEncodingBindingElement(MessageVersion.Default, Encoding.UTF8).CreateMessageEncoderFactory().Encoder;
            var previous = new Uri(Endpoint + "/" + (same ? Target : "from"));
            using var envelope = Message.CreateMessage(MessageVersion.Default, "urn:test", "payload");
            envelope.Headers.To = previous;
            using var encoded = new MemoryStream();
            encoder.WriteMessage(envelope, encoded);
            var bytes = encoded.ToArray();
            var draft = new DesktopMessage(new ServiceBusMessage(BinaryData.FromBytes(bytes)))
            { MessageId = "original", CorrelationId = "correlated" };
            draft.Properties.Add("number", 3);

            await using var connection = new DesktopServiceBusConnection(Connection);
            var outbound = connection.PrepareForSend(Target, draft);
            Assert.Equal(bytes, draft.ToServiceBusMessage().Body.ToArray());
            if (same) Assert.Equal(bytes, outbound.Body.ToArray());
            using var replay = encoder.ReadMessage(outbound.Body.ToStream(), 262144);
            Assert.Equal(new Uri(Endpoint + "/" + Target), replay.Headers.To);
            Assert.Equal("payload", replay.GetBody<string>());
            Assert.Equal("original", outbound.MessageId);
            Assert.Equal("correlated", outbound.CorrelationId);
            Assert.Equal(3, outbound.ApplicationProperties["number"]);
        }

        [Theory]
        [InlineData("<not-soap />")]
        [InlineData("<not-closed")]
        [InlineData("opaque")]
        public async Task PreservesArbitraryDataAndProtectedScope(string body)
        {
            await using var connection = new DesktopServiceBusConnection(Connection + ";EntityPath=" + Target);
            var draft = new DesktopMessage(new ServiceBusMessage(body));
            Assert.Equal(draft.ToServiceBusMessage().Body.ToArray(), connection.PrepareForSend(Target, draft).Body.ToArray());
            Assert.Throws<ArgumentException>(() => connection.PrepareForSend("other", draft));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task PreservesAmqpValueAndSequenceSections(bool sequence)
        {
            await using var connection = new DesktopServiceBusConnection(Connection);
            var body = sequence ? AmqpMessageBody.FromSequence(new[] { new object[] { 3, "payload" } }) : AmqpMessageBody.FromValue("opaque");
            var raw = new AmqpAnnotatedMessage(body);
            var before = raw.ToBytes().ToArray();
            var replay = connection.PrepareForSend(Target, new DesktopMessage(new ServiceBusMessage(raw)));
            Assert.True(before.SequenceEqual(replay.GetRawAmqpMessage().ToBytes().ToArray()));
        }
    }
}
