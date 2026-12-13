using System;
using System.Runtime.InteropServices;

namespace Authenticator.Helpers
{
    internal static class WineDetector
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        public static bool IsRunningOnWine()
        {
            IntPtr ntdll = GetModuleHandle("ntdll.dll");
            if (ntdll == IntPtr.Zero)
            {
                return false;
            }
            return GetProcAddress(ntdll, "wine_get_version") != IntPtr.Zero;
        }
    }
}