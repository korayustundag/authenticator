using System;
using System.ComponentModel;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace Authenticator.Helpers
{
    /// <summary>
    /// Preferences that are needed while the vault is locked and therefore cannot be stored in it.
    /// </summary>
    internal static class WindowPreferences
    {
        private const string KeyPath = @"HKEY_CURRENT_USER\Software\Authenticator";
        private const string AlwaysOnTopName = "AlwaysOnTop";

        /// <summary>
        /// Returns <see langword="true"/> unless the user has turned the preference off.
        /// </summary>
        public static bool GetAlwaysOnTop()
        {
            try
            {
                return !(Registry.GetValue(KeyPath, AlwaysOnTopName, null) is int value) || value != 0;
            }
            catch (Exception exception) when (IsAccessError(exception))
            {
                return true;
            }
        }

        public static void SetAlwaysOnTop(bool isEnabled)
        {
            try
            {
                Registry.SetValue(KeyPath, AlwaysOnTopName, isEnabled ? 1 : 0, RegistryValueKind.DWord);
            }
            catch (Exception exception) when (IsAccessError(exception))
            {
                throw new Win32Exception(exception.Message, exception);
            }
        }

        private static bool IsAccessError(Exception exception)
        {
            return exception is IOException || exception is SecurityException || exception is UnauthorizedAccessException;
        }
    }
}
