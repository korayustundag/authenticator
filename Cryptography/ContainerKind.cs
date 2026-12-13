namespace Authenticator.Cryptography
{
    /// <summary>
    /// The purpose of an encrypted file. The values are part of the file format.
    /// </summary>
    internal enum ContainerKind : byte
    {
        /// <summary>
        /// The local vault, bound to the master password and the Windows account.
        /// </summary>
        Vault = 1,

        /// <summary>
        /// A portable backup, bound to a backup password only.
        /// </summary>
        Backup = 2,

        /// <summary>
        /// The key of the vault while it is remembered for the Windows session, bound to the PIN and the Windows account.
        /// </summary>
        SessionKey = 3
    }
}
