using System;
using System.Security;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Authenticator.Controls
{
    /// <summary>
    /// A message, question or password prompt that covers the window. Unlike a separate window it can be dismissed when the vault is locked.
    /// </summary>
    public partial class DialogOverlay : UserControl
    {
        private TaskCompletionSource<bool> _completion;

        public DialogOverlay()
        {
            InitializeComponent();
        }

        public bool IsOpen => _completion != null;

        public Task ShowMessageAsync(string title, string message)
        {
            CancelButton.Visibility = Visibility.Collapsed;
            return ShowAsync(title, message, "OK", isDestructive: false, hasPassword: false);
        }

        public Task<bool> ConfirmAsync(string title, string message, string confirmText, bool isDestructive)
        {
            CancelButton.Visibility = Visibility.Visible;
            return ShowAsync(title, message, confirmText, isDestructive, hasPassword: false);
        }

        /// <summary>
        /// Asks for a password. Returns <see langword="null"/> if the user cancels.
        /// </summary>
        public async Task<SecureString> PromptPasswordAsync(string title, string message, string error)
        {
            CancelButton.Visibility = Visibility.Visible;
            ErrorText.Text = error ?? string.Empty;

            try
            {
                bool isConfirmed = await ShowAsync(title, message, "Continue", isDestructive: false, hasPassword: true);
                return isConfirmed ? PasswordInput.SecurePassword : null;
            }
            finally
            {
                PasswordInput.Clear();
            }
        }

        /// <summary>
        /// Closes the dialog as if the user had canceled it.
        /// </summary>
        public void Dismiss() => Close(false);

        private Task<bool> ShowAsync(string title, string message, string confirmText, bool isDestructive, bool hasPassword)
        {
            Dismiss();
            TitleText.Text = title;
            MessageText.Text = message;
            ConfirmButton.Content = confirmText;
            ConfirmButton.Style = (Style)FindResource(isDestructive ? "DangerButtonStyle" : "PrimaryButtonStyle");
            PasswordPanel.Visibility = hasPassword ? Visibility.Visible : Visibility.Collapsed;
            Visibility = Visibility.Visible;

            UIElement focusTarget = hasPassword ? (UIElement)PasswordInput : isDestructive ? CancelButton : ConfirmButton;
            Dispatcher.BeginInvoke(new Action(() => focusTarget.Focus()), DispatcherPriority.Input);

            _completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            return _completion.Task;
        }

        private void Close(bool result)
        {
            TaskCompletionSource<bool> completion = _completion;

            if (completion != null)
            {
                _completion = null;
                Visibility = Visibility.Collapsed;
                completion.SetResult(result);
            }
        }

        private void ConfirmButton_Click(object sender, RoutedEventArgs e)
        {
            if (PasswordPanel.Visibility == Visibility.Visible && PasswordInput.SecurePassword.Length == 0)
            {
                ErrorText.Text = "Enter the password.";
                PasswordInput.Focus();
                return;
            }

            Close(true);
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e) => Close(false);
    }
}
