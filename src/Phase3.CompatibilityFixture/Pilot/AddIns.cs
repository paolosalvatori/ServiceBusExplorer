using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ServiceBusExplorer.Forms;

internal static class AddIns
{
    public static void Verify(string directory)
    {
        using var main = new MainForm("");
        foreach (var name in new[] { "Phase3Generator", "Phase3Inspector" })
        {
            if (AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == name))
                throw new Exception("Unexpected add-in startup load: " + name);
            var assembly = Assembly.LoadFrom(Path.Combine(directory, name + ".dll"));
            try
            {
                assembly.GetTypes();
                throw new Exception("Legacy contract unexpectedly materialized: " + name);
            }
            catch (ReflectionTypeLoadException e)
            {
                string contract = "IBrokeredMessage" + name.Substring("Phase3".Length);
                if (!e.LoaderExceptions.Any(error => error is TypeLoadException t && t.TypeName.EndsWith("." + contract, StringComparison.Ordinal)))
                    throw;
                Console.WriteLine(name + " retained Framework ABI: " + string.Join(" | ",
                    e.LoaderExceptions.Select(error => error.Message)));
            }
        }
    }
}
