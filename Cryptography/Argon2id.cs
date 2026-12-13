using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Authenticator.Cryptography
{
    /// <summary>
    /// Argon2id version 0x13 as specified in RFC 9106.
    /// </summary>
    internal static unsafe class Argon2id
    {
        private const int Version = 0x13;
        private const int TypeIdentifier = 2;
        private const int SyncPoints = 4;
        private const int BlockSize = 1024;
        private const int QwordsInBlock = BlockSize / sizeof(ulong);
        private const int BlockAlignment = 64;
        private const int InitialHashSize = Blake2b.MaxHashSize;

        /// <summary>
        /// Fills <paramref name="destination"/> with key material derived from the password.
        /// </summary>
        /// <param name="password">The password.</param>
        /// <param name="salt">The salt.</param>
        /// <param name="secret">An additional secret that is required to derive the same key, or an empty array.</param>
        /// <param name="associatedData">Additional data the key is bound to, or an empty array.</param>
        /// <param name="parameters">The cost parameters.</param>
        /// <param name="destination">The array that receives the key.</param>
        public static void DeriveKey(
            byte[] password,
            byte[] salt,
            byte[] secret,
            byte[] associatedData,
            Argon2Parameters parameters,
            byte[] destination)
        {
            int lanes = parameters.Parallelism;
            int segmentLength = parameters.MemoryKiB / (lanes * SyncPoints);
            int laneLength = segmentLength * SyncPoints;
            long blockCount = (long)laneLength * lanes;

            // H0 followed by LE32(column) || LE32(lane), the input of H' for the first two blocks of each lane.
            byte[] initialHash = new byte[InitialHashSize + (2 * sizeof(int))];
            byte[] blockBytes = new byte[BlockSize];
            IntPtr allocation = IntPtr.Zero;
            ulong* memory = null;

            try
            {
                Blake2b hash = new Blake2b(InitialHashSize);
                hash.AppendInt32(lanes);
                hash.AppendInt32(destination.Length);
                hash.AppendInt32(parameters.MemoryKiB);
                hash.AppendInt32(parameters.Iterations);
                hash.AppendInt32(Version);
                hash.AppendInt32(TypeIdentifier);
                AppendWithLength(hash, password);
                AppendWithLength(hash, salt);
                AppendWithLength(hash, secret);
                AppendWithLength(hash, associatedData);
                hash.Finish(initialHash, 0);

                allocation = Marshal.AllocHGlobal(new IntPtr((blockCount * BlockSize) + BlockAlignment));
                memory = (ulong*)((allocation.ToInt64() + BlockAlignment - 1) & ~(long)(BlockAlignment - 1));

                for (int lane = 0; lane < lanes; lane++)
                {
                    initialHash[InitialHashSize + sizeof(int)] = (byte)lane;

                    for (int column = 0; column < 2; column++)
                    {
                        initialHash[InitialHashSize] = (byte)column;
                        Blake2b.HashVariable(initialHash, blockBytes);
                        Marshal.Copy(blockBytes, 0, (IntPtr)(memory + ((((long)lane * laneLength) + column) * QwordsInBlock)), BlockSize);
                    }
                }

                MemoryFiller filler = new MemoryFiller(memory, parameters.Iterations, lanes, laneLength, segmentLength);
                filler.Fill();

                ulong* result = memory + (((long)laneLength - 1) * QwordsInBlock);

                for (int lane = 1; lane < lanes; lane++)
                {
                    XorBlock(result, result + ((long)lane * laneLength * QwordsInBlock));
                }

                Marshal.Copy((IntPtr)result, blockBytes, 0, BlockSize);
                Blake2b.HashVariable(blockBytes, destination);
            }
            finally
            {
                if (memory != null)
                {
                    ClearBlocks(memory, blockCount);
                }

                if (allocation != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(allocation);
                }

                Array.Clear(blockBytes, 0, blockBytes.Length);
                Array.Clear(initialHash, 0, initialHash.Length);
            }
        }

        private static void AppendWithLength(Blake2b hash, byte[] data)
        {
            hash.AppendInt32(data.Length);
            hash.Append(data);
        }

        private static void ClearBlocks(ulong* memory, long blockCount)
        {
            ulong* end = memory + (blockCount * QwordsInBlock);

            for (ulong* p = memory; p < end; p += 8)
            {
                p[0] = 0;
                p[1] = 0;
                p[2] = 0;
                p[3] = 0;
                p[4] = 0;
                p[5] = 0;
                p[6] = 0;
                p[7] = 0;
            }
        }

        // next = G(previous, reference), additionally XORed with the old content of next after the first pass.
        private static void FillBlock(ulong* previous, ulong* reference, ulong* next, ulong* scratch, bool withXor)
        {
            if (withXor)
            {
                for (int i = 0; i < QwordsInBlock; i += 4)
                {
                    ulong r0 = previous[i] ^ reference[i];
                    ulong r1 = previous[i + 1] ^ reference[i + 1];
                    ulong r2 = previous[i + 2] ^ reference[i + 2];
                    ulong r3 = previous[i + 3] ^ reference[i + 3];
                    scratch[i] = r0;
                    scratch[i + 1] = r1;
                    scratch[i + 2] = r2;
                    scratch[i + 3] = r3;
                    next[i] ^= r0;
                    next[i + 1] ^= r1;
                    next[i + 2] ^= r2;
                    next[i + 3] ^= r3;
                }
            }
            else
            {
                for (int i = 0; i < QwordsInBlock; i += 4)
                {
                    ulong r0 = previous[i] ^ reference[i];
                    ulong r1 = previous[i + 1] ^ reference[i + 1];
                    ulong r2 = previous[i + 2] ^ reference[i + 2];
                    ulong r3 = previous[i + 3] ^ reference[i + 3];
                    scratch[i] = r0;
                    scratch[i + 1] = r1;
                    scratch[i + 2] = r2;
                    scratch[i + 3] = r3;
                    next[i] = r0;
                    next[i + 1] = r1;
                    next[i + 2] = r2;
                    next[i + 3] = r3;
                }
            }

            Permute(scratch);
            XorBlock(next, scratch);
        }

        // address = G(0, G(0, ++input))
        private static void NextAddresses(ulong* address, ulong* input, ulong* scratch)
        {
            input[6]++;
            CopyBlock(scratch, input);
            Permute(scratch);

            for (int i = 0; i < QwordsInBlock; i++)
            {
                address[i] = scratch[i] ^ input[i];
            }

            CopyBlock(scratch, address);
            Permute(scratch);
            XorBlock(address, scratch);
        }

        private static void CopyBlock(ulong* destination, ulong* source)
        {
            for (int i = 0; i < QwordsInBlock; i++)
            {
                destination[i] = source[i];
            }
        }

        private static void XorBlock(ulong* destination, ulong* source)
        {
            for (int i = 0; i < QwordsInBlock; i += 4)
            {
                destination[i] ^= source[i];
                destination[i + 1] ^= source[i + 1];
                destination[i + 2] ^= source[i + 2];
                destination[i + 3] ^= source[i + 3];
            }
        }

        // The permutation P applied to the eight rows, then to the eight columns of the block viewed as an 8x8 matrix of 16-byte registers.
        private static void Permute(ulong* block)
        {
            for (int i = 0; i < 8; i++)
            {
                Round(block + (i * 16), 2);
            }

            for (int i = 0; i < 8; i++)
            {
                Round(block + (i * 2), 16);
            }
        }

        // The sixteen words are stored as eight pairs that are 'stride' words apart.
        // Values are copied to locals so the JIT can keep them in registers.
        private static void Round(ulong* v, int stride)
        {
            ulong* p1 = v + stride;
            ulong* p2 = p1 + stride;
            ulong* p3 = p2 + stride;
            ulong* p4 = p3 + stride;
            ulong* p5 = p4 + stride;
            ulong* p6 = p5 + stride;
            ulong* p7 = p6 + stride;

            ulong v0 = v[0], v1 = v[1], v2 = p1[0], v3 = p1[1], v4 = p2[0], v5 = p2[1], v6 = p3[0], v7 = p3[1];
            ulong v8 = p4[0], v9 = p4[1], v10 = p5[0], v11 = p5[1], v12 = p6[0], v13 = p6[1], v14 = p7[0], v15 = p7[1];

            Mix(ref v0, ref v4, ref v8, ref v12);
            Mix(ref v1, ref v5, ref v9, ref v13);
            Mix(ref v2, ref v6, ref v10, ref v14);
            Mix(ref v3, ref v7, ref v11, ref v15);
            Mix(ref v0, ref v5, ref v10, ref v15);
            Mix(ref v1, ref v6, ref v11, ref v12);
            Mix(ref v2, ref v7, ref v8, ref v13);
            Mix(ref v3, ref v4, ref v9, ref v14);

            v[0] = v0;
            v[1] = v1;
            p1[0] = v2;
            p1[1] = v3;
            p2[0] = v4;
            p2[1] = v5;
            p3[0] = v6;
            p3[1] = v7;
            p4[0] = v8;
            p4[1] = v9;
            p5[0] = v10;
            p5[1] = v11;
            p6[0] = v12;
            p6[1] = v13;
            p7[0] = v14;
            p7[1] = v15;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Mix(ref ulong a, ref ulong b, ref ulong c, ref ulong d)
        {
            a += b + (2 * ((ulong)(uint)a * (uint)b));
            d ^= a;
            d = (d >> 32) | (d << 32);
            c += d + (2 * ((ulong)(uint)c * (uint)d));
            b ^= c;
            b = (b >> 24) | (b << 40);
            a += b + (2 * ((ulong)(uint)a * (uint)b));
            d ^= a;
            d = (d >> 16) | (d << 48);
            c += d + (2 * ((ulong)(uint)c * (uint)d));
            b ^= c;
            b = (b >> 63) | (b << 1);
        }

        private sealed class MemoryFiller
        {
            private readonly ulong* _memory;
            private readonly int _passes;
            private readonly int _lanes;
            private readonly int _laneLength;
            private readonly int _segmentLength;
            private int _pass;
            private int _slice;

            public MemoryFiller(ulong* memory, int passes, int lanes, int laneLength, int segmentLength)
            {
                _memory = memory;
                _passes = passes;
                _lanes = lanes;
                _laneLength = laneLength;
                _segmentLength = segmentLength;
            }

            public void Fill()
            {
                Action<int> fillSegment = FillSegment;

                for (_pass = 0; _pass < _passes; _pass++)
                {
                    // Segments of the same slice are independent; slices are synchronization points.
                    for (_slice = 0; _slice < SyncPoints; _slice++)
                    {
                        Parallel.For(0, _lanes, fillSegment);
                    }
                }
            }

            private ulong* LaneStart(int lane) => _memory + ((long)lane * _laneLength * QwordsInBlock);

            private void FillSegment(int lane)
            {
                int pass = _pass;
                int slice = _slice;
                int segmentLength = _segmentLength;
                int laneLength = _laneLength;
                bool isDataIndependent = pass == 0 && slice < SyncPoints / 2;
                bool isFirstSlice = pass == 0 && slice == 0;

                ulong* scratch = stackalloc ulong[QwordsInBlock];
                ulong* addresses = stackalloc ulong[QwordsInBlock];
                ulong* input = stackalloc ulong[QwordsInBlock];

                if (isDataIndependent)
                {
                    for (int i = 0; i < QwordsInBlock; i++)
                    {
                        input[i] = 0;
                    }

                    input[0] = (ulong)pass;
                    input[1] = (ulong)lane;
                    input[2] = (ulong)slice;
                    input[3] = (ulong)((long)laneLength * _lanes);
                    input[4] = (ulong)_passes;
                    input[5] = TypeIdentifier;
                }

                int startIndex = 0;

                if (isFirstSlice)
                {
                    // The first two blocks of each lane come from H'.
                    startIndex = 2;
                    NextAddresses(addresses, input, scratch);
                }

                int column = (slice * segmentLength) + startIndex;
                ulong* laneStart = LaneStart(lane);
                ulong* current = laneStart + ((long)column * QwordsInBlock);
                ulong* previous = (column == 0 ? laneStart + ((long)laneLength * QwordsInBlock) : current) - QwordsInBlock;

                for (int index = startIndex; index < segmentLength; index++)
                {
                    ulong pseudoRandom;

                    if (isDataIndependent)
                    {
                        int addressIndex = index & (QwordsInBlock - 1);

                        if (addressIndex == 0)
                        {
                            NextAddresses(addresses, input, scratch);
                        }

                        pseudoRandom = addresses[addressIndex];
                    }
                    else
                    {
                        pseudoRandom = previous[0];
                    }

                    int referenceLane = isFirstSlice ? lane : (int)((uint)(pseudoRandom >> 32) % (uint)_lanes);
                    int referenceIndex = GetReferenceIndex(pass, slice, index, (uint)pseudoRandom, referenceLane == lane);
                    ulong* reference = LaneStart(referenceLane) + ((long)referenceIndex * QwordsInBlock);

                    FillBlock(previous, reference, current, scratch, withXor: pass != 0);

                    previous = current;
                    current += QwordsInBlock;
                }

                for (int i = 0; i < QwordsInBlock; i++)
                {
                    scratch[i] = 0;
                }
            }

            private int GetReferenceIndex(int pass, int slice, int index, uint pseudoRandom, bool isSameLane)
            {
                // Blocks of the current segment are only visible from the same lane; the previous block is never referenced.
                int finishedLength = pass == 0 ? slice * _segmentLength : _laneLength - _segmentLength;
                int areaSize;

                if (isSameLane)
                {
                    areaSize = finishedLength + index - 1;
                }
                else
                {
                    areaSize = index == 0 ? finishedLength - 1 : finishedLength;
                }

                ulong x = ((ulong)pseudoRandom * pseudoRandom) >> 32;
                long relativePosition = areaSize - 1 - (long)(((ulong)areaSize * x) >> 32);
                long startPosition = pass == 0 || slice == SyncPoints - 1 ? 0 : (slice + 1) * (long)_segmentLength;

                // Both terms are below the lane length, so a conditional subtraction replaces the modulo.
                long position = startPosition + relativePosition;
                return (int)(position >= _laneLength ? position - _laneLength : position);
            }
        }
    }
}
