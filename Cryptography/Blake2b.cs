using System;

namespace Authenticator.Cryptography
{
    /// <summary>
    /// Unkeyed BLAKE2b (RFC 7693) with a variable digest length. Used by <see cref="Argon2id"/>.
    /// </summary>
    internal sealed class Blake2b
    {
        internal const int MaxHashSize = 64;

        private const int BlockSize = 128;
        private const int RoundCount = 12;

        private static readonly ulong[] s_initializationVector =
        {
            0x6A09E667F3BCC908UL, 0xBB67AE8584CAA73BUL, 0x3C6EF372FE94F82BUL, 0xA54FF53A5F1D36F1UL,
            0x510E527FADE682D1UL, 0x9B05688C2B3E6C1FUL, 0x1F83D9ABFB41BD6BUL, 0x5BE0CD19137E2179UL
        };

        // Rounds 10 and 11 reuse the message schedule of rounds 0 and 1.
        private static readonly byte[] s_sigma =
        {
            0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
            14, 10, 4, 8, 9, 15, 13, 6, 1, 12, 0, 2, 11, 7, 5, 3,
            11, 8, 12, 0, 5, 2, 15, 13, 10, 14, 3, 6, 7, 1, 9, 4,
            7, 9, 3, 1, 13, 12, 11, 14, 2, 6, 5, 10, 4, 0, 15, 8,
            9, 0, 5, 7, 2, 4, 10, 15, 14, 1, 11, 12, 6, 8, 3, 13,
            2, 12, 6, 10, 0, 11, 8, 3, 4, 13, 7, 5, 15, 14, 1, 9,
            12, 5, 1, 15, 14, 13, 4, 10, 0, 7, 6, 3, 9, 2, 8, 11,
            13, 11, 7, 14, 12, 1, 3, 9, 5, 0, 15, 4, 8, 6, 2, 10,
            6, 15, 14, 9, 11, 3, 0, 8, 12, 2, 13, 7, 1, 4, 10, 5,
            10, 2, 8, 4, 7, 6, 1, 5, 15, 11, 9, 14, 3, 12, 13, 0,
            0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
            14, 10, 4, 8, 9, 15, 13, 6, 1, 12, 0, 2, 11, 7, 5, 3
        };

        private readonly ulong[] _state = new ulong[8];
        private readonly ulong[] _work = new ulong[16];
        private readonly ulong[] _message = new ulong[16];
        private readonly byte[] _buffer = new byte[BlockSize];
        private readonly int _hashSize;
        private ulong _byteCount;
        private int _bufferLength;

        public Blake2b(int hashSize)
        {
            _hashSize = hashSize;
            Array.Copy(s_initializationVector, _state, _state.Length);
            _state[0] ^= 0x01010000UL ^ (uint)hashSize;
        }

        public void Append(byte[] data)
        {
            int offset = 0;

            while (offset < data.Length)
            {
                // The last block is compressed with the final flag, so a full buffer is only flushed once more data arrives.
                if (_bufferLength == BlockSize)
                {
                    _byteCount += BlockSize;
                    Compress(isFinal: false);
                    _bufferLength = 0;
                }

                int count = Math.Min(BlockSize - _bufferLength, data.Length - offset);
                Buffer.BlockCopy(data, offset, _buffer, _bufferLength, count);
                _bufferLength += count;
                offset += count;
            }
        }

        public void AppendInt32(int value)
        {
            Append(new[] { (byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24) });
        }

        /// <summary>
        /// Writes the digest and erases the internal state. The instance cannot be used afterwards.
        /// </summary>
        public void Finish(byte[] destination, int offset)
        {
            _byteCount += (uint)_bufferLength;
            Array.Clear(_buffer, _bufferLength, BlockSize - _bufferLength);
            Compress(isFinal: true);

            for (int i = 0; i < _hashSize; i++)
            {
                destination[offset + i] = (byte)(_state[i >> 3] >> (8 * (i & 7)));
            }

            Array.Clear(_state, 0, _state.Length);
            Array.Clear(_work, 0, _work.Length);
            Array.Clear(_message, 0, _message.Length);
            Array.Clear(_buffer, 0, _buffer.Length);
        }

        /// <summary>
        /// The variable-length hash function H' from RFC 9106, section 3.3.
        /// </summary>
        public static void HashVariable(byte[] source, byte[] destination)
        {
            Blake2b hash = new Blake2b(Math.Min(destination.Length, MaxHashSize));
            hash.AppendInt32(destination.Length);
            hash.Append(source);

            if (destination.Length <= MaxHashSize)
            {
                hash.Finish(destination, 0);
                return;
            }

            const int HalfHashSize = MaxHashSize / 2;
            byte[] digest = new byte[MaxHashSize];
            hash.Finish(digest, 0);
            Buffer.BlockCopy(digest, 0, destination, 0, HalfHashSize);
            int offset = HalfHashSize;

            while (destination.Length - offset > MaxHashSize)
            {
                hash = new Blake2b(MaxHashSize);
                hash.Append(digest);
                hash.Finish(digest, 0);
                Buffer.BlockCopy(digest, 0, destination, offset, HalfHashSize);
                offset += HalfHashSize;
            }

            hash = new Blake2b(destination.Length - offset);
            hash.Append(digest);
            hash.Finish(destination, offset);
            Array.Clear(digest, 0, digest.Length);
        }

        private void Compress(bool isFinal)
        {
            ulong[] v = _work;
            ulong[] m = _message;

            // All platforms supported by the .NET Framework are little-endian.
            Buffer.BlockCopy(_buffer, 0, m, 0, BlockSize);
            Array.Copy(_state, 0, v, 0, 8);
            Array.Copy(s_initializationVector, 0, v, 8, 8);
            v[12] ^= _byteCount;

            if (isFinal)
            {
                v[14] = ~v[14];
            }

            for (int round = 0; round < RoundCount; round++)
            {
                int s = round * 16;
                Mix(v, 0, 4, 8, 12, m[s_sigma[s]], m[s_sigma[s + 1]]);
                Mix(v, 1, 5, 9, 13, m[s_sigma[s + 2]], m[s_sigma[s + 3]]);
                Mix(v, 2, 6, 10, 14, m[s_sigma[s + 4]], m[s_sigma[s + 5]]);
                Mix(v, 3, 7, 11, 15, m[s_sigma[s + 6]], m[s_sigma[s + 7]]);
                Mix(v, 0, 5, 10, 15, m[s_sigma[s + 8]], m[s_sigma[s + 9]]);
                Mix(v, 1, 6, 11, 12, m[s_sigma[s + 10]], m[s_sigma[s + 11]]);
                Mix(v, 2, 7, 8, 13, m[s_sigma[s + 12]], m[s_sigma[s + 13]]);
                Mix(v, 3, 4, 9, 14, m[s_sigma[s + 14]], m[s_sigma[s + 15]]);
            }

            for (int i = 0; i < 8; i++)
            {
                _state[i] ^= v[i] ^ v[i + 8];
            }
        }

        private static void Mix(ulong[] v, int a, int b, int c, int d, ulong x, ulong y)
        {
            v[a] += v[b] + x;
            v[d] = RotateRight(v[d] ^ v[a], 32);
            v[c] += v[d];
            v[b] = RotateRight(v[b] ^ v[c], 24);
            v[a] += v[b] + y;
            v[d] = RotateRight(v[d] ^ v[a], 16);
            v[c] += v[d];
            v[b] = RotateRight(v[b] ^ v[c], 63);
        }

        private static ulong RotateRight(ulong value, int count) => (value >> count) | (value << (64 - count));
    }
}
