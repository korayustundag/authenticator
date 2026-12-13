namespace Authenticator.Otp
{
    /// <summary>
    /// The kind of one-time password. The values are part of the file format.
    /// </summary>
    internal enum OtpType : byte
    {
        /// <summary>
        /// Time-based (RFC 6238).
        /// </summary>
        Totp = 0,

        /// <summary>
        /// Counter-based (RFC 4226).
        /// </summary>
        Hotp = 1
    }
}
