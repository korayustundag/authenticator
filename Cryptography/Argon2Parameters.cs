namespace Authenticator.Cryptography
{
    /// <summary>
    /// The cost parameters of an Argon2id derivation.
    /// </summary>
    internal sealed class Argon2Parameters
    {
        private const int MinMemoryKiB = 8 * 1024;
        private const int MaxMemoryKiB = 1024 * 1024;
        private const int MaxIterations = 64;
        private const int MaxParallelism = 16;

        /// <summary>
        /// 128 MiB of memory, 3 passes and 4 lanes.
        /// </summary>
        public static readonly Argon2Parameters Default = new Argon2Parameters(128 * 1024, 3, 4);

        /// <summary>
        /// 256 MiB of memory, 3 passes and 4 lanes. A PIN has few possible values, so every attempt is made more expensive.
        /// </summary>
        public static readonly Argon2Parameters Pin = new Argon2Parameters(256 * 1024, 3, 4);

        public Argon2Parameters(int memoryKiB, int iterations, int parallelism)
        {
            MemoryKiB = memoryKiB;
            Iterations = iterations;
            Parallelism = parallelism;
        }

        public int MemoryKiB { get; }

        public int Iterations { get; }

        public int Parallelism { get; }

        /// <summary>
        /// Gets a value indicating whether the parameters are acceptable when they come from a file.
        /// The limits keep a crafted file from exhausting the memory or the processor.
        /// </summary>
        public bool IsWithinLimits =>
            MemoryKiB >= MinMemoryKiB && MemoryKiB <= MaxMemoryKiB &&
            Iterations >= 1 && Iterations <= MaxIterations &&
            Parallelism >= 1 && Parallelism <= MaxParallelism;
    }
}
