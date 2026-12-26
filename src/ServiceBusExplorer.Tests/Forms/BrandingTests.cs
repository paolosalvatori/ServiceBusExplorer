using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Resources;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using FluentAssertions;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Properties;
using Xunit;

namespace ServiceBusExplorer.Tests.Forms
{
    [Collection("Theme UI")]
    public class BrandingTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        [Fact]
        public void EveryWindow_UsesTheSharedApplicationIcon()
        {
            var assembly = typeof(ThemedForm).Assembly;
            var forms = assembly.GetTypes().Where(type => typeof(Form).IsAssignableFrom(type)).ToList();
            forms.Should().OnlyContain(type => typeof(ThemedForm).IsAssignableFrom(type));

            // An icon in the resources of a form would replace the shared one.
            var resources = assembly.GetManifestResourceNames();
            var formsWithResources = forms.Where(type => resources.Contains(type.FullName + ".resources")).ToList();
            formsWithResources.Should().NotBeEmpty();
            foreach (var type in formsWithResources)
                new ResourceManager(type).GetObject("$this.Icon").Should().BeNull(type.Name);

            RunOnSta(() =>
            {
                using var first = new ThemedForm();
                using var second = new EventGridConnectForm();
                second.Icon.Should().BeSameAs(first.Icon);
            });
        }

        [Theory]
        [InlineData(16)]
        [InlineData(20)]
        [InlineData(24)]
        [InlineData(32)]
        [InlineData(40)]
        [InlineData(48)]
        [InlineData(64)]
        public void ApplicationIcon_HasEverySizeWithATransparentBackground(int size)
        {
            using var stream = new MemoryStream();
            Resources.AppIcon.Save(stream);
            stream.Position = 0;
            using var icon = new Icon(stream, size, size);
            using var bitmap = icon.ToBitmap();

            AssertCurrentAzureLogo(bitmap, size);
        }

        [Fact]
        public void ApplicationIcon_HasALargeImageForTheWindowsShell()
        {
            using var stream = new MemoryStream();
            Resources.AppIcon.Save(stream);
            var data = stream.ToArray();
            // The Icon class of .NET Framework can't select the 256 pixel image, so find its entry (width 0).
            var entry = Enumerable.Range(0, BitConverter.ToUInt16(data, 4)).Select(index => 6 + 16 * index)
                .Single(offset => data[offset] == 0);
            using var image = new MemoryStream(data, BitConverter.ToInt32(data, entry + 12),
                BitConverter.ToInt32(data, entry + 8));
            using var bitmap = new Bitmap(image);

            AssertCurrentAzureLogo(bitmap, 256);
        }

        private static void AssertCurrentAzureLogo(Bitmap bitmap, int size)
        {
            bitmap.Width.Should().Be(size);
            bitmap.GetPixel(0, 0).A.Should().Be(0);
            // The light blue right leg of the current Azure logo.
            var leg = bitmap.GetPixel(size * 7 / 10, size / 2);
            leg.A.Should().Be(255);
            leg.B.Should().BeGreaterThan(200);
            leg.G.Should().BeGreaterThan(150);
        }

        [Theory]
        [InlineData('p', true)]
        [InlineData('P', true)]
        [InlineData('a', false)]
        public void AboutForm_ShowsPaoloOnlyAfterPressingP(char key, bool shown)
        {
            RunOnSta(() =>
            {
                using var form = new AboutForm();
                var paolo = (Bitmap)typeof(AboutForm).GetField("paoloBitmap", Any).GetValue(form);
                var shapes = (ShapeCollection)typeof(AboutForm).GetField("shapes", Any).GetValue(form);

                typeof(AboutForm).GetMethod("AboutForm_KeyPress", Any)
                    .Invoke(form, [form, new KeyPressEventArgs(key)]);

                shapes.Cast<Picture>().Should().NotBeEmpty().And.OnlyContain(picture =>
                    ReferenceEquals(typeof(Picture).GetField("bitmap", Any).GetValue(picture), paolo) == shown);
                form.Close();
            });
        }

        private static void RunOnSta(Action action)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null)
                ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
