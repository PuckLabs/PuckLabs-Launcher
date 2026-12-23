using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Rink
{
    // Two goalie blocker mesh references. Resolve the file GUID and both
    // exported object GUIDs through the existing EBX import tables. Use an
    // intact local mesh of the same layout for the fixed sections only.
    public static class MeshRecovery
    {
        const int NameStart = 568;
        const int FooterSize = 280;
        static readonly Regex CasName = new Regex(
            @"\A(?:Patch|Data)/Ps5/superbundlelayout/nhl_installpackage_[0-9]{2}/cas_[0-9]{2}\.cas\z",
            RegexOptions.CultureInvariant);

        static int Number(string s)
        {
            return Int32.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        static long Position(string s)
        {
            return Int64.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        static string Hex(byte[] b, int p, int n)
        {
            return BitConverter.ToString(b, p, n).Replace("-", "").ToLowerInvariant();
        }

        static string Digest(byte[] bytes)
        {
            using (var h = SHA1.Create()) return Hex(h.ComputeHash(bytes), 0, 20);
        }

        static byte[] Read(string root, string[] row, int field)
        {
            string path = row[field];
            long offset = Position(row[field + 1]);
            int size = Number(row[field + 2]);
            if (!CasName.IsMatch(path) || size <= 0 || size > 65536)
                throw new InvalidDataException("Riferimento mesh non valido.");
            using (var f = File.OpenRead(Path.Combine(root, path)))
            {
                if (offset > f.Length - size) throw new EndOfStreamException();
                f.Position = offset;
                var bytes = new byte[size];
                int used = 0;
                while (used < size)
                {
                    int n = f.Read(bytes, used, size - used);
                    if (n == 0) throw new EndOfStreamException();
                    used += n;
                }
                return bytes;
            }
        }

        static bool Marker(byte[] data, int pos, string text)
        {
            if (pos < 0 || pos > data.Length - text.Length) return false;
            for (int i = 0; i < text.Length; i++)
                if (data[pos + i] != text[i]) return false;
            return true;
        }

        // Restrict the GUID pair to the EFIX import array, after the type,
        // signature, export, instance, pointer and resource counts.
        static bool IsImport(byte[] data, int link)
        {
            if (!Marker(data, 8, "RIFF") || !Marker(data, 20, "EBXD") ||
                link > data.Length - 32 || data.Length < 28) return false;
            uint body = BitConverter.ToUInt32(data, 24);
            if (body > data.Length - 28) return false;
            int pos = 28 + (int)body + ((int)body & 1);
            if (pos > data.Length - 24 || !Marker(data, pos, "EFIX")) return false;
            uint size = BitConverter.ToUInt32(data, pos + 4);
            if (size > data.Length - pos - 8) return false;
            int end = pos + 8 + (int)size;
            pos += 24;
            foreach (int stride in new[] { 16, 4, 0, 4, 4, 4 })
            {
                if (pos > end - 4) return false;
                uint count = BitConverter.ToUInt32(data, pos);
                pos += 4;
                if (stride != 0 && count > (end - pos) / stride) return false;
                pos += (int)count * stride;
            }
            if (pos > end - 4) return false;
            uint pairs = BitConverter.ToUInt32(data, pos);
            pos += 4;
            return pairs <= (end - pos) / 32 && link >= pos && (link - pos) % 32 == 0 &&
                (link - pos) / 32 < pairs;
        }

        static void SetLength(byte[] result, int pos, int n)
        {
            // The RIFF payload uses little-endian sizes.
            Buffer.BlockCopy(BitConverter.GetBytes(n), 0, result, pos, 4);
        }

        // Target [0..3], template [4..7], bundle [8..10], offsets of
        // hash/name/RID/h64 [11..14], primary and second import [15..24].
        static byte[] Candidate(string game, string[] r)
        {
            int length = Number(r[2]);
            if (length <= NameStart + FooterSize || length > 65536) return null;
            var header = Read(game, r, 8);
            int hash = Number(r[11]), name = Number(r[12]);
            int rid = Number(r[13]), tag = Number(r[14]);
            if (hash > header.Length - 20 || Hex(header, hash, 20) != r[3] ||
                name >= header.Length || rid > header.Length - 8 ||
                tag < 4 || tag > header.Length - 4 || !Marker(header, tag - 4, "h64\0"))
                return null;
            int zero = Array.IndexOf(header, (byte)0, name);
            if (zero <= name || zero - name < 5 || !Marker(header, zero - 5, "_mesh"))
                return null;
            int end = NameStart + zero - name + 2;
            int footer = end + (end & 1);
            if (footer + FooterSize != length) return null;

            var model = Read(game, r, 4);
            var first = Read(game, r, 15);
            var second = Read(game, r, 20);
            int a = Number(r[19]), b = Number(r[24]);
            if (Digest(model) != r[7] || model.Length < NameStart + FooterSize ||
                !Marker(model, 8, "RIFF") || !Marker(model, 20, "EBXD") ||
                !Marker(model, model.Length - FooterSize, "EFIX") ||
                Digest(first) != r[18] || Digest(second) != r[23] ||
                !IsImport(first, a) || !IsImport(second, b)) return null;
            if (Hex(first, a, 16) != Hex(second, b, 16) ||
                Hex(first, a + 16, 16) == Hex(second, b + 16, 16)) return null;

            var result = new byte[length];
            Buffer.BlockCopy(model, 0, result, 0, NameStart);
            Buffer.BlockCopy(header, name, result, NameStart, zero - name);
            Buffer.BlockCopy(model, model.Length - FooterSize, result, footer, FooterSize);
            // The outer block stores both raw and stored sizes as big-endian.
            result[2] = result[6] = (byte)((length - 8) >> 8);
            result[3] = result[7] = (byte)((length - 8) & 255);
            SetLength(result, 12, length - 16);
            SetLength(result, 24, end - 28);
            SetLength(result, 376, end - 1 - 376);
            Buffer.BlockCopy(first, a + 16, result, 40, 16);
            Buffer.BlockCopy(header, rid, result, 152, 8);
            Buffer.BlockCopy(header, tag, result, 196, 4);
            Buffer.BlockCopy(second, b + 16, result, 312, 16);
            Buffer.BlockCopy(first, a, result, footer + 8, 16);
            return Digest(result) == r[3] ? result : null;
        }

        public static IEnumerable<Tuple<string, long, byte[]>> Items(string game)
        {
            var sep = new[] { '\r', '\n' };
            var expected = Core.Resource("cas-map.tsv").Split(sep, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Split('\t')).Where(r => r.Length == 5 && r[4] != "-" && r[2] == r[3])
                .ToDictionary(r => r[0] + "|" + r[1] + "|" + r[2], r => r[4]);
            var rows = Core.Resource("mesh.tsv").Split(sep, StringSplitOptions.RemoveEmptyEntries);
            if (rows.Length != 2) throw new InvalidDataException("Indice mesh incompleto.");
            foreach (var line in rows)
            {
                string[] r = line.Split('\t');
                if (r.Length != 25 || !CasName.IsMatch(r[0]))
                    throw new InvalidDataException("Riferimento mesh non valido.");
                string key = r[0] + "|" + r[1] + "|" + r[2], digest;
                if (!expected.TryGetValue(key, out digest) || digest != r[3])
                    throw new InvalidDataException("Riferimento mesh assente o duplicato nel catalogo.");
                expected.Remove(key);
                byte[] candidate;
                try { candidate = Candidate(game, r); }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                if (candidate != null) yield return Tuple.Create(r[0], Position(r[1]), candidate);
            }
        }
    }
}
