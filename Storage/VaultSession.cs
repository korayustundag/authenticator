using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security;
using Authenticator.Cryptography;
using Authenticator.Otp;

namespace Authenticator.Storage
{
    /// <summary>
    /// An unlocked vault. Every change is written to disk before it becomes visible. Disposing the session locks the vault.
    /// </summary>
    internal sealed class VaultSession : IDisposable
    {
        private readonly string _path;
        private ContainerKey _key;
        private PinKey _pinKey;
        private OtpAccount[] _accounts;

        private VaultSession(string path, ContainerKey key, PinKey pinKey, OtpAccount[] accounts, VaultSettings settings)
        {
            _path = path;
            _key = key;
            _pinKey = pinKey;
            _accounts = accounts;
            Settings = settings;
        }

        public static string DefaultPath { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Authenticator", "vault.dat");

        /// <summary>
        /// Gets the accounts sorted by title and name.
        /// </summary>
        public IReadOnlyList<OtpAccount> Accounts => _accounts;

        public VaultSettings Settings { get; private set; }

        public bool IsLocked => _key == null;

        public bool HasPin => _pinKey != null;

        /// <summary>
        /// Creates an empty vault. The PIN is optional.
        /// </summary>
        public static VaultSession Create(string path, SecureString password, SecureString pin)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            ContainerKey key = ContainerKey.Create(ContainerKind.Vault, password);
            VaultSession session = new VaultSession(path, key, null, Array.Empty<OtpAccount>(), VaultSettings.Default);

            try
            {
                session._pinKey = pin == null ? null : PinKey.Create(pin);
                session.Commit(session._accounts, session.Settings);
                session.UpdatePinRecord();
                return session;
            }
            catch
            {
                session.Dispose();
                throw;
            }
        }

        public static VaultSession Open(string path, SecureString password)
        {
            byte[] container = File.ReadAllBytes(path);
            VaultSession session = Open(path, container, ContainerKey.Derive(ContainerHeader.Parse(container, ContainerKind.Vault), password));
            session.UpdatePinRecord();
            return session;
        }

        /// <summary>
        /// Opens the vault with the PIN. Returns <see langword="null"/> if the PIN is incorrect or no longer accepted.
        /// </summary>
        public static VaultSession TryOpenWithPin(string path, SecureString pin)
        {
            // The file is read first, so an unreadable file does not cost an attempt.
            byte[] container = File.ReadAllBytes(path);
            ContainerKey key = PinStore.TryUnlock(path, pin);

            if (key == null)
            {
                return null;
            }

            try
            {
                return Open(path, container, key);
            }
            catch (VaultException)
            {
                // The file is not the one the key was remembered for. Opening it with the master password reports the reason.
                PinStore.Delete(path);
                return null;
            }
        }

        /// <summary>
        /// Renames a vault that can no longer be opened so that a new one can be created, and returns its new path.
        /// </summary>
        public static string SetAside(string path)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string newPath = Path.Combine(Path.GetDirectoryName(path), "vault-" + timestamp + ".old");
            File.Move(path, newPath);
            PinStore.Delete(path);
            return newPath;
        }

        public bool VerifyPassword(SecureString password) => _key.Matches(password);

        /// <summary>
        /// Encrypts the vault with a new password, a new salt and a new device secret.
        /// </summary>
        public void ChangePassword(SecureString newPassword)
        {
            ContainerKey newKey = ContainerKey.Create(ContainerKind.Vault, newPassword);

            try
            {
                Write(newKey, _pinKey, _accounts, Settings);
            }
            catch
            {
                newKey.Dispose();
                throw;
            }

            ContainerKey oldKey = _key;
            _key = newKey;
            oldKey.Dispose();
            UpdatePinRecord();
        }

        /// <summary>
        /// Sets or changes the PIN. Returns <see langword="false"/> if Windows does not allow to remember the vault key.
        /// </summary>
        public bool TrySetPin(SecureString pin)
        {
            PinKey newPinKey = PinKey.Create(pin);

            try
            {
                if (!PinStore.TrySave(_path, newPinKey, _key))
                {
                    newPinKey.Dispose();
                    return false;
                }

                Write(_key, newPinKey, _accounts, Settings);
            }
            catch
            {
                newPinKey.Dispose();
                UpdatePinRecord();
                throw;
            }

            _pinKey?.Dispose();
            _pinKey = newPinKey;
            return true;
        }

        public void RemovePin()
        {
            Write(_key, null, _accounts, Settings);
            _pinKey?.Dispose();
            _pinKey = null;
            UpdatePinRecord();
        }

        public void UpdateSettings(VaultSettings settings) => Commit(_accounts, settings);

        /// <summary>
        /// Adds the accounts that are not in the vault yet and returns how many were added.
        /// </summary>
        public int Add(IEnumerable<OtpAccount> accounts)
        {
            List<OtpAccount> updated = new List<OtpAccount>(_accounts);

            foreach (OtpAccount account in accounts)
            {
                if (!updated.Exists(account.IsSameAs))
                {
                    updated.Add(account);
                }
            }

            int addedCount = updated.Count - _accounts.Length;

            if (addedCount > 0)
            {
                Commit(Sort(updated), Settings);
            }

            return addedCount;
        }

        public void Replace(OtpAccount oldAccount, OtpAccount newAccount)
        {
            List<OtpAccount> updated = new List<OtpAccount>(_accounts);
            updated[FindIndex(oldAccount)] = newAccount;
            Commit(Sort(updated), Settings);
        }

        public void Remove(OtpAccount account)
        {
            List<OtpAccount> updated = new List<OtpAccount>(_accounts);
            updated.RemoveAt(FindIndex(account));
            Commit(updated.ToArray(), Settings);
            account.EraseSecret();
        }

        public void Dispose()
        {
            if (_key == null)
            {
                return;
            }

            _key.Dispose();
            _key = null;
            _pinKey?.Dispose();
            _pinKey = null;

            foreach (OtpAccount account in _accounts)
            {
                account.EraseSecret();
            }

            _accounts = Array.Empty<OtpAccount>();
        }

        // Takes ownership of the key.
        private static VaultSession Open(string path, byte[] container, ContainerKey key)
        {
            byte[] content = null;
            byte[] pinKeyData = null;

            try
            {
                content = key.Decrypt(container);
                OtpAccount[] accounts = AccountSerializer.Deserialize(content, out VaultSettings settings, out pinKeyData);
                PinKey pinKey = pinKeyData.Length > 0 ? PinKey.Import(pinKeyData) : null;
                return new VaultSession(path, key, pinKey, accounts, settings);
            }
            catch
            {
                key.Dispose();
                throw;
            }
            finally
            {
                Erase(content);
                Erase(pinKeyData);
            }
        }

        private static void Erase(byte[] data)
        {
            if (data != null)
            {
                Array.Clear(data, 0, data.Length);
            }
        }

        private static OtpAccount[] Sort(List<OtpAccount> accounts)
        {
            accounts.Sort();
            return accounts.ToArray();
        }

        private int FindIndex(OtpAccount account)
        {
            int index = Array.IndexOf(_accounts, account);

            if (index < 0)
            {
                throw new ArgumentException("The account is not in the vault.", nameof(account));
            }

            return index;
        }

        private void Commit(OtpAccount[] accounts, VaultSettings settings)
        {
            if (IsLocked)
            {
                throw new ObjectDisposedException(nameof(VaultSession));
            }

            Write(_key, _pinKey, accounts, settings);
            _accounts = accounts;
            Settings = settings;
        }

        // If Windows refuses to remember the key, the master password is simply required every time.
        private void UpdatePinRecord()
        {
            if (_pinKey == null || !PinStore.TrySave(_path, _pinKey, _key))
            {
                PinStore.Delete(_path);
            }
        }

        private void Write(ContainerKey key, PinKey pinKey, OtpAccount[] accounts, VaultSettings settings)
        {
            byte[] pinKeyData = pinKey?.Export() ?? Array.Empty<byte>();
            byte[] content = null;

            try
            {
                content = AccountSerializer.Serialize(accounts, settings, pinKeyData);
                AtomicFile.WriteAllBytes(_path, key.Encrypt(content));
            }
            finally
            {
                Erase(content);
                Erase(pinKeyData);
            }
        }
    }
}
