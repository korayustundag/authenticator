using System.IO;

namespace Authenticator.Storage
{
    internal static class AtomicFile
    {
        private const int BufferSize = 4096;

        /// <summary>
        /// Writes a file so that an interruption leaves either the old or the new content, never a mixture.
        /// </summary>
        public static void WriteAllBytes(string path, byte[] data)
        {
            string temporaryPath = path + ".tmp";

            using (FileStream stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize))
            {
                stream.Write(data, 0, data.Length);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(path))
            {
                File.Replace(temporaryPath, path, null);
            }
            else
            {
                File.Move(temporaryPath, path);
            }
        }
    }
}
