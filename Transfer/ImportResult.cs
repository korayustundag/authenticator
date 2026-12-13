using System.Collections.Generic;
using Authenticator.Otp;

namespace Authenticator.Transfer
{
    /// <summary>
    /// The accounts found in an imported file, link or QR code.
    /// </summary>
    internal sealed class ImportResult
    {
        public List<OtpAccount> Accounts { get; } = new List<OtpAccount>();

        /// <summary>
        /// Gets or sets the number of entries that could not be read.
        /// </summary>
        public int UnsupportedCount { get; set; }

        /// <summary>
        /// Gets or sets the number of QR codes the export was split into by Google Authenticator.
        /// </summary>
        public int BatchSize { get; set; }

        /// <summary>
        /// Gets or sets the number of QR codes of that export that were read.
        /// </summary>
        public int BatchesRead { get; set; }

        public bool IsEmpty => Accounts.Count == 0 && UnsupportedCount == 0;
    }
}
