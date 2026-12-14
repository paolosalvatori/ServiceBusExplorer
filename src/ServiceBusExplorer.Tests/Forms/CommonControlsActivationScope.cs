using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ServiceBusExplorer.Tests.Forms
{
    // Testhost and the desktop theme do not necessarily activate Common Controls v6.
    // TVS_EX_DOUBLEBUFFER requires v6, independently of whether Windows paints themes.
    internal sealed class CommonControlsActivationScope : IDisposable
    {
        private readonly IntPtr context;
        private readonly UIntPtr cookie;
        private readonly string manifest;

        internal CommonControlsActivationScope()
        {
            // Embed the manifest because .NET Framework test runners may shadow-copy
            // the test assembly without its content files.
            manifest = Path.GetTempFileName();
            try
            {
                using (var resource = typeof(CommonControlsActivationScope).Assembly.GetManifestResourceStream(
                    "ServiceBusExplorer.Tests.CommonControlsV6.manifest"))
                {
                    if (resource == null) throw new InvalidOperationException("The native rendering test manifest is not embedded in the test assembly.");
                    using (var reader = new StreamReader(resource))
                        File.WriteAllText(manifest, reader.ReadToEnd());
                }
                var description = new ActivationContext
                {
                    Size = Marshal.SizeOf(typeof(ActivationContext)),
                    Source = manifest
                };
                context = CreateActCtx(ref description);
                if (context == new IntPtr(-1)) throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to create the Common Controls v6 activation context.");
                if (!ActivateActCtx(context, out cookie))
                {
                    var error = Marshal.GetLastWin32Error();
                    ReleaseActCtx(context);
                    throw new Win32Exception(error, "Unable to activate Common Controls v6 on the test UI thread.");
                }
            }
            catch { File.Delete(manifest); throw; }
        }

        public void Dispose()
        {
            try
            {
                if (!DeactivateActCtx(0, cookie))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to restore the test UI thread's activation context.");
            }
            finally { ReleaseActCtx(context); File.Delete(manifest); }
        }

        internal static string Describe(Control control)
        {
            var module = IntPtr.Size == 8 ? GetClassLongPtr(control.Handle, -16) : new IntPtr(GetClassLong(control.Handle, -16));
            var path = new StringBuilder(1024);
            var filename = GetModuleFileName(module, path, path.Capacity) == 0 ? "unknown" : path.ToString();
            var version = filename == "unknown" ? "unknown" : FileVersionInfo.GetVersionInfo(filename).FileVersion;
            return $"class module: {filename}; file version: {version}; RenderWithVisualStyles: {Application.RenderWithVisualStyles}; VisualStyleState: {Application.VisualStyleState}";
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ActivationContext
        {
            public int Size;
            public uint Flags;
            public string Source;
            public ushort ProcessorArchitecture;
            public ushort LanguageId;
            public string AssemblyDirectory;
            public IntPtr ResourceName;
            public string ApplicationName;
            public IntPtr Module;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateActCtx(ref ActivationContext context);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ActivateActCtx(IntPtr context, out UIntPtr cookie);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeactivateActCtx(uint flags, UIntPtr cookie);
        [DllImport("kernel32.dll")]
        private static extern void ReleaseActCtx(IntPtr context);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetModuleFileName(IntPtr module, StringBuilder filename, int size);
        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
        private static extern IntPtr GetClassLongPtr(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "GetClassLongW")]
        private static extern int GetClassLong(IntPtr window, int index);
    }
}
