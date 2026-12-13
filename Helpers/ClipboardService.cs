using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace Authenticator.Helpers
{
    /// <summary>
    /// Copies codes to the clipboard, keeps them out of the clipboard history and removes them after a while.
    /// </summary>
    internal sealed class ClipboardService
    {
        public const int ClearDelaySeconds = 30;

        private readonly DispatcherTimer _clearTimer;
        private string _copiedText;

        public ClipboardService()
        {
            _clearTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(ClearDelaySeconds) };
            _clearTimer.Tick += (sender, e) => Clear();
        }

        /// <summary>
        /// Copies the text. Returns <see langword="false"/> if another application is blocking the clipboard.
        /// </summary>
        public bool TryCopy(string text, bool clearLater)
        {
            DataObject data = new DataObject(DataFormats.UnicodeText, text);

            // These formats are documented by Windows. They keep the code out of the clipboard history and its cloud synchronization.
            data.SetData("ExcludeClipboardContentFromMonitorProcessing", CreateZero());
            data.SetData("CanIncludeInClipboardHistory", CreateZero());
            data.SetData("CanUploadToCloudClipboard", CreateZero());

            try
            {
                Clipboard.SetDataObject(data, copy: true);
            }
            catch (ExternalException)
            {
                return false;
            }

            _clearTimer.Stop();
            _copiedText = null;

            if (clearLater)
            {
                _copiedText = text;
                _clearTimer.Start();
            }

            return true;
        }

        /// <summary>
        /// Removes the last copied code unless something else has been copied since.
        /// </summary>
        public void Clear()
        {
            if (_copiedText == null)
            {
                return;
            }

            try
            {
                if (Clipboard.ContainsText() && Clipboard.GetText() == _copiedText)
                {
                    Clipboard.Clear();
                }

                _copiedText = null;
                _clearTimer.Stop();
            }
            catch (ExternalException)
            {
                // Another application is using the clipboard. The timer tries again.
            }
        }

        private static MemoryStream CreateZero() => new MemoryStream(new byte[sizeof(int)]);
    }
}
