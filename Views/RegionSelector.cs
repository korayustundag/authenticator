using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Authenticator.Qr;

namespace Authenticator.Views
{
    /// <summary>
    /// Lets the user select a part of the screen. Every monitor has its own window, so monitors with different DPI settings work.
    /// </summary>
    internal sealed class RegionSelector
    {
        private readonly TaskCompletionSource<IReadOnlyList<BitmapSource>> _completion =
            new TaskCompletionSource<IReadOnlyList<BitmapSource>>(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly RegionWindow[] _windows;

        public RegionSelector(IReadOnlyList<MonitorImage> monitors)
        {
            _windows = monitors.Select(monitor => new RegionWindow(monitor)).ToArray();

            foreach (RegionWindow window in _windows)
            {
                window.RegionSelected += region => Complete(new[] { region });
                window.WholeScreenRequested += () => Complete(monitors.Select(monitor => monitor.Image).ToArray());
                window.Canceled += Cancel;
                window.Closed += (sender, e) => Cancel();
            }
        }

        /// <summary>
        /// Returns the selected part of the screen, the pictures of all monitors, or <see langword="null"/> if the user cancels.
        /// </summary>
        public Task<IReadOnlyList<BitmapSource>> SelectAsync()
        {
            foreach (RegionWindow window in _windows)
            {
                window.Show();
            }

            _windows[0].Activate();
            return _completion.Task;
        }

        public void Cancel() => Complete(null);

        private void Complete(IReadOnlyList<BitmapSource> images)
        {
            if (!_completion.TrySetResult(images))
            {
                return;
            }

            foreach (RegionWindow window in _windows)
            {
                window.Close();
            }
        }
    }
}
