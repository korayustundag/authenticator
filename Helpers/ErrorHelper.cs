using System;
using System.ComponentModel;
using System.IO;
using System.Security.Cryptography;
using Authenticator.Storage;

namespace Authenticator.Helpers
{
    /// <summary>
    /// Turns exceptions into messages. The messages of the framework are not used because Windows may localize them.
    /// </summary>
    internal static class ErrorHelper
    {
        /// <summary>
        /// Determines whether the exception is caused by the environment or the user rather than by a bug.
        /// </summary>
        public static bool IsExpected(Exception exception)
        {
            return exception is VaultException
                || exception is IOException
                || exception is UnauthorizedAccessException
                || exception is CryptographicException
                || exception is OutOfMemoryException
                || exception is Win32Exception;
        }

        public static string GetMessage(Exception exception)
        {
            if (exception is VaultException)
            {
                return exception.Message;
            }

            if (exception is IOException || exception is UnauthorizedAccessException)
            {
                return "The file could not be read or written. Make sure that you have access to the folder and that the disk is not full.";
            }

            if (exception is OutOfMemoryException)
            {
                return "There is not enough free memory. Close other applications and try again.";
            }

            return "Windows could not complete the operation. Try again.";
        }
    }
}
