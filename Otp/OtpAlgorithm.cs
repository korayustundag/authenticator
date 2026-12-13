namespace Authenticator.Otp
{
    /// <summary>
    /// The hash function of a one-time password. The values are part of the file format.
    /// </summary>
    internal enum OtpAlgorithm : byte
    {
        Sha1 = 0,
        Sha256 = 1,
        Sha512 = 2
    }
}
