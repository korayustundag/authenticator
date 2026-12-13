using System;
using System.Security;
using Authenticator.Cryptography;

namespace Authenticator.Storage
{
    /// <summary>
    /// The key derived from the PIN, together with the number of digits. The PIN itself is never stored.
    /// </summary>
    internal sealed class PinKey : IDisposable
    {
        public const int MinLength = 4;
        public const int MaxLength = 6;

        private PinKey(ContainerKey key, int length)
        {
            Key = key;
            Length = length;
        }

        public ContainerKey Key { get; }

        /// <summary>
        /// Gets the number of digits, so that the PIN can be checked as soon as it is complete.
        /// </summary>
        public int Length { get; }

        public static PinKey Create(SecureString pin) => new PinKey(ContainerKey.Create(ContainerKind.SessionKey, pin), pin.Length);

        /// <summary>
        /// Restores a key from the result of <see cref="Export"/>.
        /// </summary>
        public static PinKey Import(byte[] data)
        {
            int length = data[0];

            if (length < MinLength || length > MaxLength)
            {
                throw new VaultException(VaultError.Damaged);
            }

            byte[] key = new byte[data.Length - 1];
            Buffer.BlockCopy(data, 1, key, 0, key.Length);

            try
            {
                return new PinKey(ContainerKey.Import(key, ContainerKind.SessionKey), length);
            }
            finally
            {
                Array.Clear(key, 0, key.Length);
            }
        }

        /// <summary>
        /// Returns the number of digits (1 byte) and the exported key. The caller erases the result.
        /// </summary>
        public byte[] Export()
        {
            byte[] key = Key.Export();
            byte[] data = new byte[key.Length + 1];
            data[0] = (byte)Length;
            Buffer.BlockCopy(key, 0, data, 1, key.Length);
            Array.Clear(key, 0, key.Length);
            return data;
        }

        public void Dispose() => Key.Dispose();
    }
}
