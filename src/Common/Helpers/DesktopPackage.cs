using System;
using System.Runtime.InteropServices;

namespace ServiceBusExplorer.Helpers
{
    public static class DesktopPackage
    {
        // A size query returns ERROR_INSUFFICIENT_BUFFER when the process has a package identity.
        private const int ErrorInsufficientBuffer = 122;

        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern int GetCurrentPackageFullName(ref uint length, IntPtr fullName);

        public static bool IsPackaged { get; } = HasPackageIdentity();

        private static bool HasPackageIdentity()
        {
            var os = Environment.OSVersion;
            if (os.Platform != PlatformID.Win32NT || os.Version < new Version(6, 2))
                return false;

            uint length = 0;
            return GetCurrentPackageFullName(ref length, IntPtr.Zero) == ErrorInsufficientBuffer;
        }
    }
}
