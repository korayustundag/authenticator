using System.Windows;
using System.Windows.Controls;
using Authenticator.Otp;

namespace Authenticator.Views
{
    /// <summary>
    /// Changes the label of an account.
    /// </summary>
    public partial class EditAccountView : UserControl
    {
        private readonly IShell _shell;
        private readonly OtpAccount _account;

        internal EditAccountView(IShell shell, OtpAccount account)
        {
            _shell = shell;
            _account = account;
            InitializeComponent();
            IssuerInput.Text = account.Issuer;
            NameInput.Text = account.Name;
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e) => IssuerInput.Focus();

        private void CancelButton_Click(object sender, RoutedEventArgs e) => _shell.ShowAccounts();

        private async void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            string issuer = IssuerInput.Text.Trim();
            string name = NameInput.Text.Trim();

            if (issuer.Length == 0 && name.Length == 0)
            {
                ErrorText.Text = "Enter an issuer or an account name.";
                return;
            }

            if (await _shell.TryChangeAsync(() => _shell.Session.Replace(_account, _account.WithLabel(issuer, name))))
            {
                _shell.ShowAccounts();
                _shell.ShowToast("Changes saved");
            }
        }
    }
}
