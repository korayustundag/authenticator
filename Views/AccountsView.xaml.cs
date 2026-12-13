using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Authenticator.Helpers;
using Authenticator.Otp;

namespace Authenticator.Views
{
    /// <summary>
    /// Lists the accounts with their current codes.
    /// </summary>
    public partial class AccountsView : UserControl
    {
        private readonly IShell _shell;
        private List<AccountItem> _items = new List<AccountItem>();

        internal AccountsView(IShell shell)
        {
            _shell = shell;
            InitializeComponent();
        }

        /// <summary>
        /// Updates the list after the vault has changed.
        /// </summary>
        internal void Reload()
        {
            _items = _shell.Session.Accounts.Select(account => new AccountItem(account)).ToList();
            RefreshCodes();
            ApplyFilter();
        }

        internal void RefreshCodes()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            foreach (AccountItem item in _items)
            {
                item.Refresh(now);
            }
        }

        private static bool IsInsideItem(DependencyObject element)
        {
            while (element != null && !(element is ListBoxItem))
            {
                element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
            }

            return element != null;
        }

        private void ApplyFilter()
        {
            string filter = SearchInput.Text.Trim();
            List<AccountItem> visibleItems = filter.Length == 0 ? _items : _items.FindAll(item => item.Matches(filter));

            AccountList.ItemsSource = visibleItems;
            SearchPanel.Visibility = _items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            EmptyPanel.Visibility = _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            NoMatchText.Visibility = _items.Count > 0 && visibleItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private async Task CopyCodeAsync(AccountItem item)
        {
            if (item.Code == null && !await AdvanceCounterAsync(item))
            {
                return;
            }

            if (_shell.ClipboardService.TryCopy(item.Code, _shell.Session.Settings.ClearClipboard))
            {
                _shell.ShowToast("Code copied");
            }
            else
            {
                await _shell.ShowMessageAsync("Code not copied", "Another application is using the clipboard. Try again.");
            }
        }

        // The new counter is saved before the code is shown, so a code is never offered twice.
        private async Task<bool> AdvanceCounterAsync(AccountItem item)
        {
            OtpAccount updatedAccount = item.Account.WithCounter(item.Account.Counter + 1);

            if (!await _shell.TryChangeAsync(() => _shell.Session.Replace(item.Account, updatedAccount)))
            {
                return false;
            }

            item.Advance(updatedAccount);
            return true;
        }

        private async Task DeleteAsync(AccountItem item)
        {
            bool isConfirmed = await _shell.ConfirmAsync(
                "Delete account?",
                $"You will no longer be able to generate codes for {item.FullName}. Turn off two-factor authentication on the website first, otherwise you could lose access.",
                "Delete",
                isDestructive: true);

            if (isConfirmed
                && _shell.Session != null
                && await _shell.TryChangeAsync(() => _shell.Session.Remove(item.Account)))
            {
                Reload();
                _shell.ShowToast("Account deleted");
            }
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e) => SearchInput.Focus();

        private void UserControl_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.Control)
            {
                return;
            }

            if (e.Key == Key.F)
            {
                SearchInput.Focus();
                SearchInput.SelectAll();
                e.Handled = true;
            }
            else if (e.Key == Key.N)
            {
                e.Handled = true;
                _shell.ShowAddAccount();
            }
        }

        private void SearchInput_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

        private void AddButton_Click(object sender, RoutedEventArgs e) => _shell.ShowAddAccount();

        private void SettingsButton_Click(object sender, RoutedEventArgs e) => _shell.ShowSettings();

        private void LockButton_Click(object sender, RoutedEventArgs e) => _shell.Lock();

        private async void ImportButton_Click(object sender, RoutedEventArgs e) => await new ImportWorkflow(_shell).ImportFileAsync();

        private async void Account_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            await CopyCodeAsync((AccountItem)((ListBoxItem)sender).DataContext);
        }

        private async void NextButton_Click(object sender, RoutedEventArgs e)
        {
            await AdvanceCounterAsync((AccountItem)((Button)sender).DataContext);
        }

        private void MoreButton_Click(object sender, RoutedEventArgs e)
        {
            Button button = (Button)sender;
            AccountList.SelectedItem = button.DataContext;
            AccountMenu.PlacementTarget = button;
            AccountMenu.Placement = PlacementMode.Bottom;
            AccountMenu.IsOpen = true;
        }

        private void AccountList_ContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            // The right mouse button also selects the item below the pointer.
            e.Handled = AccountList.SelectedItem == null || !IsInsideItem(e.OriginalSource as DependencyObject);
            AccountMenu.Placement = PlacementMode.MousePoint;
        }

        private async void AccountList_KeyDown(object sender, KeyEventArgs e)
        {
            if (!(AccountList.SelectedItem is AccountItem item))
            {
                return;
            }

            bool isCopy = (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control)
                || (e.Key == Key.Enter && e.OriginalSource is ListBoxItem);

            if (isCopy)
            {
                e.Handled = true;
                await CopyCodeAsync(item);
            }
            else if (e.Key == Key.Delete)
            {
                e.Handled = true;
                await DeleteAsync(item);
            }
        }

        private async void CopyMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (AccountList.SelectedItem is AccountItem item)
            {
                await CopyCodeAsync(item);
            }
        }

        private void EditMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (AccountList.SelectedItem is AccountItem item)
            {
                _shell.ShowEditAccount(item.Account);
            }
        }

        private async void DeleteMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (AccountList.SelectedItem is AccountItem item)
            {
                await DeleteAsync(item);
            }
        }
    }
}
