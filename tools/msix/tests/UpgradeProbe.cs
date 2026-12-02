using System;
using System.IO;
using System.Linq;
using Microsoft.ServiceBus.Messaging;
using ServiceBusExplorer.Helpers;

// Runs with the installed package identity on a fresh Windows runner.
internal static class UpgradeProbe
{
    private static void Main(string[] args)
    {
        const string ns = "fixture.servicebus.windows.net";
        const string profile = "MsixUpgradeFixture";
        const string connection = "Endpoint=sb://fixture.servicebus.windows.net/";
        const string savedMessage = "MSIX test message";
        const string savedRelayMessage = "MSIX test relay message";
        const string propertyKey = "MsixUpgradeFixtureProperty";
        try
        {
            // Each version starts with a different working directory. Saved user data must not
            // depend on the shell's working-directory choice when launching the packaged process.
            var workingDirectory = Path.Combine(Path.GetDirectoryName(args[1]), args[0] + "-cwd");
            Directory.CreateDirectory(workingDirectory);
            Environment.CurrentDirectory = workingDirectory;

            var mode = TwoFilesConfiguration.GetCurrentConfigFileUse();
            if (!DesktopPackage.IsPackaged || mode != ConfigFileUse.UserConfig)
                throw new InvalidOperationException("Expected packaged user configuration.");
            var settings = TwoFilesConfiguration.Create(mode);
            EventProcessorCheckpointHelper.ReadCheckpoints();
            if (args[0] == "write")
            {
                settings.AddEntryToDictionarySection("serviceBusNamespaces", profile, connection);
                settings.Save();
                var lease = new Lease { PartitionId = "0", Offset = "42", SequenceNumber = 7 };
                EventProcessorCheckpointHelper.SetLease(ns, "hub", "group", "0", lease);
                EventProcessorCheckpointHelper.WriteCheckpoints();

                MessageAndPropertiesHelper.WriteMessage(savedMessage);
                MessageAndPropertiesHelper.WriteRelayMessage(savedRelayMessage);
                MessagePropertyInfo.Properties.Add(new MessagePropertyInfo(propertyKey, "String", savedMessage));
                MessageAndPropertiesHelper.WriteProperties();

                var userDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Service Bus Explorer");
                foreach (var fileName in new[] { "Message.xml", "RelayMessage.xml", "Properties.xml" })
                {
                    if (!File.Exists(Path.Combine(userDirectory, fileName)) || File.Exists(Path.Combine(workingDirectory, fileName)))
                        throw new InvalidOperationException(fileName + " was not saved exclusively to the packaged user directory.");
                }
            }
            else
            {
                var lease = EventProcessorCheckpointHelper.GetLease(ns, "hub", "group", "0");
                if (!Equals(settings.GetHashtableFromSection("serviceBusNamespaces")[profile], connection) ||
                    lease == null || lease.Offset != "42")
                    throw new InvalidOperationException("The saved connection or checkpoint did not survive the upgrade.");

                string message;
                string messageFile;
                MessageAndPropertiesHelper.GetMessageTextAndFile(settings, out message, out messageFile);
                if (message != savedMessage)
                    throw new InvalidOperationException("The saved message did not survive the upgrade.");

                var properties = MessageAndPropertiesHelper.ReadProperties();
                if (properties == null || !properties.Any(property => property.Key == propertyKey &&
                    property.Type == "String" && Equals(property.Value, savedMessage)))
                    throw new InvalidOperationException("The saved message property did not survive the upgrade.");

                // The library has a relay writer but no corresponding public reader.
                var relayPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Service Bus Explorer", "RelayMessage.xml");
                if (!File.Exists(relayPath) || !File.ReadAllText(relayPath).Contains(savedRelayMessage))
                    throw new InvalidOperationException("The saved relay message did not survive the upgrade.");
            }
            File.WriteAllText(args[1], "pass");
        }
        catch (Exception ex)
        {
            File.WriteAllText(args[1], ex.ToString());
        }
    }
}
