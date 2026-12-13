using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Authenticator.Helpers;
using Authenticator.Otp;
using Authenticator.Qr;
using Authenticator.Storage;
using Authenticator.Transfer;

namespace Authenticator.Views
{
    /// <summary>
    /// Adds an account from a QR code, a link or a secret key.
    /// </summary>
    public partial class AddAccountView : UserControl
    {
        private readonly IShell _shell;
        private readonly VaultSession _session;

        internal AddAccountView(IShell shell)
        {
            _shell = shell;
            _session = shell.Session;
            InitializeComponent();
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e) => IssuerInput.Focus();

        private void CancelButton_Click(object sender, RoutedEventArgs e) => _shell.ShowAccounts();

        private async void ScreenButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                IReadOnlyList<string> texts = await _shell.ScanScreenAsync();

                if (texts != null)
                {
                    await ApplyQrCodesAsync(texts, "Make sure that the whole QR code is visible and inside the rectangle.");
                }
            }
            catch (Exception exception) when (ErrorHelper.IsExpected(exception))
            {
                await _shell.ShowMessageAsync("Screen not scanned", ErrorHelper.GetMessage(exception));
            }
        }

        private async void FileButton_Click(object sender, RoutedEventArgs e) => await new ImportWorkflow(_shell).ImportFileAsync();

        private async void ClipboardButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (Clipboard.ContainsImage())
                {
                    BitmapSource bitmap = Clipboard.GetImage();

                    if (bitmap != null)
                    {
                        LuminanceImage image = ImageLoader.FromBitmap(bitmap);
                        IReadOnlyList<string> texts = await _shell.RunBusyAsync(() => QrCodeReader.Read(image));
                        await ApplyQrCodesAsync(texts, "The copied image does not contain a readable QR code.");
                        return;
                    }
                }

                ImportResult result = AccountTransfer.ReadLinks(Clipboard.ContainsText() ? Clipboard.GetText() : string.Empty);

                if (result.IsEmpty)
                {
                    await _shell.ShowMessageAsync("Nothing to add", "Copy a picture of a QR code or an otpauth:// link first.");
                }
                else
                {
                    await ApplyAsync(result);
                }
            }
            catch (Exception exception) when (exception is ExternalException || exception is NotSupportedException)
            {
                await _shell.ShowMessageAsync("Clipboard not available", "The content of the clipboard cannot be read. Try again.");
            }
        }

        private async Task ApplyQrCodesAsync(IReadOnlyList<string> texts, string notFoundMessage)
        {
            if (_session.IsLocked)
            {
                return;
            }

            if (texts.Count == 0)
            {
                await _shell.ShowMessageAsync("No QR code found", notFoundMessage);
                return;
            }

            ImportResult result = AccountTransfer.ReadLinks(string.Join("\n", texts));

            if (result.Accounts.Count == 0)
            {
                await _shell.ShowMessageAsync("QR code not supported", "The QR code does not contain an authenticator account.");
                return;
            }

            await ApplyAsync(result);
        }

        // A single account is shown for review. Several accounts are added at once.
        private async Task ApplyAsync(ImportResult result)
        {
            if (result.Accounts.Count == 1 && result.UnsupportedCount == 0 && result.BatchSize <= 1)
            {
                Fill(result.Accounts[0]);
                return;
            }

            await new ImportWorkflow(_shell).ImportAsync(result);
        }

        private void Fill(OtpAccount account)
        {
            IssuerInput.Text = account.Issuer;
            NameInput.Text = account.Name;
            SecretInput.Text = Base32.Encode(account.Secret);
            TypeInput.SelectedIndex = (int)account.Type;
            AlgorithmInput.SelectedIndex = (int)account.Algorithm;
            DigitsInput.SelectedIndex = account.Digits - OtpAccount.MinDigits;
            PeriodInput.Text = account.Period.ToString(CultureInfo.InvariantCulture);
            CounterInput.Text = account.Counter.ToString(CultureInfo.InvariantCulture);
            ErrorText.Text = string.Empty;
            _shell.ShowToast("Check the details and add the account");
        }

        private void SecretInput_TextChanged(object sender, TextChangedEventArgs e)
        {
            // A link that is pasted into the field fills in the whole form.
            if (OtpAuthUri.TryParse(SecretInput.Text.Trim(), out OtpAccount account))
            {
                Fill(account);
            }
        }

        private void TypeInput_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // The event is also raised while the view is being created.
            if (CounterPanel == null)
            {
                return;
            }

            bool isTimeBased = TypeInput.SelectedIndex == (int)OtpType.Totp;
            PeriodPanel.Visibility = isTimeBased ? Visibility.Visible : Visibility.Collapsed;
            CounterPanel.Visibility = isTimeBased ? Visibility.Collapsed : Visibility.Visible;
        }

        private async void AddButton_Click(object sender, RoutedEventArgs e)
        {
            if (!TryCreateAccount(out OtpAccount account, out string error))
            {
                ErrorText.Text = error;
                return;
            }

            int addedCount = 0;

            if (!await _shell.TryChangeAsync(() => addedCount = _session.Add(new[] { account })))
            {
                return;
            }

            if (addedCount == 0)
            {
                ErrorText.Text = "This account already exists.";
                return;
            }

            _shell.ShowAccounts();
            _shell.ShowToast("Account added");
        }

        private bool TryCreateAccount(out OtpAccount account, out string error)
        {
            account = null;
            error = null;
            string issuer = IssuerInput.Text.Trim();
            string name = NameInput.Text.Trim();
            OtpType type = (OtpType)TypeInput.SelectedIndex;
            int period = OtpAccount.DefaultPeriod;
            long counter = 0;

            if (issuer.Length == 0 && name.Length == 0)
            {
                error = "Enter an issuer or an account name.";
            }
            else if (!Base32.TryDecode(SecretInput.Text, out byte[] secret))
            {
                error = "The secret key is not valid. It consists of the letters A to Z and the digits 2 to 7.";
            }
            else if (type == OtpType.Totp
                && (!int.TryParse(PeriodInput.Text, NumberStyles.None, CultureInfo.InvariantCulture, out period)
                    || period < 1
                    || period > OtpAccount.MaxPeriod))
            {
                error = $"The period must be between 1 and {OtpAccount.MaxPeriod} seconds.";
            }
            else if (type == OtpType.Hotp && !long.TryParse(CounterInput.Text, NumberStyles.None, CultureInfo.InvariantCulture, out counter))
            {
                error = "The counter must be a number.";
            }
            else
            {
                account = new OtpAccount(
                    issuer,
                    name,
                    secret,
                    type,
                    (OtpAlgorithm)AlgorithmInput.SelectedIndex,
                    DigitsInput.SelectedIndex + OtpAccount.MinDigits,
                    period,
                    counter);
            }

            return account != null;
        }
    }
}
