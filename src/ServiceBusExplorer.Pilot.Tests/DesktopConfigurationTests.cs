using System;
using System.Configuration;
using System.IO;
using System.Xml.Linq;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Pilot.Tests;

public sealed class DesktopConfigurationTests
{
    [Fact]
    public void ShippedPilotConfigLoadsInTheModernConfigurationSystem()
    {
        var configPath = Path.Combine(AppContext.BaseDirectory, "ServiceBusExplorer.dll.config");
        Assert.True(File.Exists(configPath));
        var map = new ExeConfigurationFileMap { ExeConfigFilename = configPath };
        var config = ConfigurationManager.OpenMappedExeConfiguration(map, ConfigurationUserLevel.None);
        Assert.Equal("AutoDetect", config.AppSettings.Settings["connectivityMode"].Value);
        Assert.NotNull(config.GetSection("serviceBusNamespaces"));
    }
    [Fact]
    public void MappedFrameworkSettingsRetainTheWcfSectionAfterAnEdit()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var file = Path.Combine(directory.FullName, "Framework.config");
            const string wcf = "<system.serviceModel><bindings><netTcpBinding><binding name='relay'/></netTcpBinding></bindings></system.serviceModel>";
            File.WriteAllText(file, "<configuration><appSettings><add key='themeMode' value='Light'/></appSettings>" + wcf + "</configuration>");
            var settings = TwoFilesConfiguration.OpenMapped(file, Path.Combine(directory.FullName, "roaming.config"), ConfigFileUse.ApplicationConfig);
            Assert.Equal("Light", settings.GetStringValue("themeMode"));
            settings.SetValue("themeMode", "Dark");
            settings.Save();
            var saved = XDocument.Load(file);
            Assert.True(XNode.DeepEquals(XElement.Parse(wcf), saved.Root.Element("system.serviceModel")));
            Assert.Equal("Dark", (string)saved.Root.Element("appSettings").Element("add").Attribute("value"));
        }
        finally { directory.Delete(recursive: true); }
    }
}