using System;
using System.Collections.Generic;
using System.Security;
using System.Threading.Tasks;
using Authenticator.Helpers;
using Authenticator.Otp;
using Authenticator.Storage;

namespace Authenticator.Views
{
    /// <summary>
    /// The services that the main window offers to the views.
    /// </summary>
    internal interface IShell
    {
        /// <summary>
        /// Gets the unlocked vault, or <see langword="null"/> while the vault is locked.
        /// </summary>
        VaultSession Session { get; }

        ClipboardService ClipboardService { get; }

        bool IsAlwaysOnTop { get; }

        /// <summary>
        /// Shows the accounts of a vault that was just created or unlocked.
        /// </summary>
        void OpenSession(VaultSession session);

        void Lock();

        void ShowSetup();

        /// <summary>
        /// Asks for the master password.
        /// </summary>
        void ShowUnlock(string message);

        void ShowAccounts();

        void ShowAddAccount();

        void ShowEditAccount(OtpAccount account);

        void ShowSettings();

        void ShowChangePassword();

        void ShowPinSettings();

        void ShowExport();

        /// <summary>
        /// Saves the preference and applies it to the window.
        /// </summary>
        void SetAlwaysOnTop(bool isEnabled);

        void ShowToast(string message);

        Task ShowMessageAsync(string title, string message);

        Task<bool> ConfirmAsync(string title, string message, string confirmText, bool isDestructive);

        Task<SecureString> PromptPasswordAsync(string title, string message, string error);

        /// <summary>
        /// Runs work on another thread while the views are disabled.
        /// </summary>
        Task<T> RunBusyAsync<T>(Func<T> work);

        /// <summary>
        /// Changes the vault or a preference and reports an error if it cannot be saved.
        /// </summary>
        Task<bool> TryChangeAsync(Action change);

        /// <summary>
        /// Hides the application, lets the user select a part of the screen and returns the texts of the QR codes in it, or
        /// <see langword="null"/> if the user cancels.
        /// </summary>
        Task<IReadOnlyList<string>> ScanScreenAsync();
    }
}
