using System;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Authenticator.Helpers;

namespace Authenticator
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        private SingleInstance _instance;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            DispatcherUnhandledException += App_DispatcherUnhandledException;

            // Texts that come from WPF itself, such as the menu of text boxes, are English as well.
            CultureInfo english = CultureInfo.GetCultureInfo("en-US");
            CultureInfo.DefaultThreadCurrentUICulture = english;
            Thread.CurrentThread.CurrentUICulture = english;

            _instance = new SingleInstance();

            if (!_instance.IsFirst)
            {
                _instance.ActivateFirst();
                Shutdown();
                return;
            }

            MainWindow window = new MainWindow();
            MainWindow = window;
            _instance.ListenForActivation(() => Dispatcher.BeginInvoke(new Action(() => ActivateWindow(window))));
            window.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _instance?.Dispose();
            base.OnExit(e);
        }

        private static void ActivateWindow(Window window)
        {
            if (window.WindowState == WindowState.Minimized)
            {
                window.WindowState = WindowState.Normal;
            }

            window.Activate();
        }

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;

            // The window is always on top and would otherwise cover the message.
            if (MainWindow != null)
            {
                MainWindow.Topmost = false;
            }

            MessageBox.Show(
                "An unexpected error occurred and Authenticator has to close. Your saved accounts are not affected.\r\n\r\n" + e.Exception.GetType().Name,
                "Authenticator",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown(1);
        }
    }
}
