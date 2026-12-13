using System;
using System.Runtime.InteropServices;
using FILETIME = System.Runtime.InteropServices.ComTypes.FILETIME;

namespace Authenticator.Storage
{
    /// <summary>
    /// Keeps data in the Windows Credential Manager until the user signs out or the computer is shut down.
    /// </summary>
    internal static class SessionCredential
    {
        private const uint CRED_TYPE_GENERIC = 1;
        private const uint CRED_PERSIST_SESSION = 1;

        /// <summary>
        /// Returns <see langword="false"/> if Windows does not allow it, for example because of a group policy.
        /// </summary>
        public static bool TryWrite(string name, byte[] data)
        {
            GCHandle handle = GCHandle.Alloc(data, GCHandleType.Pinned);

            try
            {
                CREDENTIAL credential = new CREDENTIAL
                {
                    Type = CRED_TYPE_GENERIC,
                    TargetName = name,
                    CredentialBlobSize = (uint)data.Length,
                    CredentialBlob = handle.AddrOfPinnedObject(),
                    Persist = CRED_PERSIST_SESSION
                };

                return CredWrite(ref credential, 0);
            }
            finally
            {
                handle.Free();
            }
        }

        /// <summary>
        /// Returns the data, or <see langword="null"/> if there is none.
        /// </summary>
        public static byte[] TryRead(string name)
        {
            if (!CredRead(name, CRED_TYPE_GENERIC, 0, out IntPtr pointer))
            {
                return null;
            }

            try
            {
                CREDENTIAL credential = (CREDENTIAL)Marshal.PtrToStructure(pointer, typeof(CREDENTIAL));
                byte[] data = new byte[credential.CredentialBlobSize];

                if (data.Length > 0)
                {
                    Marshal.Copy(credential.CredentialBlob, data, 0, data.Length);
                }

                return data;
            }
            finally
            {
                CredFree(pointer);
            }
        }

        public static void Delete(string name) => CredDelete(name, CRED_TYPE_GENERIC, 0);

        [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredWrite(ref CREDENTIAL credential, uint flags);

        [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredRead(string targetName, uint type, uint flags, out IntPtr credential);

        [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredDelete(string targetName, uint type, uint flags);

        [DllImport("advapi32.dll")]
        private static extern void CredFree(IntPtr buffer);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct CREDENTIAL
        {
            public uint Flags;
            public uint Type;
            public string TargetName;
            public string Comment;
            public FILETIME LastWritten;
            public uint CredentialBlobSize;
            public IntPtr CredentialBlob;
            public uint Persist;
            public uint AttributeCount;
            public IntPtr Attributes;
            public string TargetAlias;
            public string UserName;
        }
    }
}
