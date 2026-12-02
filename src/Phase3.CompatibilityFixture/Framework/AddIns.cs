using System;
using System.Linq;
using System.Reflection;
using ServiceBusExplorer;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Helpers;

internal static class AddIns
{
    public static void Verify()
    {
        using var form = new MainForm("");
        var field = typeof(MainForm).GetField("serviceBusHelper", BindingFlags.Instance | BindingFlags.NonPublic);
        var helper = (ServiceBusHelper)field.GetValue(form);
        var gen = (IBrokeredMessageGenerator)Activator.CreateInstance(helper.BrokeredMessageGenerators["Phase3Generator"]);
        var inspector = (IBrokeredMessageInspector)Activator.CreateInstance(helper.BrokeredMessageInspectors["Phase3Inspector"]);
        using var original = gen.GenerateBrokeredMessageCollection(1).Single();
        var sent = inspector.BeforeSendMessage(original);
        var inspected = inspector.AfterReceiveMessage(sent);
        if (inspected.MessageId != "phase3-extension-0" || inspected.GetBody<string>() != "generated" ||
            !Equals(inspected.Properties["before-send"], 41) || !Equals(inspected.Properties["after-receive"], 42))
            throw new Exception("External inspector/generator effects did not match");
        Console.WriteLine("Normal Framework MainForm loaded both configured types: " + gen.GetType() + " / " + inspector.GetType());
        Console.WriteLine("Verified generated body, message ID, BeforeSend=41 and AfterReceive=42");
    }
}
