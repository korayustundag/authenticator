using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Authenticator.Helpers
{
    /// <summary>
    /// Makes sure that only one instance per Windows session works with the vault. Further instances activate the first one.
    /// </summary>
    internal sealed class SingleInstance : IDisposable
    {
        private const string Name = @"Local\Authenticator-11db98bf-e95d-4e58-b89e-03ce95d3d1a8";
        private const int ASFW_ANY = -1;

        private readonly EventWaitHandle _activationEvent;
        private RegisteredWaitHandle _registration;

        public SingleInstance()
        {
            _activationEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Name, out bool isFirst);
            IsFirst = isFirst;
        }

        public bool IsFirst { get; }

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int dwProcessId);

        /// <summary>
        /// Calls the action on a thread pool thread whenever another instance is started.
        /// </summary>
        public void ListenForActivation(Action activate)
        {
            _registration = ThreadPool.RegisterWaitForSingleObject(
                _activationEvent, (state, timedOut) => activate(), null, Timeout.Infinite, executeOnlyOnce: false);
        }

        public void ActivateFirst()
        {
            AllowSetForegroundWindow(ASFW_ANY);
            _activationEvent.Set();
        }

        public void Dispose()
        {
            _registration?.Unregister(null);
            _activationEvent.Dispose();
        }
    }
}
