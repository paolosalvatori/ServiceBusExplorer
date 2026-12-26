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
        private IntPtr library;
        private readonly IntPtr instance = GetModuleHandle(null);
        internal string TreeViewClassName { get; private set; }
        internal string ListViewClassName { get; private set; }
        internal string EditClassName { get; private set; }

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
                try
                {
                    // WinForms caches its native superclasses across tests. A TreeView
                    // created before EnableVisualStyles can permanently cache v5.
                    // Resolve and initialize v6 explicitly, then give these tests their
                    // own superclasses so they cannot reuse that earlier registration.
                    library = LoadLibrary("comctl32.dll");
                    if (library == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
                    var initialize = (InitializeControls)Marshal.GetDelegateForFunctionPointer(
                        GetProcAddress(library, "InitCommonControlsEx"), typeof(InitializeControls));
                    var classes = new CommonControls { Size = Marshal.SizeOf(typeof(CommonControls)), Classes = 0x4003 }; // ICC_LISTVIEW_CLASSES | ICC_TREEVIEW_CLASSES | ICC_STANDARD_CLASSES
                    if (!initialize(ref classes)) throw new Win32Exception(Marshal.GetLastWin32Error());
                    TreeViewClassName = RegisterNativeClass("SysTreeView32");
                    ListViewClassName = RegisterNativeClass("SysListView32");
                    EditClassName = RegisterNativeClass("Edit");
                }
                catch { Dispose(); throw; }
            }
            catch { File.Delete(manifest); throw; }
        }

        public void Dispose()
        {
            try
            {
                if (EditClassName != null) UnregisterClass(EditClassName, instance);
                if (ListViewClassName != null) UnregisterClass(ListViewClassName, instance);
                if (TreeViewClassName != null) UnregisterClass(TreeViewClassName, instance);
                if (!DeactivateActCtx(0, cookie))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to restore the test UI thread's activation context.");
            }
            finally
            {
                if (library != IntPtr.Zero) FreeLibrary(library);
                ReleaseActCtx(context);
                File.Delete(manifest);
            }
        }

        private string RegisterNativeClass(string nativeName)
        {
            var description = new WindowClass { Size = (uint)Marshal.SizeOf(typeof(WindowClass)) };
            if (!GetClassInfoEx(library, nativeName, ref description))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to resolve the v6 native control class.");
            var name = "ServiceBusExplorer.Tests." + nativeName + "." + Guid.NewGuid().ToString("N");
            description.Instance = instance;
            description.ClassName = Marshal.StringToHGlobalUni(name);
            try
            {
                if (RegisterClassEx(ref description) == 0)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to register the test's v6 control class.");
                return name;
            }
            finally { Marshal.FreeHGlobal(description.ClassName); }
        }

        internal static string Describe(Control control)
        {
            // GCL_HMODULE identifies the WinForms superclass owner (the testhost),
            // not the DLL implementing its native window procedure.
            var procedure = IntPtr.Size == 8 ? GetClassLongPtr(control.Handle, -24) : new IntPtr(GetClassLong(control.Handle, -24));
            var moduleFound = GetModuleHandleEx(6, procedure, out var module); // FROM_ADDRESS | UNCHANGED_REFCOUNT
            var path = new StringBuilder(1024);
            var filename = !moduleFound || GetModuleFileName(module, path, path.Capacity) == 0 ? "unknown" : path.ToString();
            var version = filename == "unknown" ? "unknown" : FileVersionInfo.GetVersionInfo(filename).FileVersion;
            return $"class module: {filename}; file version: {version}; RenderWithVisualStyles: {Application.RenderWithVisualStyles}; VisualStyleState: {Application.VisualStyleState}";
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CommonControls { public int Size, Classes; }
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private delegate bool InitializeControls(ref CommonControls controls);

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowClass
        {
            public uint Size, Style;
            public IntPtr WindowProcedure;
            public int ClassExtra, WindowExtra;
            public IntPtr Instance, Icon, Cursor, Background, MenuName, ClassName, SmallIcon;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);
        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FreeLibrary(IntPtr module);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetModuleHandleEx(uint flags, IntPtr address, out IntPtr module);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClassInfoEx(IntPtr instance, string name, ref WindowClass description);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassEx(ref WindowClass description);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnregisterClass(string name, IntPtr instance);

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
