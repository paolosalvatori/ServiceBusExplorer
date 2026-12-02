using System;
using System.IO;
using System.Linq;
using Azure.Core.Amqp;
using Azure.Messaging.ServiceBus;
using Newtonsoft.Json.Linq;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Pilot.Tests
{
    public sealed class Phase3MessageFileTests : IDisposable
    {
        private readonly string directory = Directory.CreateTempSubdirectory().FullName;
        public void Dispose() => Directory.Delete(directory, true);

        [Fact]
        public void FrameworkTemplateReopensWithEditedMetadataAndExistingExtensionData()
        {
            var path = Path.Combine(directory, "message.json");
            File.WriteAllText(path, """{"messageId":"source","label":"original","timeToLive":"00:02:00","body":"<wcf>copied text</wcf>","properties":[{"key":"count","type":"Int32","value":"42"},{"key":"tracking","type":"Guid","value":"ba738a57-19f3-4345-b420-9933f0de3d65"}],"futureField":{"keep":true}}""");
            var message = Assert.Single(DesktopMessageFile.Load(path)).CopyForSend();
            message.Label = "edited";
            DesktopMessageFile.Save(path, message);
            var reopened = Assert.Single(DesktopMessageFile.Load(path));
            Assert.Equal("edited", reopened.Label);
            Assert.Equal(42, reopened.Properties["count"]);
            Assert.IsType<Guid>(reopened.Properties["tracking"]);
            Assert.Equal(TimeSpan.FromSeconds(120), reopened.TimeToLive);
            var template = JObject.Parse(File.ReadAllText(path));
            Assert.True((bool)template["futureField"]["keep"]);
            Assert.Equal("edited", (string)template["label"]);
            Assert.Equal("120", (string)template["timeToLive"]);
            Assert.Equal("<wcf>copied text</wcf>", (string)template["body"]);
        }

        [Fact]
        public void EditedBodyWithRelativeTtlRoundTripsWithoutAddingClockValues()
        {
            var message = new DesktopMessage(new ServiceBusMessage("original"))
            {
                TimeToLive = TimeSpan.FromMinutes(2)
            }.CopyForSend();
            message.BodyText = "updated";
            var raw = message.ToServiceBusMessage().GetRawAmqpMessage();
            Assert.Null(raw.Properties.CreationTime);
            Assert.Null(raw.Properties.AbsoluteExpiryTime);
            var path = Path.Combine(directory, "edited.json");
            DesktopMessageFile.Save(path, message);
            var reopened = Assert.Single(DesktopMessageFile.Load(path));
            Assert.Equal("updated", reopened.BodyText);
            Assert.Equal(TimeSpan.FromMinutes(2), reopened.TimeToLive);
            Assert.Null(raw.Properties.CreationTime);
            Assert.Null(raw.Properties.AbsoluteExpiryTime);
        }

        [Fact]
        public void RelativeTtlDoesNotHideExplicitTimestampsOrUnrepresentedAnnotations()
        {
            var sdk = new ServiceBusMessage("original") { TimeToLive = TimeSpan.FromMinutes(2) };
            var raw = sdk.GetRawAmqpMessage();
            raw.Properties.CreationTime = DateTimeOffset.UnixEpoch;
            raw.Properties.AbsoluteExpiryTime = DateTimeOffset.UnixEpoch.AddMinutes(2);
            var copy = new DesktopMessage(sdk).CopyForSend();
            var copiedProperties = copy.ToServiceBusMessage().GetRawAmqpMessage().Properties;
            Assert.Equal(raw.Properties.CreationTime, copiedProperties.CreationTime);
            Assert.Equal(raw.Properties.AbsoluteExpiryTime, copiedProperties.AbsoluteExpiryTime);
            var path = Path.Combine(directory, "existing.json");
            File.WriteAllText(path, "existing export");
            Assert.Throws<NotSupportedException>(() => DesktopMessageFile.Save(path, copy));
            raw.Properties.CreationTime = null;
            raw.Properties.AbsoluteExpiryTime = null;
            raw.DeliveryAnnotations["custom"] = "retain";
            Assert.Throws<NotSupportedException>(() => DesktopMessageFile.Save(path, new DesktopMessage(sdk)));
            Assert.Equal("existing export", File.ReadAllText(path));
        }

        [Fact]
        public void StructuredAndOpaqueSectionsAreRetainedByWireFile()
        {
            var archive = Path.Combine(directory, "message.amqp");
            var legacy = Path.Combine(directory, "untouched.json");
            File.WriteAllText(legacy, "existing data");
            var body = AmqpMessageBody.FromSequence(new[] { new object[] { 42, "payload" } });
            var raw = new AmqpAnnotatedMessage(body);
            raw.MessageAnnotations["x-other"] = "keep";
            var input = new DesktopMessage(new ServiceBusMessage(raw));
            DesktopMessageFile.Save(archive, input);
            Assert.Equal(raw.ToBytes().ToArray(), File.ReadAllBytes(archive));
            var loaded = Assert.Single(DesktopMessageFile.Load(archive));
            loaded.Label = "edited";
            Assert.Throws<NotSupportedException>(() => DesktopMessageFile.Save(legacy, loaded));
            Assert.Equal("existing data", File.ReadAllText(legacy));
            DesktopMessageFile.Save(archive, loaded);
            var reopened = Assert.Single(DesktopMessageFile.Load(archive));
            Assert.Equal("edited", reopened.Label);
            Assert.Equal("keep", reopened.ToServiceBusMessage().GetRawAmqpMessage().MessageAnnotations["x-other"]);
            Assert.True(reopened.ToServiceBusMessage().GetRawAmqpMessage().Body.TryGetSequence(out var sequence));
            Assert.Equal(new object[] { 42, "payload" }, sequence.Single().ToArray());
        }

        [Fact]
        public void FreshMessageAndJsonArraysAreReadable()
        {
            var path = Path.Combine(directory, "messages.json");
            var message = new DesktopMessage(new ServiceBusMessage("plain")) { MessageId = "source" };
            DesktopMessageFile.Save(path, message);
            var template = File.ReadAllText(path);
            File.WriteAllText(path, "[" + template + "," + template + "]");
            var batch = DesktopMessageFile.Load(path);
            Assert.Equal(new[] { "plain", "plain" }, batch.Select(m => m.BodyText));
            var original = File.ReadAllText(path);
            Assert.Throws<InvalidOperationException>(() => DesktopMessageFile.Save(path, batch[0].CopyForSend()));
            Assert.Equal(original, File.ReadAllText(path));
        }
        [Fact]
        public void OpaqueDataAndDeliveryAnnotationsCannotReplaceAnExistingLegacyFile()
        {
            var path = Path.Combine(directory, "message.json");
            File.WriteAllText(path, "previous export");
            var raw = new AmqpAnnotatedMessage(AmqpMessageBody.FromData(new[] { new ReadOnlyMemory<byte>(new byte[] { 0xff, 0x01 }) }));
            var binary = new DesktopMessage(new ServiceBusMessage(raw));
            Assert.Throws<NotSupportedException>(() => DesktopMessageFile.Save(path, binary));
            var annotated = new ServiceBusMessage("plain");
            annotated.GetRawAmqpMessage().MessageAnnotations["custom"] = "retain";
            Assert.Throws<NotSupportedException>(() => DesktopMessageFile.Save(path, new DesktopMessage(annotated)));
            Assert.Equal("previous export", File.ReadAllText(path));
        }

        [Fact]
        public void MappedFrameworkFilesRetainUntouchedKeysAndRoamingPrecedence()
        {
            var app = Path.Combine(directory, "ServiceBusExplorer.exe.config");
            var user = Path.Combine(directory, "UserSettings.config");
            const string settings = "<configuration><appSettings><add key='themeMode' value='{0}'/><add key='future' value='{1}'/></appSettings></configuration>";
            File.WriteAllText(app, string.Format(settings, "Light", "application-value"));
            File.WriteAllText(user, string.Format(settings, "FollowOperatingSystem", "user-value"));
            var config = TwoFilesConfiguration.OpenMapped(app, user, ConfigFileUse.BothConfig);
            Assert.Equal("FollowOperatingSystem", config.GetStringValue("themeMode"));
            config.SetValue("themeMode", "Dark");
            config.Save();
            var oldUser = TwoFilesConfiguration.OpenMapped(app, user, ConfigFileUse.UserConfig);
            Assert.Equal("Dark", oldUser.GetStringValue("themeMode"));
            Assert.Equal("user-value", oldUser.GetStringValue("future"));
            var oldApp = TwoFilesConfiguration.OpenMapped(app, user, ConfigFileUse.ApplicationConfig);
            Assert.Equal("Light", oldApp.GetStringValue("themeMode"));
            Assert.Equal("application-value", oldApp.GetStringValue("future"));
        }
    }
}
