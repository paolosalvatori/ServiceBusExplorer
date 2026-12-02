using System;
using System.IO;
using System.Threading.Tasks;
using ServiceBusExplorer.Helpers;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length != 2) throw new ArgumentException("Usage: PilotProbe [replay|addins] <fixture-dir>");
        if (args[0] == "replay") Replay(args[1]).GetAwaiter().GetResult();
        else if (args[0] == "addins") AddIns.Verify(args[1]);
        else throw new ArgumentException("Unknown command");
        return 0;
    }

    static async Task Replay(string directory)
    {
        const string emulator = "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";
        await using var connection = new DesktopServiceBusConnection(emulator);
        foreach (var format in new[] { "amqp", "wcf" })
        {
            var message = DesktopMessageFile.Load(Path.Combine(directory, "legacy-" + format + ".amqp"))[0];
            await connection.SendAsync("p3-framework", message.CopyForSend());
            Console.WriteLine("Pilot sent Framework archive: " + format);
        }
    }
}
