using System;
using System.Security;
using System.Security.Cryptography;
using Authenticator.Storage;

namespace Authenticator.Cryptography
{
    /// <summary>
    /// The keys of an encrypted file. Content is encrypted with AES-256-CBC and authenticated with HMAC-SHA256 (encrypt-then-MAC).
    /// Both keys are derived from the password with Argon2id.
    /// </summary>
    /// <remarks>
    /// File layout: header, initialization vector (16), ciphertext, HMAC over everything before it (32).
    /// </remarks>
    internal sealed class ContainerKey : IDisposable
    {
        private const int KeySize = 32;
        private const int BlockSize = 16;
        private const int TagSize = 32;

        private readonly SensitiveBuffer _encryptionKey = new SensitiveBuffer(KeySize);
        private readonly SensitiveBuffer _authenticationKey = new SensitiveBuffer(KeySize);
        private readonly ContainerHeader _header;

        private ContainerKey(ContainerHeader header)
        {
            _header = header;
        }

        /// <summary>
        /// Creates a key with a new salt.
        /// </summary>
        public static ContainerKey Create(ContainerKind kind, SecureString password)
        {
            return Derive(ContainerHeader.Create(kind), password);
        }

        public static ContainerKey Derive(ContainerHeader header, SecureString password)
        {
            ContainerKey key = new ContainerKey(header);
            byte[] deviceSecret = null;

            try
            {
                deviceSecret = header.GetDeviceSecret();

                using (SensitiveBuffer passwordBytes = SensitiveBuffer.FromSecureString(password))
                using (SensitiveBuffer derived = new SensitiveBuffer(2 * KeySize))
                {
                    Argon2id.DeriveKey(passwordBytes.Bytes, header.Salt, deviceSecret, Array.Empty<byte>(), header.Parameters, derived.Bytes);
                    Buffer.BlockCopy(derived.Bytes, 0, key._encryptionKey.Bytes, 0, KeySize);
                    Buffer.BlockCopy(derived.Bytes, KeySize, key._authenticationKey.Bytes, 0, KeySize);
                }

                return key;
            }
            catch
            {
                key.Dispose();
                throw;
            }
            finally
            {
                if (deviceSecret != null)
                {
                    Array.Clear(deviceSecret, 0, deviceSecret.Length);
                }
            }
        }

        /// <summary>
        /// Restores a key from the result of <see cref="Export"/>.
        /// </summary>
        public static ContainerKey Import(byte[] data, ContainerKind kind)
        {
            ContainerHeader header = ContainerHeader.Parse(data, kind);

            if (data.Length != header.Size + (2 * KeySize))
            {
                throw new VaultException(VaultError.Damaged);
            }

            ContainerKey key = new ContainerKey(header);
            Buffer.BlockCopy(data, header.Size, key._encryptionKey.Bytes, 0, KeySize);
            Buffer.BlockCopy(data, header.Size + KeySize, key._authenticationKey.Bytes, 0, KeySize);
            return key;
        }

        /// <summary>
        /// Returns the header and both keys, so that the key can be used later without the password. The caller erases the result.
        /// </summary>
        public byte[] Export()
        {
            byte[] header = _header.ToArray();
            byte[] data = new byte[header.Length + (2 * KeySize)];
            Buffer.BlockCopy(header, 0, data, 0, header.Length);
            Buffer.BlockCopy(_encryptionKey.Bytes, 0, data, header.Length, KeySize);
            Buffer.BlockCopy(_authenticationKey.Bytes, 0, data, header.Length + KeySize, KeySize);
            return data;
        }

        /// <summary>
        /// Determines whether this key was derived from the given password.
        /// </summary>
        public bool Matches(SecureString password)
        {
            using (ContainerKey other = Derive(_header, password))
            {
                return CryptographicHelper.FixedTimeEquals(_authenticationKey.Bytes, 0, other._authenticationKey.Bytes, 0, KeySize);
            }
        }

        /// <summary>
        /// Encrypts the content and returns the complete file.
        /// </summary>
        public byte[] Encrypt(byte[] plaintext)
        {
            byte[] header = _header.ToArray();
            byte[] initializationVector = CryptographicHelper.GetRandomBytes(BlockSize);
            byte[] ciphertext;

            using (Aes aes = CreateAes())
            using (ICryptoTransform encryptor = aes.CreateEncryptor(_encryptionKey.Bytes, initializationVector))
            {
                ciphertext = encryptor.TransformFinalBlock(plaintext, 0, plaintext.Length);
            }

            int authenticatedLength = header.Length + BlockSize + ciphertext.Length;
            byte[] container = new byte[authenticatedLength + TagSize];
            Buffer.BlockCopy(header, 0, container, 0, header.Length);
            Buffer.BlockCopy(initializationVector, 0, container, header.Length, BlockSize);
            Buffer.BlockCopy(ciphertext, 0, container, header.Length + BlockSize, ciphertext.Length);
            Buffer.BlockCopy(ComputeTag(container, authenticatedLength), 0, container, authenticatedLength, TagSize);
            return container;
        }

        /// <summary>
        /// Authenticates and decrypts a complete file. The caller erases the result.
        /// </summary>
        public byte[] Decrypt(byte[] container)
        {
            int ciphertextOffset = _header.Size + BlockSize;
            int authenticatedLength = container.Length - TagSize;
            int ciphertextLength = authenticatedLength - ciphertextOffset;

            if (ciphertextLength < BlockSize || ciphertextLength % BlockSize != 0)
            {
                throw new VaultException(VaultError.Damaged);
            }

            byte[] tag = ComputeTag(container, authenticatedLength);

            if (!CryptographicHelper.FixedTimeEquals(tag, 0, container, authenticatedLength, TagSize))
            {
                throw new VaultException(VaultError.IncorrectPassword);
            }

            byte[] initializationVector = new byte[BlockSize];
            Buffer.BlockCopy(container, _header.Size, initializationVector, 0, BlockSize);

            using (Aes aes = CreateAes())
            using (ICryptoTransform decryptor = aes.CreateDecryptor(_encryptionKey.Bytes, initializationVector))
            {
                return decryptor.TransformFinalBlock(container, ciphertextOffset, ciphertextLength);
            }
        }

        public void Dispose()
        {
            _encryptionKey.Dispose();
            _authenticationKey.Dispose();
        }

        private static Aes CreateAes()
        {
            return new AesCryptoServiceProvider
            {
                KeySize = KeySize * 8,
                Mode = CipherMode.CBC,
                Padding = PaddingMode.PKCS7
            };
        }

        private byte[] ComputeTag(byte[] container, int length)
        {
            using (HMACSHA256 hmac = new HMACSHA256(_authenticationKey.Bytes))
            {
                return hmac.ComputeHash(container, 0, length);
            }
        }
    }
}
