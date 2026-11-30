using System;
using System.IO;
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
        try
        {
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
            }
            else if (!Equals(settings.GetHashtableFromSection("serviceBusNamespaces")[profile], connection) ||
                     EventProcessorCheckpointHelper.GetLease(ns, "hub", "group", "0").Offset != "42")
            {
                throw new InvalidOperationException("The saved connection or checkpoint did not survive the upgrade.");
            }
            File.WriteAllText(args[1], "pass");
        }
        catch (Exception ex)
        {
            File.WriteAllText(args[1], ex.ToString());
        }
    }
}
