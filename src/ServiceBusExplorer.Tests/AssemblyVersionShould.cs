using FluentAssertions;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using Xunit;

namespace ServiceBusExplorer.Tests
{
    public class AssemblyVersionShould
    {
        private const string CSharpProjectExtension = ".csproj";

        [Fact]
        public void BeSameAsSetInProject()
        {
            var assemblyNames = Directory.GetFiles(".", "ServiceBus*.*")
                    .Where(x=>x.EndsWith(".dll") || x.EndsWith(".exe"));

            var solutionDirectory = Environment.GetEnvironmentVariable("SBE_SOLUTION_DIRECTORY")
                ?? Path.GetFullPath("../../../../");
            var solution = new XmlDocument();
            solution.Load(Path.Combine(solutionDirectory, "ServiceBusExplorer.slnx"));
            var projectFiles = solution.SelectNodes("//Project/@Path").Cast<XmlAttribute>()
                .Select(path => Path.Combine(solutionDirectory, path.Value));
            
            var xmlDocument = new XmlDocument();

            var expectedVersions = projectFiles.Select(x =>
            {
                xmlDocument.Load(x);
                var assemblyVersionNode = xmlDocument.SelectSingleNode("//AssemblyVersion");
                var assemblyNameNode = xmlDocument.SelectSingleNode("//AssemblyName");

                return new
                {
                    assemblyName = assemblyNameNode?.InnerText ?? ExtractProjectName(x),
                    assemblyVersion= assemblyVersionNode.InnerText
                };
            }).ToArray() ;

            var actualAssemblyVersions = assemblyNames.Select(x=>
            {
                var assembly = Assembly.LoadFrom(x);
                return new
                {
                    assemblyName = assembly.GetName().Name,
                    assemblyVersion = assembly.GetName().Version.ToString()
                };
            }).ToArray();

            actualAssemblyVersions.Should().HaveCount(9).And.BeEquivalentTo(expectedVersions);
        }

        private string ExtractProjectName(string x)
        {
            return new FileInfo(x).Name.Replace(CSharpProjectExtension, string.Empty);
        }
    }
}
