using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Authenticator.Helpers;
using Authenticator.Otp;
using Authenticator.Qr;
using Authenticator.Storage;
using Authenticator.Views;
using Microsoft.Win32;

namespace Authenticator
{
    /// <summary>
    /// Hosts the views, owns the unlocked vault and decides when it is locked.
    /// </summary>
    internal partial class MainWindow : Window, IShell
    {
        private const int MillisecondsPerSecond = 1000;
        private const int MillisecondsPerMinute = 60 * MillisecondsPerSecond;
        private const int HideDelayMilliseconds = 250;
        private const int ToastSeconds = 2;

        private readonly DispatcherTimer _clockTimer = new DispatcherTimer();
        private readonly DispatcherTimer _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(ToastSeconds) };

        private AccountsView _accountsView;
        private RegionSelector _regionSelector;
        private Point _lastMousePosition;
        private int _lastActivity;
        private bool _isBusy;
        private bool _isLockRequested;

        public MainWindow()
        {
            InitializeComponent();
            Topmost = WindowPreferences.GetAlwaysOnTop();
#if !DEBUG
            if (WineDetector.IsRunningOnWine())
            {
                MessageBoxResult result = MessageBox.Show("This application is designed for native Windows and is currently running under Wine.\r\n\r\nRunning in this environment may cause the following issues:\r\n• Screen capture protection does not work (your codes may be visible in screenshots or screen shares).\r\n• Encrypted data may become unreadable if your Wine prefix or configuration changes.\r\n• Window positioning and UI rendering may not display properly.\r\n\r\nDo you accept these risks and wish to continue?", "Unsupported Environment", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                if (result != MessageBoxResult.Yes)
                {
                    Environment.Exit(0);
                }
            }
#endif
            _clockTimer.Tick += ClockTimer_Tick;
            _toastTimer.Tick += ToastTimer_Tick;
            SystemEvents.SessionSwitch += SystemEvents_SessionSwitch;
            SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;

            ShowStart();
        }

        public VaultSession Session { get; private set; }

        public ClipboardService ClipboardService { get; } = new ClipboardService();

        public bool IsAlwaysOnTop => Topmost;

        public void OpenSession(VaultSession session)
        {
            // Windows was locked while the vault was being opened.
            if (_isLockRequested)
            {
                session.Dispose();
                ShowStart();
                return;
            }

            Session = session;
            _lastActivity = Environment.TickCount;
            ShowAccounts();
            ScheduleClock();
        }

        public void Lock()
        {
            if (_isBusy)
            {
                // The running operation needs the vault. RunBusyAsync locks it afterwards.
                _isLockRequested = true;
                return;
            }

            if (Session == null)
            {
                return;
            }

            _clockTimer.Stop();
            Session.Dispose();
            Session = null;
            _accountsView = null;
            _regionSelector?.Cancel();
            Dialog.Dismiss();
            UpdateViewHost(isDialogOpen: false);
            ShowStart();
        }

        public void ShowSetup() => Navigate(new SetupView(this));

        public void ShowUnlock(string message) => Navigate(new UnlockView(this, message));

        public void ShowAccounts()
        {
            if (_accountsView == null)
            {
                _accountsView = new AccountsView(this);
            }

            _accountsView.Reload();
            Navigate(_accountsView);
        }

        public void ShowAddAccount() => Navigate(new AddAccountView(this));

        public void ShowEditAccount(OtpAccount account) => Navigate(new EditAccountView(this, account));

        public void ShowSettings() => Navigate(new SettingsView(this));

        public void ShowChangePassword() => Navigate(new ChangePasswordView(this));

        public void ShowPinSettings() => Navigate(new PinSettingsView(this));

        public void ShowExport() => Navigate(new ExportView(this));

        public void SetAlwaysOnTop(bool isEnabled)
        {
            WindowPreferences.SetAlwaysOnTop(isEnabled);
            Topmost = isEnabled;
        }

        public void ShowToast(string message)
        {
            ToastText.Text = message;
            Toast.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        public async Task ShowMessageAsync(string title, string message)
        {
            UpdateViewHost(isDialogOpen: true);

            try
            {
                await Dialog.ShowMessageAsync(title, message);
            }
            finally
            {
                UpdateViewHost(Dialog.IsOpen);
            }
        }

        public async Task<bool> ConfirmAsync(string title, string message, string confirmText, bool isDestructive)
        {
            UpdateViewHost(isDialogOpen: true);

            try
            {
                return await Dialog.ConfirmAsync(title, message, confirmText, isDestructive);
            }
            finally
            {
                UpdateViewHost(Dialog.IsOpen);
            }
        }

        public async Task<SecureString> PromptPasswordAsync(string title, string message, string error)
        {
            UpdateViewHost(isDialogOpen: true);

            try
            {
                return await Dialog.PromptPasswordAsync(title, message, error);
            }
            finally
            {
                UpdateViewHost(Dialog.IsOpen);
            }
        }

        public async Task<T> RunBusyAsync<T>(Func<T> work)
        {
            SetBusy(true);
            _isLockRequested = false;

            try
            {
                return await Task.Run(work);
            }
            finally
            {
                SetBusy(false);

                if (_isLockRequested)
                {
                    Lock();
                }
            }
        }

        public async Task<bool> TryChangeAsync(Action change)
        {
            try
            {
                change();
                return true;
            }
            catch (Exception exception) when (ErrorHelper.IsExpected(exception))
            {
                await ShowMessageAsync("Changes not saved", ErrorHelper.GetMessage(exception));
                return false;
            }
        }

        public async Task<IReadOnlyList<string>> ScanScreenAsync()
        {
            IReadOnlyList<BitmapSource> images = null;
            Hide();

            try
            {
                // Windows needs a moment to redraw what was behind the window.
                await Task.Delay(HideDelayMilliseconds);
                IReadOnlyList<MonitorImage> monitors = await Task.Run(() => ScreenCapture.Capture());

                // The vault can be locked in the meantime.
                if (Session != null)
                {
                    _regionSelector = new RegionSelector(monitors);
                    images = await _regionSelector.SelectAsync();
                }
            }
            finally
            {
                _regionSelector = null;
                Show();
                Activate();
            }

            if (images == null)
            {
                return null;
            }

            return await RunBusyAsync(() => images.SelectMany(image => QrCodeReader.Read(ImageLoader.FromBitmap(image))).Distinct().ToArray());
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            _lastActivity = Environment.TickCount;

            if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control && Session != null)
            {
                Lock();
                e.Handled = true;
            }

            base.OnPreviewKeyDown(e);
        }

        protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
        {
            _lastActivity = Environment.TickCount;
            base.OnPreviewMouseDown(e);
        }

        protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
        {
            _lastActivity = Environment.TickCount;
            base.OnPreviewMouseWheel(e);
        }

        protected override void OnPreviewMouseMove(MouseEventArgs e)
        {
            // WPF also raises this event when the content below a resting mouse pointer changes, which happens every second.
            Point position = e.GetPosition(this);

            if (position != _lastMousePosition)
            {
                _lastMousePosition = position;
                _lastActivity = Environment.TickCount;
            }

            base.OnPreviewMouseMove(e);
        }

        protected override void OnStateChanged(EventArgs e)
        {
            base.OnStateChanged(e);
            RefreshCodes();
        }

        protected override void OnClosed(EventArgs e)
        {
            // These are static events, which would keep the window alive.
            SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;
            SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
            _clockTimer.Stop();
            ClipboardService.Clear();

            // A running operation could otherwise save the vault after its accounts have been erased.
            if (!_isBusy)
            {
                Session?.Dispose();
            }

            base.OnClosed(e);
        }

        private void Navigate(UserControl view)
        {
            HideToast();
            ViewHost.Content = view;
        }

        private void ShowStart()
        {
            if (!File.Exists(VaultSession.DefaultPath))
            {
                ShowSetup();
            }
            else if (PinStore.GetRemainingAttempts(VaultSession.DefaultPath) > 0)
            {
                Navigate(new PinUnlockView(this));
            }
            else
            {
                ShowUnlock(string.Empty);
            }
        }

        private void SetBusy(bool isBusy)
        {
            _isBusy = isBusy;
            BusyIndicator.IsIndeterminate = isBusy;
            BusyIndicator.Visibility = isBusy ? Visibility.Visible : Visibility.Collapsed;
            UpdateViewHost(Dialog.IsOpen);
        }

        private void UpdateViewHost(bool isDialogOpen) => ViewHost.IsEnabled = !_isBusy && !isDialogOpen;

        private void RefreshCodes()
        {
            if (_accountsView != null && ViewHost.Content == _accountsView && WindowState != WindowState.Minimized)
            {
                _accountsView.RefreshCodes();
            }
        }

        // Ticks right after the start of every second, so the countdown of all accounts is exact with a single timer.
        private void ScheduleClock()
        {
            _clockTimer.Interval = TimeSpan.FromMilliseconds(MillisecondsPerSecond - DateTime.UtcNow.Millisecond + 5);
            _clockTimer.Start();
        }

        private void ClockTimer_Tick(object sender, EventArgs e)
        {
            int autoLockMinutes = Session.Settings.AutoLockMinutes;

            // The subtraction stays correct when the tick count overflows.
            if (autoLockMinutes > 0 && unchecked(Environment.TickCount - _lastActivity) >= autoLockMinutes * MillisecondsPerMinute)
            {
                Lock();

                if (Session == null)
                {
                    return;
                }
            }

            RefreshCodes();
            ScheduleClock();
        }

        private void ToastTimer_Tick(object sender, EventArgs e) => HideToast();

        private void HideToast()
        {
            _toastTimer.Stop();
            Toast.Visibility = Visibility.Collapsed;
        }

        private void SystemEvents_SessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock)
            {
                Dispatcher.BeginInvoke(new Action(LockWithWindows));
            }
        }

        private void SystemEvents_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend)
            {
                Dispatcher.BeginInvoke(new Action(LockWithWindows));
            }
        }

        private void LockWithWindows()
        {
            // The settings are unknown while the vault is still being opened.
            if (Session == null || Session.Settings.LockWithWindows)
            {
                Lock();
            }
        }

        private void Window_SourceInitialized(object sender, EventArgs e)
        {
            Rect workArea = SystemParameters.WorkArea;
            double margin = 12;
            Left = workArea.Right - Width - margin;
            Top = workArea.Bottom - Height - margin;
#if !DEBUG
            ScreenCaptureProtection.Apply(this);
#endif
        }
    }
}
