using System;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;

namespace Authenticator.Cryptography
{
    /// <summary>
    /// A pinned byte array that is erased when disposed. Pinning keeps the garbage collector from leaving copies behind.
    /// </summary>
    internal sealed class SensitiveBuffer : IDisposable
    {
        private GCHandle _handle;

        public SensitiveBuffer(int length)
        {
            Bytes = new byte[length];
            _handle = GCHandle.Alloc(Bytes, GCHandleType.Pinned);
        }

        public byte[] Bytes { get; }

        /// <summary>
        /// Encodes a password as UTF-8 without creating a managed string.
        /// </summary>
        public static unsafe SensitiveBuffer FromSecureString(SecureString value)
        {
            IntPtr characters = Marshal.SecureStringToGlobalAllocUnicode(value);

            try
            {
                int byteCount = Encoding.UTF8.GetByteCount((char*)characters, value.Length);
                SensitiveBuffer buffer = new SensitiveBuffer(byteCount);

                if (byteCount > 0)
                {
                    fixed (byte* destination = buffer.Bytes)
                    {
                        Encoding.UTF8.GetBytes((char*)characters, value.Length, destination, byteCount);
                    }
                }

                return buffer;
            }
            finally
            {
                Marshal.ZeroFreeGlobalAllocUnicode(characters);
            }
        }

        public void Dispose()
        {
            if (_handle.IsAllocated)
            {
                Array.Clear(Bytes, 0, Bytes.Length);
                _handle.Free();
            }
        }
    }
}
