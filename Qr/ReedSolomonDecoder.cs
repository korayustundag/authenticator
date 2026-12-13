using System;

namespace Authenticator.Qr
{
    /// <summary>
    /// Corrects damaged codewords with the Reed-Solomon code used by QR codes, over GF(256) with the polynomial 0x11D.
    /// </summary>
    internal static class ReedSolomonDecoder
    {
        private const int Polynomial = 0x11D;
        private const int Order = 255;

        private static readonly byte[] s_exponents = new byte[2 * Order];
        private static readonly byte[] s_logarithms = new byte[Order + 1];

        static ReedSolomonDecoder()
        {
            int value = 1;

            for (int i = 0; i < Order; i++)
            {
                s_exponents[i] = (byte)value;
                s_exponents[i + Order] = (byte)value;
                s_logarithms[value] = (byte)i;
                value <<= 1;

                if (value > Order)
                {
                    value ^= Polynomial;
                }
            }
        }

        /// <summary>
        /// Corrects a block in place.
        /// </summary>
        /// <param name="block">The data codewords followed by the error correction codewords.</param>
        /// <param name="errorCodewordCount">The number of error correction codewords.</param>
        /// <returns><see langword="false"/> if there are too many errors.</returns>
        public static bool TryCorrect(byte[] block, int errorCodewordCount)
        {
            byte[] syndromes = new byte[errorCodewordCount];

            if (ComputeSyndromes(block, syndromes))
            {
                return true;
            }

            byte[] locator = FindErrorLocator(syndromes, out int errorCount);

            if (errorCount > errorCodewordCount / 2)
            {
                return false;
            }

            byte[] evaluator = MultiplyTruncated(syndromes, locator);
            int foundCount = 0;

            for (int i = 0; i < block.Length; i++)
            {
                // The locator is zero at the inverse of X = a^power for every error position.
                int power = block.Length - 1 - i;
                int inverse = (Order - power) % Order;

                if (Evaluate(locator, inverse) != 0)
                {
                    continue;
                }

                int derivative = EvaluateDerivative(locator, inverse);

                if (derivative == 0)
                {
                    return false;
                }

                int magnitude = Divide(Evaluate(evaluator, inverse), derivative);
                block[i] ^= Multiply(magnitude, s_exponents[power]);
                foundCount++;
            }

            return foundCount == errorCount && ComputeSyndromes(block, syndromes);
        }

        private static byte Multiply(int left, int right)
        {
            return left == 0 || right == 0 ? (byte)0 : s_exponents[s_logarithms[left] + s_logarithms[right]];
        }

        private static byte Divide(int left, int right)
        {
            return left == 0 ? (byte)0 : s_exponents[s_logarithms[left] + Order - s_logarithms[right]];
        }

        // Returns true if all syndromes are zero, which means that the block has no errors.
        private static bool ComputeSyndromes(byte[] block, byte[] syndromes)
        {
            bool areZero = true;

            for (int i = 0; i < syndromes.Length; i++)
            {
                byte value = 0;
                byte root = s_exponents[i];

                foreach (byte codeword in block)
                {
                    value = (byte)(Multiply(value, root) ^ codeword);
                }

                syndromes[i] = value;
                areZero &= value == 0;
            }

            return areZero;
        }

        // The Berlekamp-Massey algorithm. Polynomials are stored with the constant term first.
        private static byte[] FindErrorLocator(byte[] syndromes, out int errorCount)
        {
            byte[] locator = new byte[syndromes.Length + 1];
            byte[] previous = new byte[syndromes.Length + 1];
            locator[0] = 1;
            previous[0] = 1;
            errorCount = 0;
            int shift = 1;
            byte previousDiscrepancy = 1;

            for (int n = 0; n < syndromes.Length; n++)
            {
                byte discrepancy = syndromes[n];

                for (int i = 1; i <= errorCount; i++)
                {
                    discrepancy ^= Multiply(locator[i], syndromes[n - i]);
                }

                if (discrepancy == 0)
                {
                    shift++;
                    continue;
                }

                byte[] old = (byte[])locator.Clone();
                byte factor = Divide(discrepancy, previousDiscrepancy);

                for (int i = 0; i + shift < locator.Length; i++)
                {
                    locator[i + shift] ^= Multiply(factor, previous[i]);
                }

                if (2 * errorCount <= n)
                {
                    errorCount = n + 1 - errorCount;
                    previous = old;
                    previousDiscrepancy = discrepancy;
                    shift = 1;
                }
                else
                {
                    shift++;
                }
            }

            return locator;
        }

        private static byte[] MultiplyTruncated(byte[] left, byte[] right)
        {
            byte[] result = new byte[left.Length];

            for (int i = 0; i < left.Length; i++)
            {
                for (int j = 0; i + j < result.Length; j++)
                {
                    result[i + j] ^= Multiply(left[i], right[j]);
                }
            }

            return result;
        }

        private static byte Evaluate(byte[] polynomial, int logarithm)
        {
            byte result = 0;

            for (int i = polynomial.Length - 1; i >= 0; i--)
            {
                result = (byte)(Multiply(result, s_exponents[logarithm]) ^ polynomial[i]);
            }

            return result;
        }

        // In a field of characteristic two only the odd terms contribute to the derivative.
        private static byte EvaluateDerivative(byte[] polynomial, int logarithm)
        {
            byte result = 0;

            for (int i = 1; i < polynomial.Length; i += 2)
            {
                result ^= Multiply(polynomial[i], s_exponents[logarithm * (i - 1) % Order]);
            }

            return result;
        }
    }
}
