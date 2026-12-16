using FluentAssertions;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Xunit;

namespace ServiceBusExplorer.Tests
{
    public class FileVersionShould
    {
        private string expectedVersion;

        public FileVersionShould()
        {
            // Local Visual Studio builds use the default file version in both
            // configurations. CI supplies FILE_VERSION for its versioned build.
            expectedVersion = Environment.GetEnvironmentVariable("FILE_VERSION") ?? "1.0.0.1";
        }


        [Fact]
        public void FileShouldHaveSameVersionAsProvidedByBuild()
        {
            var assemblyNames = Directory.GetFiles(".", "ServiceBus*.*")
                    .Where(x => x.EndsWith(".dll") || x.EndsWith(".exe"));

            var fileVersions = assemblyNames.Select(x => FileVersionInfo.GetVersionInfo(x).FileVersion);

            fileVersions.Should().HaveCount(9).And.AllBeEquivalentTo(expectedVersion);
        }
    }
}
