using System;
using System.Globalization;
using System.Text;

namespace Authenticator.Otp
{
    /// <summary>
    /// Reads and writes otpauth:// links, the content of the QR codes shown by most websites.
    /// </summary>
    internal static class OtpAuthUri
    {
        public const string Prefix = "otpauth://";

        public static bool IsMatch(string text) => text.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

        public static bool TryParse(string text, out OtpAccount account)
        {
            account = null;

            if (!IsMatch(text))
            {
                return false;
            }

            string[] parts = text.Substring(Prefix.Length).Split(new[] { '?' }, 2);
            int separator = parts[0].IndexOf('/');

            if (parts.Length != 2 || separator < 0)
            {
                return false;
            }

            OtpType type;

            switch (parts[0].Substring(0, separator).ToUpperInvariant())
            {
                case "TOTP":
                    type = OtpType.Totp;
                    break;
                case "HOTP":
                    type = OtpType.Hotp;
                    break;
                default:
                    return false;
            }

            string label = parts[0].Substring(separator + 1);
            string issuer;
            string name;

            // A literal colon separates the two parts. Some websites escape it, and it can also be a part of the issuer.
            if (label.IndexOf(':') >= 0)
            {
                SplitLabel(label, out issuer, out name);
                issuer = Uri.UnescapeDataString(issuer).Trim();
                name = Uri.UnescapeDataString(name).Trim();
            }
            else
            {
                SplitLabel(Uri.UnescapeDataString(label), out issuer, out name);
            }

            byte[] secret = null;
            OtpAlgorithm algorithm = OtpAlgorithm.Sha1;
            int digits = OtpAccount.DefaultDigits;
            int period = OtpAccount.DefaultPeriod;
            long counter = 0;

            foreach (string parameter in parts[1].Split('&'))
            {
                int equalsIndex = parameter.IndexOf('=');

                if (equalsIndex <= 0)
                {
                    continue;
                }

                string value = Uri.UnescapeDataString(parameter.Substring(equalsIndex + 1).Replace('+', ' ')).Trim();
                bool isValid = true;

                switch (parameter.Substring(0, equalsIndex).ToUpperInvariant())
                {
                    case "SECRET":
                        isValid = Base32.TryDecode(value, out secret);
                        break;
                    case "ISSUER":
                        // The parameter takes precedence over the prefix of the label.
                        issuer = value.Length > 0 ? value : issuer;
                        break;
                    case "ALGORITHM":
                        isValid = TryParseAlgorithm(value, out algorithm);
                        break;
                    case "DIGITS":
                        isValid = TryParseNumber(value, OtpAccount.MinDigits, OtpAccount.MaxDigits, out digits);
                        break;
                    case "PERIOD":
                        isValid = TryParseNumber(value, 1, OtpAccount.MaxPeriod, out period);
                        break;
                    case "COUNTER":
                        isValid = long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out counter);
                        break;
                }

                if (!isValid)
                {
                    return false;
                }
            }

            if (secret == null)
            {
                return false;
            }

            account = new OtpAccount(issuer, name, secret, type, algorithm, digits, period, counter);
            return true;
        }

        public static string Format(OtpAccount account)
        {
            StringBuilder builder = new StringBuilder(Prefix);
            builder.Append(account.Type == OtpType.Totp ? "totp/" : "hotp/");

            if (account.Issuer.Length > 0)
            {
                builder.Append(Uri.EscapeDataString(account.Issuer)).Append(':');
            }

            builder.Append(Uri.EscapeDataString(account.Name));
            builder.Append("?secret=").Append(Base32.Encode(account.Secret));

            if (account.Issuer.Length > 0)
            {
                builder.Append("&issuer=").Append(Uri.EscapeDataString(account.Issuer));
            }

            builder.Append("&algorithm=").Append(account.Algorithm.ToString().ToUpperInvariant());
            builder.Append("&digits=").Append(account.Digits.ToString(CultureInfo.InvariantCulture));

            if (account.Type == OtpType.Totp)
            {
                builder.Append("&period=").Append(account.Period.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                builder.Append("&counter=").Append(account.Counter.ToString(CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }

        /// <summary>
        /// Splits a label of the form "issuer:name". The issuer is optional.
        /// </summary>
        public static void SplitLabel(string label, out string issuer, out string name)
        {
            int colon = label.IndexOf(':');
            issuer = colon < 0 ? string.Empty : label.Substring(0, colon).Trim();
            name = label.Substring(colon + 1).Trim();
        }

        private static bool TryParseAlgorithm(string value, out OtpAlgorithm algorithm)
        {
            switch (value.Replace("-", string.Empty).ToUpperInvariant())
            {
                case "SHA1":
                    algorithm = OtpAlgorithm.Sha1;
                    return true;
                case "SHA256":
                    algorithm = OtpAlgorithm.Sha256;
                    return true;
                case "SHA512":
                    algorithm = OtpAlgorithm.Sha512;
                    return true;
                default:
                    algorithm = default(OtpAlgorithm);
                    return false;
            }
        }

        private static bool TryParseNumber(string value, int minimum, int maximum, out int number)
        {
            return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number)
                && number >= minimum
                && number <= maximum;
        }
    }
}
