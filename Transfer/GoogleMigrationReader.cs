using System;
using System.IO;
using System.Text;
using Authenticator.Otp;

namespace Authenticator.Transfer
{
    /// <summary>
    /// Reads otpauth-migration:// links, the content of the QR codes shown by "Transfer accounts" in Google Authenticator.
    /// The payload is a Protocol Buffers message.
    /// </summary>
    internal static class GoogleMigrationReader
    {
        private const string Prefix = "otpauth-migration://offline?data=";
        private const int VarintWireType = 0;
        private const int Fixed64WireType = 1;
        private const int LengthDelimitedWireType = 2;
        private const int Fixed32WireType = 5;

        public static bool IsMatch(string text) => text.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Adds the accounts of the link to <paramref name="result"/>.
        /// </summary>
        public static void Read(string text, ImportResult result)
        {
            byte[] payload = null;

            try
            {
                string data = text.Substring(Prefix.Length).Split('&')[0];
                payload = Convert.FromBase64String(Uri.UnescapeDataString(data).Replace(' ', '+'));
                ReadPayload(payload, result);
            }
            catch (Exception exception) when (exception is FormatException
                || exception is IOException
                || exception is InvalidDataException)
            {
                result.UnsupportedCount++;
            }
            finally
            {
                if (payload != null)
                {
                    Array.Clear(payload, 0, payload.Length);
                }
            }
        }

        private static void ReadPayload(byte[] payload, ImportResult result)
        {
            using (BinaryReader reader = new BinaryReader(new MemoryStream(payload, writable: false)))
            {
                while (TryReadField(reader, out int field, out long number, out byte[] bytes))
                {
                    if (field == 1 && bytes != null)
                    {
                        ReadAccount(bytes, result);
                    }
                    else if (field == 3)
                    {
                        result.BatchSize = Math.Max(result.BatchSize, (int)number);
                    }
                }
            }

            result.BatchesRead++;
        }

        private static void ReadAccount(byte[] message, ImportResult result)
        {
            byte[] secret = Array.Empty<byte>();
            string name = string.Empty;
            string issuer = string.Empty;
            long algorithm = 0;
            long digits = 0;
            long type = 0;
            long counter = 0;

            using (BinaryReader reader = new BinaryReader(new MemoryStream(message, writable: false)))
            {
                while (TryReadField(reader, out int field, out long number, out byte[] bytes))
                {
                    switch (field)
                    {
                        case 1:
                            secret = bytes ?? secret;
                            break;
                        case 2:
                            name = bytes == null ? name : Encoding.UTF8.GetString(bytes);
                            break;
                        case 3:
                            issuer = bytes == null ? issuer : Encoding.UTF8.GetString(bytes);
                            break;
                        case 4:
                            algorithm = number;
                            break;
                        case 5:
                            digits = number;
                            break;
                        case 6:
                            type = number;
                            break;
                        case 7:
                            counter = number;
                            break;
                    }
                }
            }

            Array.Clear(message, 0, message.Length);

            // Algorithm 4 is MD5, which no common service uses. Zero means "unspecified" for all enumerations.
            if (secret.Length == 0 || algorithm < 0 || algorithm > 3 || digits < 0 || digits > 2 || type < 0 || type > 2 || counter < 0)
            {
                result.UnsupportedCount++;
                return;
            }

            OtpAuthUri.SplitLabel(name, out string labelIssuer, out string accountName);

            result.Accounts.Add(new OtpAccount(
                issuer.Length > 0 ? issuer.Trim() : labelIssuer,
                accountName,
                secret,
                type == 1 ? OtpType.Hotp : OtpType.Totp,
                algorithm == 0 ? OtpAlgorithm.Sha1 : (OtpAlgorithm)(algorithm - 1),
                digits == 2 ? 8 : 6,
                OtpAccount.DefaultPeriod,
                counter));
        }

        private static bool TryReadField(BinaryReader reader, out int field, out long number, out byte[] bytes)
        {
            field = 0;
            number = 0;
            bytes = null;

            if (reader.BaseStream.Position == reader.BaseStream.Length)
            {
                return false;
            }

            long tag = ReadVarint(reader);
            field = (int)(tag >> 3);

            switch ((int)(tag & 7))
            {
                case VarintWireType:
                    number = ReadVarint(reader);
                    return true;
                case Fixed64WireType:
                    number = reader.ReadInt64();
                    return true;
                case LengthDelimitedWireType:
                    long length = ReadVarint(reader);

                    if (length < 0 || length > reader.BaseStream.Length - reader.BaseStream.Position)
                    {
                        throw new InvalidDataException();
                    }

                    bytes = reader.ReadBytes((int)length);
                    return true;
                case Fixed32WireType:
                    number = reader.ReadInt32();
                    return true;
                default:
                    throw new InvalidDataException();
            }
        }

        private static long ReadVarint(BinaryReader reader)
        {
            long value = 0;

            for (int shift = 0; shift < 64; shift += 7)
            {
                byte current = reader.ReadByte();
                value |= (long)(current & 0x7F) << shift;

                if ((current & 0x80) == 0)
                {
                    return value;
                }
            }

            throw new InvalidDataException();
        }
    }
}
