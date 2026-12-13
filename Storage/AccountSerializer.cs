using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Authenticator.Otp;

namespace Authenticator.Storage
{
    /// <summary>
    /// Converts accounts, settings and the PIN key to the plaintext that is stored inside an encrypted file.
    /// </summary>
    internal static class AccountSerializer
    {
        private const byte CurrentVersion = 1;
        private const int HeaderSize = 32;
        private const int FixedAccountSize = 64;
        private const int MaxBytesPerCharacter = 3;

        /// <summary>
        /// Serializes the content of a vault or a backup. The caller erases the result.
        /// </summary>
        /// <param name="accounts">The accounts.</param>
        /// <param name="settings">The settings, or <see langword="null"/> for a backup.</param>
        /// <param name="pinKey">The exported PIN key, or an empty array if there is no PIN or for a backup.</param>
        public static byte[] Serialize(IReadOnlyCollection<OtpAccount> accounts, VaultSettings settings, byte[] pinKey)
        {
            // The stream never has to grow, so no copies of the secrets are left behind in discarded buffers.
            byte[] buffer = new byte[GetMaxSize(accounts) + pinKey.Length];

            try
            {
                using (MemoryStream stream = new MemoryStream(buffer))
                using (BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8))
                {
                    writer.Write(CurrentVersion);
                    writer.Write(settings != null);

                    if (settings != null)
                    {
                        writer.Write(settings.AutoLockMinutes);
                        writer.Write(settings.LockWithWindows);
                        writer.Write(settings.ClearClipboard);
                        writer.Write(pinKey.Length);
                        writer.Write(pinKey);
                    }

                    writer.Write(accounts.Count);

                    foreach (OtpAccount account in accounts)
                    {
                        writer.Write((byte)account.Type);
                        writer.Write((byte)account.Algorithm);
                        writer.Write((byte)account.Digits);
                        writer.Write(account.Period);
                        writer.Write(account.Counter);
                        writer.Write(account.Issuer);
                        writer.Write(account.Name);
                        writer.Write(account.Secret.Length);
                        writer.Write(account.Secret);
                    }

                    writer.Flush();
                    byte[] result = new byte[stream.Position];
                    Buffer.BlockCopy(buffer, 0, result, 0, result.Length);
                    return result;
                }
            }
            finally
            {
                Array.Clear(buffer, 0, buffer.Length);
            }
        }

        /// <summary>
        /// Reads the content of a vault or a backup. <paramref name="settings"/> receives the defaults if the data has none
        /// and <paramref name="pinKey"/> an empty array if there is no PIN. The caller erases the PIN key.
        /// </summary>
        public static OtpAccount[] Deserialize(byte[] data, out VaultSettings settings, out byte[] pinKey)
        {
            try
            {
                using (BinaryReader reader = new BinaryReader(new MemoryStream(data, writable: false), Encoding.UTF8))
                {
                    if (reader.ReadByte() != CurrentVersion)
                    {
                        throw new VaultException(VaultError.UnsupportedVersion);
                    }

                    settings = VaultSettings.Default;
                    pinKey = Array.Empty<byte>();

                    if (reader.ReadBoolean())
                    {
                        settings = new VaultSettings(reader.ReadInt32(), reader.ReadBoolean(), reader.ReadBoolean());
                        pinKey = reader.ReadBytes(reader.ReadInt32());
                    }

                    int count = reader.ReadInt32();

                    if (count < 0 || count > data.Length)
                    {
                        throw new VaultException(VaultError.Damaged);
                    }

                    OtpAccount[] accounts = new OtpAccount[count];

                    for (int i = 0; i < accounts.Length; i++)
                    {
                        accounts[i] = ReadAccount(reader);
                    }

                    return accounts;
                }
            }
            catch (Exception exception) when (exception is IOException || exception is ArgumentException)
            {
                throw new VaultException(VaultError.Damaged, exception);
            }
        }

        private static OtpAccount ReadAccount(BinaryReader reader)
        {
            OtpType type = (OtpType)reader.ReadByte();
            OtpAlgorithm algorithm = (OtpAlgorithm)reader.ReadByte();
            int digits = reader.ReadByte();
            int period = reader.ReadInt32();
            long counter = reader.ReadInt64();
            string issuer = reader.ReadString();
            string name = reader.ReadString();
            byte[] secret = reader.ReadBytes(reader.ReadInt32());

            return new OtpAccount(issuer, name, secret, type, algorithm, digits, period, counter);
        }

        private static int GetMaxSize(IReadOnlyCollection<OtpAccount> accounts)
        {
            int size = HeaderSize;

            foreach (OtpAccount account in accounts)
            {
                size += FixedAccountSize + ((account.Issuer.Length + account.Name.Length) * MaxBytesPerCharacter) + account.Secret.Length;
            }

            return size;
        }
    }
}
