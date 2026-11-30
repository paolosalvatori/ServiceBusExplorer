using System;
using System.IO;
using System.ServiceModel;
using System.ServiceModel.Channels;
using System.Xml;
using Azure.Core.Amqp;
using Azure.Messaging.ServiceBus;

namespace ServiceBusExplorer.Helpers
{
    internal static class WcfReplayEnvelope
    {
        private const int MaxHeaderSize = 256 * 1024;

        internal static void Retarget(ServiceBusMessage outbound, Func<Uri> destination)
        {
            // Value and Sequence bodies can have a text preview that is unrelated to their wire format.
            if (outbound.GetRawAmqpMessage().Body.BodyType != AmqpMessageBodyType.Data) return;
            var body = outbound.Body;
            using var input = body.ToStream();
            MessageEncoder encoder;
            Message envelope;
            try
            {
                encoder = GetReplayEnvelopeEncoder(body);
                if (encoder == null) return;
                envelope = encoder.ReadMessage(input, MaxHeaderSize);
            }
            catch (Exception ex) when (ex is XmlException || ex is CommunicationException ||
                ex is FormatException || ex is ArgumentException || ex is EndOfStreamException)
            {
                // Arbitrary AMQP Data is replayable even when it is not a WCF envelope.
                return;
            }

            using (envelope)
            {
                var originalTo = envelope.Headers.To;
                if (originalTo == null) return;
                var peer = destination();
                if (originalTo == peer) return;

                envelope.Headers.To = peer;
                using var output = new MemoryStream();
                encoder.WriteMessage(envelope, output);
                outbound.Body = new BinaryData(output.ToArray());
            }
        }

        private static MessageEncoder GetReplayEnvelopeEncoder(BinaryData body)
        {
            var bytes = body.ToMemory().Span;
            if (bytes.IsEmpty) return null;
            var first = bytes[0];
            // UTF-8/UTF-16 XML starts with markup, whitespace, a leading zero or a byte-order mark.
            // The WCF decoder still has to recognize the envelope before any bytes are replaced.
            if (first == '<' || char.IsWhiteSpace((char)first) || first == 0 ||
                first == 0xef || first == 0xfe || first == 0xff)
            {
                using var xml = new XmlTextReader(body.ToStream()) { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
                if (!xml.IsStartElement("Envelope", "http://www.w3.org/2003/05/soap-envelope")) return null;
                return new TextMessageEncodingBindingElement(MessageVersion.Default, xml.Encoding)
                    .CreateMessageEncoderFactory().Encoder;
            }

            return new BinaryMessageEncodingBindingElement().CreateMessageEncoderFactory().Encoder;
        }
    }
}
