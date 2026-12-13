using System;
using Authenticator.Helpers;
using Authenticator.Otp;

namespace Authenticator.Views
{
    /// <summary>
    /// An account as it is displayed in the list, including its current code.
    /// </summary>
    internal sealed class AccountItem : ObservableObject
    {
        private const int ExpiringSeconds = 5;
        private const string HiddenCode = "••• •••";

        private long _timeStep = -1;
        private string _code;
        private string _displayCode = HiddenCode;
        private int _secondsRemaining;
        private double _remainingFraction;
        private bool _isExpiring;

        public AccountItem(OtpAccount account)
        {
            Account = account;
        }

        public OtpAccount Account { get; private set; }

        public string Title => Account.Title;

        public string Subtitle => Account.Issuer.Length > 0 ? Account.Name : string.Empty;

        public string Initial => Title.Length > 0 ? char.ConvertFromUtf32(char.ConvertToUtf32(Title, 0)).ToUpperInvariant() : "?";

        /// <summary>
        /// Gets the text that identifies the account in messages.
        /// </summary>
        public string FullName => Subtitle.Length > 0 ? $"{Title} ({Subtitle})" : Title;

        public bool IsTimeBased => Account.Type == OtpType.Totp;

        /// <summary>
        /// Gets the code without spaces, or <see langword="null"/> if a counter-based code has not been requested yet.
        /// </summary>
        public string Code => _code;

        public string DisplayCode
        {
            get => _displayCode;
            private set => SetProperty(ref _displayCode, value);
        }

        public int SecondsRemaining
        {
            get => _secondsRemaining;
            private set => SetProperty(ref _secondsRemaining, value);
        }

        public double RemainingFraction
        {
            get => _remainingFraction;
            private set => SetProperty(ref _remainingFraction, value);
        }

        public bool IsExpiring
        {
            get => _isExpiring;
            private set => SetProperty(ref _isExpiring, value);
        }

        /// <summary>
        /// Updates the countdown of a time-based account. A new code is only computed when the previous one has expired.
        /// </summary>
        public void Refresh(long unixSeconds)
        {
            if (!IsTimeBased)
            {
                return;
            }

            long timeStep = OtpGenerator.GetTimeStep(Account, unixSeconds);

            if (timeStep != _timeStep)
            {
                _timeStep = timeStep;
                SetCode(OtpGenerator.Generate(Account, timeStep));
            }

            SecondsRemaining = Account.Period - (int)(unixSeconds % Account.Period);
            RemainingFraction = SecondsRemaining / (double)Account.Period;
            IsExpiring = SecondsRemaining <= ExpiringSeconds;
        }

        /// <summary>
        /// Shows the code of a counter-based account whose counter has been advanced.
        /// </summary>
        public void Advance(OtpAccount updatedAccount)
        {
            string code = OtpGenerator.Generate(Account, Account.Counter);
            Account = updatedAccount;
            SetCode(code);
        }

        public bool Matches(string filter)
        {
            return Account.Issuer.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                || Account.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void SetCode(string code)
        {
            _code = code;
            DisplayCode = code.Insert(code.Length / 2, " ");
        }
    }
}
