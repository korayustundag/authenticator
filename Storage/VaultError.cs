namespace Authenticator.Storage
{
    internal enum VaultError
    {
        IncorrectPassword,
        Damaged,
        UnsupportedVersion,
        UnexpectedKind,
        WrongWindowsAccount
    }
}
