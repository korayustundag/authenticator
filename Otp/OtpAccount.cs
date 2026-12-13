using System;
using System.Linq;

namespace Authenticator.Otp
{
    /// <summary>
    /// An immutable account that generates one-time passwords.
    /// </summary>
    internal sealed class OtpAccount : IComparable<OtpAccount>
    {
        public const int DefaultDigits = 6;
        public const int MinDigits = 6;
        public const int MaxDigits = 8;
        public const int DefaultPeriod = 30;
        public const int MaxPeriod = 3600;

        public OtpAccount(
            string issuer,
            string name,
            byte[] secret,
            OtpType type = OtpType.Totp,
            OtpAlgorithm algorithm = OtpAlgorithm.Sha1,
            int digits = DefaultDigits,
            int period = DefaultPeriod,
            long counter = 0)
        {
            if (secret.Length == 0)
            {
                throw new ArgumentException("The secret key is empty.", nameof(secret));
            }

            if (type > OtpType.Hotp)
            {
                throw new ArgumentOutOfRangeException(nameof(type));
            }

            if (algorithm > OtpAlgorithm.Sha512)
            {
                throw new ArgumentOutOfRangeException(nameof(algorithm));
            }

            if (digits < MinDigits || digits > MaxDigits)
            {
                throw new ArgumentOutOfRangeException(nameof(digits));
            }

            if (period < 1 || period > MaxPeriod)
            {
                throw new ArgumentOutOfRangeException(nameof(period));
            }

            if (counter < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(counter));
            }

            Issuer = issuer;
            Name = name;
            Secret = secret;
            Type = type;
            Algorithm = algorithm;
            Digits = digits;
            Period = period;
            Counter = counter;
        }

        public string Issuer { get; }

        public string Name { get; }

        /// <summary>
        /// Gets the issuer, or the name if there is no issuer.
        /// </summary>
        public string Title => Issuer.Length > 0 ? Issuer : Name;

        public byte[] Secret { get; }

        public OtpType Type { get; }

        public OtpAlgorithm Algorithm { get; }

        public int Digits { get; }

        /// <summary>
        /// Gets the number of seconds a time-based code is valid.
        /// </summary>
        public int Period { get; }

        /// <summary>
        /// Gets the counter value of the next counter-based code.
        /// </summary>
        public long Counter { get; }

        public OtpAccount WithLabel(string issuer, string name)
        {
            return new OtpAccount(issuer, name, Secret, Type, Algorithm, Digits, Period, Counter);
        }

        public OtpAccount WithCounter(long counter)
        {
            return new OtpAccount(Issuer, Name, Secret, Type, Algorithm, Digits, Period, counter);
        }

        /// <summary>
        /// Determines whether both accounts have the same label and generate the same codes. The counter is ignored.
        /// </summary>
        public bool IsSameAs(OtpAccount other)
        {
            return Type == other.Type
                && Algorithm == other.Algorithm
                && Digits == other.Digits
                && (Type == OtpType.Hotp || Period == other.Period)
                && Issuer == other.Issuer
                && Name == other.Name
                && Secret.SequenceEqual(other.Secret);
        }

        public int CompareTo(OtpAccount other)
        {
            int result = StringComparer.InvariantCultureIgnoreCase.Compare(Title, other.Title);
            return result != 0 ? result : StringComparer.InvariantCultureIgnoreCase.Compare(Name, other.Name);
        }

        public void EraseSecret() => Array.Clear(Secret, 0, Secret.Length);
    }
}
