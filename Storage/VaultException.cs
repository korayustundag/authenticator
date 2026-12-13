using System;

namespace Authenticator.Storage
{
    /// <summary>
    /// An encrypted file cannot be opened. The message is suitable for display.
    /// </summary>
    internal sealed class VaultException : Exception
    {
        public VaultException(VaultError error)
            : this(error, null)
        {
        }

        public VaultException(VaultError error, Exception innerException)
            : base(GetMessage(error), innerException)
        {
            Error = error;
        }

        public VaultError Error { get; }

        private static string GetMessage(VaultError error)
        {
            switch (error)
            {
                case VaultError.IncorrectPassword:
                    return "The password is incorrect. If you are sure it is right, the file may be damaged.";
                case VaultError.UnsupportedVersion:
                    return "This file was created by a newer version of Authenticator.";
                case VaultError.UnexpectedKind:
                    return "This file is not of the expected type. Vault files cannot be imported; use Export to create a backup.";
                case VaultError.WrongWindowsAccount:
                    return "This vault belongs to another Windows account or installation and cannot be opened here.";
                default:
                    return "The file is damaged and cannot be read.";
            }
        }
    }
}
