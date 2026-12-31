using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace FourPillars.UI
{
    /// <summary>Tells Unity not to strip these classes: only JsonUtility fills them, so they look unused.</summary>
    sealed class PreserveAttribute : Attribute { }

    /// <summary>What the page answers. The protocol is in docs/actualizar.md of ezetarsi/projects.</summary>
    [Serializable, Preserve]
    public class UpdateOffer
    {
        public bool hay;
        public string version, nota;
        public int numero;
        public long bytes, total;
    }

    [Serializable, Preserve]
    public class UpdatePlan
    {
        [Serializable, Preserve]
        public class Source
        {
            public int i;
            public string ruta, sha256;
            public long bytes;
        }

        [Serializable, Preserve]
        public class Target
        {
            public string ruta, sha256;
            public long bytes;
            /// <summary>In groups of four: what to do, from which file, from where and how much.</summary>
            public long[] pasos;
        }

        public string version, exe;
        public int numero;
        public long bytes;
        public Source[] viejos;
        public Target[] archivos;

        const int Block = 1 << 18;

        /// <summary>Installed files that are missing or damaged.</summary>
        public List<int> Broken(Func<string, string> installed)
        {
            List<int> broken = new List<int>();
            foreach (Source source in viejos) if (Hash(installed(source.ruta)) != source.sha256) broken.Add(source.i);
            return broken;
        }

        /// <summary>Whether an earlier try already built it.</summary>
        public bool IsBuilt(string folder)
        {
            foreach (Target target in archivos) if (Hash(Inside(folder, target.ruta)) != target.sha256) return false;
            return true;
        }

        /// <summary>Builds the new files from the installed ones and what was downloaded. Throws if anything does not match.</summary>
        public void Build(Func<string, string> installed, string data, string folder, Action<float> progress, Func<bool> stop)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Dictionary<int, FileStream> sources = new Dictionary<int, FileStream>();
            byte[] block = new byte[Block];
            long total = 1, done = 0;
            foreach (Target target in archivos) total += target.bytes;
            try
            {
                foreach (Source source in viejos) sources[source.i] = Read(installed(source.ruta));
                using FileStream arrived = Read(data);
                foreach (Target target in archivos)
                {
                    string path = Inside(folder, target.ruta);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using (FileStream output = new FileStream(path, FileMode.Create, FileAccess.Write))
                    {
                        for (int p = 0; p + 3 < target.pasos.Length; p += 4)
                        {
                            if (stop()) throw new OperationCanceledException();
                            long from = target.pasos[p + 2], length = target.pasos[p + 3];
                            switch (target.pasos[p])
                            {
                                case 0:
                                    FileStream source = sources[(int)target.pasos[p + 1]];
                                    source.Position = from;
                                    Copy(source, output, length, block);
                                    break;
                                case 1:
                                    if (from == length) Copy(arrived, output, length, block);
                                    else Inflate(arrived, output, (int)from, length, block);
                                    break;
                                case 2:
                                    CopyShifted(sources[(int)target.pasos[p + 1]], output, from, length, block);
                                    break;
                                default: throw new InvalidDataException("Unknown step");
                            }
                            done += length;
                            progress(done / (float)total);
                        }
                    }
                    if (Hash(path) != target.sha256) throw new InvalidDataException("Does not match: " + target.ruta);
                }
            }
            finally
            {
                foreach (FileStream source in sources.Values) source.Dispose();
            }
        }

        static FileStream Read(string path) => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16);

        /// <summary>No path may leave the folder.</summary>
        static string Inside(string folder, string relative)
        {
            string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar, path = Path.GetFullPath(Path.Combine(folder, relative));
            if (!path.StartsWith(root, StringComparison.Ordinal)) throw new InvalidDataException("Invalid path");
            return path;
        }

        static string Hash(string path)
        {
            if (!File.Exists(path)) return "";
            using FileStream file = Read(path);
            using SHA256 sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
        }

        static void Fill(Stream from, byte[] block, int count)
        {
            for (int have = 0; have < count;)
            {
                int read = from.Read(block, have, count - have);
                if (read <= 0) throw new EndOfStreamException();
                have += read;
            }
        }

        static void Copy(Stream from, Stream to, long length, byte[] block)
        {
            while (length > 0)
            {
                int count = (int)Math.Min(length, block.Length);
                Fill(from, block, count);
                to.Write(block, 0, count);
                length -= count;
            }
        }

        static void Inflate(Stream from, Stream to, int packed, long length, byte[] block)
        {
            byte[] piece = new byte[packed];
            Fill(from, piece, packed);
            // The first two bytes are the zlib header, which DeflateStream does not understand.
            using MemoryStream memory = new MemoryStream(piece, 2, packed - 2);
            using DeflateStream inflate = new DeflateStream(memory, CompressionMode.Decompress);
            Copy(inflate, to, length, block);
        }

        /// <summary>Copies from a bit that may fall in the middle of a byte.</summary>
        static void CopyShifted(Stream from, Stream to, long bit, long length, byte[] block)
        {
            int shift = (int)(bit & 7);
            from.Position = bit >> 3;
            if (shift == 0)
            {
                Copy(from, to, length, block);
                return;
            }
            byte[] output = new byte[block.Length];
            int low = from.ReadByte();
            while (length > 0)
            {
                int count = (int)Math.Min(length, block.Length);
                Fill(from, block, count);
                for (int i = 0; i < count; i++)
                {
                    output[i] = (byte)((low | block[i] << 8) >> shift);
                    low = block[i];
                }
                to.Write(output, 0, count);
                length -= count;
            }
        }
    }
}
