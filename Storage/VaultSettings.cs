namespace Authenticator.Storage
{
    /// <summary>
    /// User preferences. They are stored inside the vault so they cannot be weakened from outside.
    /// </summary>
    internal sealed class VaultSettings
    {
        public static readonly VaultSettings Default = new VaultSettings(5, true, true);

        public VaultSettings(int autoLockMinutes, bool lockWithWindows, bool clearClipboard)
        {
            AutoLockMinutes = autoLockMinutes;
            LockWithWindows = lockWithWindows;
            ClearClipboard = clearClipboard;
        }

        /// <summary>
        /// Gets the period of inactivity after which the vault is locked, or 0 to disable the automatic lock.
        /// </summary>
        public int AutoLockMinutes { get; }

        public bool LockWithWindows { get; }

        public bool ClearClipboard { get; }
    }
}
