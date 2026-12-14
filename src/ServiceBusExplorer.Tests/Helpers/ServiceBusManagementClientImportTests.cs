using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using System.Xml.Linq;
using FluentAssertions;
using ServiceBusExplorer.Helpers;
using ServiceBusExplorer.Utilities.Helpers;
using ServiceBusExplorer.WindowsAzure;
using Xunit;
using Legacy = Microsoft.ServiceBus.Messaging;

namespace ServiceBusExplorer.Tests.Helpers
{
    public partial class ServiceBusManagementClientTests
    {
        private static readonly XNamespace ImportSchema = "http://schemas.microsoft.com/servicebusexplorer";

        [Theory]
        [InlineData("TopicPath", "sample", true)]
        [InlineData("TopicPath", "other", false)]
        [InlineData("TopicPath", "Sample", true)]
        [InlineData("EventHubPath", "sample", true)]
        [InlineData("EventHubPath", "other", false)]
        [InlineData("EventHubPath", "Sample", true)]
        public void ChildParentPathValidationMatchesWithoutIgnoringOtherDifferences(string fieldName, string fieldValue, bool expected)
        {
            var field = ImportSchema + fieldName;
            var path = new XElement(field, fieldValue);

            ImportExportHelper.IsMatchingChildParentPath(path, field, "sample").Should().Be(expected);
        }

        [Theory]
        [InlineData("Topic", "Subscription")]
        [InlineData("EventHub", "ConsumerGroup")]
        public void NestedPathErrorIdentifiesTheEnclosingEntityAndChild(string parentType, string childType)
        {
            var pathField = ImportSchema + "Path";
            var parent = new XElement(ImportSchema + parentType, new XElement(pathField, "sample-parent"));
            var child = new XElement(ImportSchema + childType, new XElement(ImportSchema + "Name", "sample-child"));

            ImportExportHelper.DescribeNestedPathError(parent, child, pathField).Should().Be(
                $"Invalid nested entity parent paths: {parentType} path 'sample-parent', " +
                $"{childType} name 'sample-child'. No entities were changed.");
        }

        [Fact]
        public void ImportMatchingConsumerGroupCreatesItUnderTheEnclosingHubAndKeepsMetadata()
        {
            var calls = new RecordingImportAdapters();
            var logs = new List<string>();
            var helper = new ServiceBusHelper((message, _) => logs.Add(message));
            AttachImportAdapters(helper, calls);
            var group = new XElement(ImportSchema + "ConsumerGroup",
                new XElement(ImportSchema + "EventHubPath", "sample-hub"),
                new XElement(ImportSchema + "Name", "sample-reader"),
                new XElement(ImportSchema + "UserMetadata", "verification marker"));
            var hub = new XElement(ImportSchema + "EventHub",
                new XElement(ImportSchema + "Path", "sample-hub"),
                new XElement(ImportSchema + "ConsumerGroups", group));
            var document = new XElement(ImportSchema + "Entities", new XElement(ImportSchema + "EventHubs", hub));

            helper.ImportEntities(document.ToString(SaveOptions.DisableFormatting));

            logs.Should().BeEmpty();
            calls.Hubs.Should().ContainSingle().Which.Path.Should().Be("sample-hub");
            var created = calls.Groups.Should().ContainSingle().Which;
            created.EventHubPath.Should().Be(calls.Hubs[0].Path);
            created.Name.Should().Be("sample-reader");
            created.UserMetadata.Should().Be("verification marker");
        }

        public static IEnumerable<object[]> InvalidImportPathShapes()
        {
            foreach (var entity in new[] { "Subscription", "ConsumerGroup" })
                foreach (var location in new[] { "parent", "child" })
                    foreach (var shape in new[] { "missing", "duplicate", "different-xml-namespace", "non-text" })
                        yield return new object[] { entity, location, shape };
        }

        [Theory]
        [MemberData(nameof(InvalidImportPathShapes))]
        public void ImportRejectsAmbiguousOrInvalidPathShapeBeforeWriting(string entity, string location, string shape)
        {
            const string matchingPath = "sample-parent";
            var isSubscription = entity == "Subscription";
            var parentName = isSubscription ? "Topic" : "EventHub";
            var childList = isSubscription ? "Subscriptions" : "ConsumerGroups";
            var childPath = isSubscription ? "TopicPath" : "EventHubPath";
            var child = new XElement(ImportSchema + entity, new XElement(ImportSchema + "Name", "sample-child"));
            var parent = new XElement(ImportSchema + parentName, new XElement(ImportSchema + childList, child));
            AddPath(parent, "Path", location == "parent" ? shape : "valid");
            AddPath(child, childPath, location == "child" ? shape : "valid");
            var document = new XElement(ImportSchema + "Entities",
                new XElement(ImportSchema + "Queues", new XElement(ImportSchema + "Queue", new XElement(ImportSchema + "Path", "sample-queue"))),
                new XElement(ImportSchema + (isSubscription ? "Topics" : "EventHubs"), parent));
            var sdk = new FakeAdministrationClient();
            var calls = new RecordingImportAdapters();
            var helper = NewHelper(sdk);
            AttachImportAdapters(helper, calls);

            Action import = () => helper.ImportEntities(document.ToString(SaveOptions.DisableFormatting));

            import.Should().Throw<NotSupportedException>().WithMessage("*parent paths*No entities were changed*");
            sdk.CreatedQueue.Should().BeNull();
            sdk.CreatedTopic.Should().BeNull();
            sdk.CreatedSubscription.Should().BeNull();
            sdk.CreatedRule.Should().BeNull();
            calls.Hubs.Should().BeEmpty();
            calls.Groups.Should().BeEmpty();

            void AddPath(XElement target, string name, string valueShape)
            {
                // Every path value is identical: these cases only vary field shape.
                var schemaName = ImportSchema + name;
                switch (valueShape)
                {
                    case "missing": return;
                    case "duplicate":
                        target.Add(new XElement(schemaName, matchingPath), new XElement(schemaName, matchingPath));
                        return;
                    case "different-xml-namespace":
                        target.Add(new XElement(XName.Get(name, "urn:sample:other-schema"), matchingPath));
                        return;
                    case "non-text":
                        target.Add(new XElement(schemaName, new XElement(ImportSchema + "Value", matchingPath)));
                        return;
                    default:
                        target.Add(new XElement(schemaName, matchingPath));
                        return;
                }
            }
        }

        private static void AttachImportAdapters(ServiceBusHelper helper, RecordingImportAdapters calls)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(ServiceBusHelper).GetField("serviceBusEventHub", flags).SetValue(helper, calls);
            typeof(ServiceBusHelper).GetField("serviceBusConsumerGroup", flags).SetValue(helper, calls);
        }

        private sealed class RecordingImportAdapters : IServiceBusEventHub, IServiceBusConsumerGroup
        {
            public List<Legacy.EventHubDescription> Hubs { get; } = new List<Legacy.EventHubDescription>();
            public List<Legacy.ConsumerGroupDescription> Groups { get; } = new List<Legacy.ConsumerGroupDescription>();

            public Legacy.EventHubDescription CreateEventHub(Legacy.EventHubDescription description)
            {
                Hubs.Add(description);
                return description;
            }

            public Legacy.ConsumerGroupDescription CreateConsumerGroup(Legacy.ConsumerGroupDescription description)
            {
                Groups.Add(description);
                return description;
            }

            public string Scheme { get; set; }
            public WriteToLogDelegate WriteToLog { get; set; }
            public event IServiceBusEntity.EventHandler OnCreate { add { } remove { } }
            public event IServiceBusEntity.EventHandler OnDelete { add { } remove { } }
            public Task<IEnumerable<Legacy.EventHubDescription>> GetEventHubsAsync() => throw new NotSupportedException();
            public Task<Legacy.EventHubDescription> GetEventHubAsync(string path) => throw new NotSupportedException();
            public Task<Legacy.EventHubDescription> UpdateEventHubAsync(Legacy.EventHubDescription description) => throw new NotSupportedException();
            public Legacy.EventHubDescription GetEventHub(string path) => throw new NotSupportedException();
            public Legacy.EventHubDescription UpdateEventHub(Legacy.EventHubDescription description) => throw new NotSupportedException();
            public void DeleteEventHub(Legacy.EventHubDescription description) => throw new NotSupportedException();
            public void DeleteEventHubs(IEnumerable<string> paths) => throw new NotSupportedException();
            public Uri GetEventHubUri(string path) => throw new NotSupportedException();
            public Task<Legacy.ConsumerGroupDescription> GetConsumerGroupAsync(string path, string name) => throw new NotSupportedException();
            public Legacy.ConsumerGroupDescription GetConsumerGroup(string path, string name) => throw new NotSupportedException();
            public IEnumerable<Legacy.ConsumerGroupDescription> GetConsumerGroups(string path) => throw new NotSupportedException();
            public Legacy.ConsumerGroupDescription UpdateConsumerGroup(Legacy.ConsumerGroupDescription description) => throw new NotSupportedException();
            public void DeleteConsumerGroup(Legacy.ConsumerGroupDescription description) => throw new NotSupportedException();
            public void DeleteConsumerGroups(string eventHubName, IEnumerable<string> paths) => throw new NotSupportedException();
            public Uri GetConsumerGroupUri(string eventHubName, string path) => throw new NotSupportedException();
        }
    }
}
