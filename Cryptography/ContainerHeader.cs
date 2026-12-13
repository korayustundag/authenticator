using System;
using System.IO;
using System.Security.Cryptography;
using Authenticator.Storage;

namespace Authenticator.Cryptography
{
    /// <summary>
    /// The unencrypted but authenticated start of an encrypted container.
    /// </summary>
    /// <remarks>
    /// Layout (little-endian): magic (4), version (1), kind (1), memory in KiB (4), iterations (4), parallelism (4),
    /// salt (32), length of the protected device secret (4), protected device secret.
    /// </remarks>
    internal sealed class ContainerHeader
    {
        private const int Magic = 0x48545541; // "AUTH"
        private const byte CurrentVersion = 1;
        private const int SaltSize = 32;
        private const int DeviceSecretSize = 32;
        private const int FixedSize = 54;
        private const int MaxProtectedSecretSize = 4096;

        private readonly byte[] _protectedDeviceSecret;

        private ContainerHeader(ContainerKind kind, Argon2Parameters parameters, byte[] salt, byte[] protectedDeviceSecret)
        {
            Kind = kind;
            Parameters = parameters;
            Salt = salt;
            _protectedDeviceSecret = protectedDeviceSecret;
        }

        public ContainerKind Kind { get; }

        public Argon2Parameters Parameters { get; }

        public byte[] Salt { get; }

        public int Size => FixedSize + _protectedDeviceSecret.Length;

        /// <summary>
        /// Creates a header with a new salt and, except for backups, a new device secret protected by the Windows account (DPAPI).
        /// </summary>
        public static ContainerHeader Create(ContainerKind kind)
        {
            byte[] salt = CryptographicHelper.GetRandomBytes(SaltSize);
            byte[] protectedDeviceSecret = Array.Empty<byte>();

            if (kind != ContainerKind.Backup)
            {
                byte[] deviceSecret = CryptographicHelper.GetRandomBytes(DeviceSecretSize);
                protectedDeviceSecret = ProtectedData.Protect(deviceSecret, salt, DataProtectionScope.CurrentUser);
                Array.Clear(deviceSecret, 0, deviceSecret.Length);
            }

            Argon2Parameters parameters = kind == ContainerKind.SessionKey ? Argon2Parameters.Pin : Argon2Parameters.Default;
            return new ContainerHeader(kind, parameters, salt, protectedDeviceSecret);
        }

        public static bool HasMagic(byte[] data) => data.Length >= sizeof(int) && BitConverter.ToInt32(data, 0) == Magic;

        public static ContainerHeader Parse(byte[] data, ContainerKind expectedKind)
        {
            if (data.Length < FixedSize || !HasMagic(data))
            {
                throw new VaultException(VaultError.Damaged);
            }

            using (BinaryReader reader = new BinaryReader(new MemoryStream(data, writable: false)))
            {
                reader.ReadInt32();

                if (reader.ReadByte() != CurrentVersion)
                {
                    throw new VaultException(VaultError.UnsupportedVersion);
                }

                ContainerKind kind = (ContainerKind)reader.ReadByte();

                if (kind != expectedKind)
                {
                    throw new VaultException(VaultError.UnexpectedKind);
                }

                Argon2Parameters parameters = new Argon2Parameters(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
                byte[] salt = reader.ReadBytes(SaltSize);
                int protectedLength = reader.ReadInt32();

                if (!parameters.IsWithinLimits
                    || protectedLength < 0
                    || protectedLength > MaxProtectedSecretSize
                    || protectedLength > data.Length - FixedSize
                    || (protectedLength == 0) != (kind == ContainerKind.Backup))
                {
                    throw new VaultException(VaultError.Damaged);
                }

                return new ContainerHeader(kind, parameters, salt, reader.ReadBytes(protectedLength));
            }
        }

        public byte[] ToArray()
        {
            byte[] data = new byte[Size];

            using (BinaryWriter writer = new BinaryWriter(new MemoryStream(data)))
            {
                writer.Write(Magic);
                writer.Write(CurrentVersion);
                writer.Write((byte)Kind);
                writer.Write(Parameters.MemoryKiB);
                writer.Write(Parameters.Iterations);
                writer.Write(Parameters.Parallelism);
                writer.Write(Salt);
                writer.Write(_protectedDeviceSecret.Length);
                writer.Write(_protectedDeviceSecret);
            }

            return data;
        }

        /// <summary>
        /// Returns the device secret, or an empty array for backups. The caller erases the result.
        /// </summary>
        public byte[] GetDeviceSecret()
        {
            if (_protectedDeviceSecret.Length == 0)
            {
                return Array.Empty<byte>();
            }

            try
            {
                return ProtectedData.Unprotect(_protectedDeviceSecret, Salt, DataProtectionScope.CurrentUser);
            }
            catch (CryptographicException exception)
            {
                throw new VaultException(VaultError.WrongWindowsAccount, exception);
            }
        }
    }
}
