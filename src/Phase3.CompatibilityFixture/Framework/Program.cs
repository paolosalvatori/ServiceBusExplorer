using System;
using System.IO;
using System.Linq;
using System.ServiceModel.Channels;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using Microsoft.ServiceBus.Messaging;
using ServiceBusExplorer;
using ServiceBusExplorer.Helpers;

internal class Program
{
    const string Endpoint = "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";
    const string Queue = "p3-framework";
    const string SourceAddress = "sb://localhost/phase3-original";
    const string Body = "Phase 3 compatibility marker";
    static readonly byte[] PlainBody = { 0, 1, 127, 255 };
    static readonly MessageEncoder Encoder = new BinaryMessageEncodingBindingElement().CreateMessageEncoderFactory().Encoder;

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length != 2) throw new ArgumentException("Usage: FrameworkProbe [seed|verify|addins] <fixture-dir>");
        Directory.CreateDirectory(args[1]);
        if (args[0] == "seed") Seed(args[1]).GetAwaiter().GetResult();
        else if (args[0] == "verify") Verify(args[1], "pilot").GetAwaiter().GetResult();
        else if (args[0] == "addins") AddIns.Verify();
        else throw new ArgumentException("Unknown command");
        return 0;
    }

    static async Task Seed(string directory)
    {
        var marker = Guid.NewGuid().ToString("N");
        File.WriteAllText(Path.Combine(directory, "replay-id.txt"), marker);
        foreach (var format in new[] { "amqp", "wcf" })
        {
            using var stream = new MemoryStream();
            if (format == "wcf")
            {
                using var soap = Message.CreateMessage(MessageVersion.Default, "urn:phase3:replay", Body);
                soap.Headers.To = new Uri(SourceAddress);
                Encoder.WriteMessage(soap, stream);
            }
            else stream.Write(PlainBody, 0, PlainBody.Length);
            stream.Position = 0;
            using var draft = new BrokeredMessage(stream)
            {
                MessageId = marker + "-" + format, CorrelationId = marker, Label = "phase3"
            };
            draft.Properties["int-marker"] = 42;
            ServiceBusMessage outbound = ServiceBusMessageAdapter.ToReplayMessage(draft);
            File.WriteAllBytes(Path.Combine(directory, "legacy-" + format + ".amqp"),
                outbound.GetRawAmqpMessage().ToBytes().ToArray());
            var received = ServiceBusReceivedMessage.FromAmqpMessage(outbound.GetRawAmqpMessage(), new BinaryData(Guid.NewGuid().ToByteArray()));
            using var row = ServiceBusReceivedMessageAdapter.ToBrokeredMessage(received);
            var helper = new LocalHelper();
            if (await helper.ResubmitMessagesAsync(Queue, new[] { row }, false, CancellationToken.None) != 1)
                throw new Exception("Framework replay failed");
        }
        await Verify(directory, "framework");
    }

    // The tested code is the original replay operation. Direct its transport to the test emulator.
    sealed class LocalHelper : ServiceBusHelper
    {
        public LocalHelper() : base((text, async) => { }) { NamespaceUri = new Uri("sb://localhost/"); }
        public override ServiceBusClient CreateServiceBusClient(bool enableCrossEntityTransactions = false) =>
            new ServiceBusClient(Endpoint);
    }

    static async Task Verify(string directory, string lane)
    {
        var marker = File.ReadAllText(Path.Combine(directory, "replay-id.txt"));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var verifier = new ServiceBusClient(Endpoint);
        await using var receiver = verifier.CreateReceiver(Queue);
        foreach (var format in new[] { "amqp", "wcf" })
        {
            var expectedId = marker + "-" + format;
            var result = await receiver.ReceiveMessageAsync(TimeSpan.FromSeconds(10), timeout.Token);
            if (result == null || result.MessageId != expectedId) throw new Exception("Missing fixture delivery " + expectedId);
            bool valid = result.CorrelationId == marker && result.Subject == "phase3" &&
                Equals(result.ApplicationProperties["int-marker"], 42) &&
                result.GetRawAmqpMessage().Body.BodyType == Azure.Core.Amqp.AmqpMessageBodyType.Data;
            if (format == "amqp") valid &= result.Body.ToArray().SequenceEqual(PlainBody);
            else
            {
                using var soap = Encoder.ReadMessage(result.Body.ToStream(), 65536);
                string destination = soap.Headers.To?.AbsoluteUri;
                string value = soap.GetBody<string>();
                Console.WriteLine(lane + " SOAP destination=" + destination + " body=" + value);
                valid &= soap.Headers.Action == "urn:phase3:replay" && value == Body && soap.Headers.To?.AbsolutePath == "/" + Queue;
            }
            await receiver.CompleteMessageAsync(result, timeout.Token);
            if (!valid) throw new Exception(lane + " failed replay fidelity for " + format);
            Console.WriteLine(lane + " passed " + format + " body, routing and typed properties");
        }
    }
}
