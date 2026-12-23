using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Rink
{
    // Rebuild local RIFF EBX texture references from a healthy EBX of the
    // same layout, an intact bundle header and an existing EFIX import.
    // The resource map holds locations and checksums, never game payloads.
    public static class EbxRecovery
    {
        const int NameStart = 152;
        const int FooterSize = 124;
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
                throw new InvalidDataException("Riferimento EBX non valido.");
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

        // TSV fields are target [0..3], template [4..7], bundle header
        // [8..10], SHA-1/name/RID offsets [11..13], importer [14..17],
        // and the file GUID + object GUID pair offset [18].
        static byte[] Candidate(string game, string[] r)
        {
            int length = Number(r[2]);
            var header = Read(game, r, 8);
            int hash = Number(r[11]), name = Number(r[12]), rid = Number(r[13]);
            if (hash > header.Length - 20 || Hex(header, hash, 20) != r[3] ||
                name >= header.Length || rid > header.Length - 8) return null;
            int zero = Array.IndexOf(header, (byte)0, name);
            if (zero <= name) return null;
            int nameSize = zero - name + 1;
            int tail = NameStart + nameSize + (nameSize & 1);
            if (tail + FooterSize != length) return null;

            var model = Read(game, r, 4);
            int start = model.Length - FooterSize;
            if (Digest(model) != r[7] || start <= NameStart ||
                !Marker(model, 8, "RIFF") || !Marker(model, 20, "EBXD") ||
                !Marker(model, start, "EFIX") || !Marker(model, model.Length - 16, "EBXX")) return null;
            var foreign = Read(game, r, 14);
            int link = Number(r[18]);
            if (Digest(foreign) != r[17] || !IsImport(foreign, link)) return null;

            var result = new byte[length];
            Buffer.BlockCopy(model, 0, result, 0, NameStart);
            Buffer.BlockCopy(header, name, result, NameStart, nameSize);
            Buffer.BlockCopy(model, start, result, tail, FooterSize);
            Buffer.BlockCopy(foreign, link + 16, result, 40, 16);
            Buffer.BlockCopy(foreign, link, result, tail + 8, 16);
            Buffer.BlockCopy(header, rid, result, 88, 8);

            // The outer block uses big-endian sizes. RIFF sizes are little-endian.
            int payload = length - 8;
            result[0] = result[1] = result[4] = 0;
            result[2] = result[6] = (byte)(payload >> 8);
            result[3] = result[7] = (byte)(payload & 255);
            result[5] = 0x70;
            Buffer.BlockCopy(BitConverter.GetBytes(length - 16), 0, result, 12, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(NameStart + nameSize - 28), 0, result, 24, 4);
            return Digest(result) == r[3] ? result : null;
        }

        public static IEnumerable<Tuple<string, long, byte[]>> Items(string game)
        {
            var sep = new[] { '\r', '\n' };
            var expected = Core.Resource("cas-map.tsv").Split(sep, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Split('\t')).Where(r => r.Length == 5 && r[4] != "-" && r[2] == r[3])
                .ToDictionary(r => r[0] + "|" + r[1] + "|" + r[2], r => r[4]);
            var rows = Core.Resource("ebx.tsv").Split(sep, StringSplitOptions.RemoveEmptyEntries);
            if (rows.Length != 180) throw new InvalidDataException("Indice EBX incompleto.");
            foreach (var line in rows)
            {
                string[] r = line.Split('\t');
                if (r.Length != 19 || !CasName.IsMatch(r[0]))
                    throw new InvalidDataException("Riferimento EBX non valido.");
                string key = r[0] + "|" + r[1] + "|" + r[2], digest;
                if (!expected.TryGetValue(key, out digest) || digest != r[3])
                    throw new InvalidDataException("Riferimento EBX assente o duplicato nel catalogo.");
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
