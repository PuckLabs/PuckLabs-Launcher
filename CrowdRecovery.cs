using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Rink
{
    // Intact original and revised versions establish the item flag or team
    // palette change. The full catalog digest confirms the result.
    public static class CrowdRecovery
    {
        static readonly Regex CasName = new Regex(
            @"\A(?:Patch|Data)/Ps5/superbundlelayout/nhl_installpackage_[0-9]{2}/cas_[0-9]{2}\.cas\z",
            RegexOptions.CultureInvariant);

        static long Position(string value)
        {
            return Int64.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        static int Number(string value)
        {
            return Int32.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        static string Hex(byte[] data)
        {
            return BitConverter.ToString(data).Replace("-", "").ToLowerInvariant();
        }

        static string Digest(byte[] data)
        {
            using (var h = SHA1.Create()) return Hex(h.ComputeHash(data));
        }

        static byte[] Read(string root, string path, long offset, int size)
        {
            if (!CasName.IsMatch(path) || size <= 0 || size > 65536)
                throw new InvalidDataException("Riferimento CAS della folla non valido.");
            using (var input = File.OpenRead(Path.Combine(root, path)))
            {
                if (offset > input.Length - size) throw new EndOfStreamException();
                input.Position = offset;
                var data = new byte[size];
                int n = 0;
                while (n < size)
                {
                    int count = input.Read(data, n, size - n);
                    if (count == 0) throw new EndOfStreamException();
                    n += count;
                }
                return data;
            }
        }

        static byte[] Source(string root, string[] row, int field)
        {
            byte[] data = Read(root, row[field], Position(row[field + 1]), Number(row[field + 2]));
            if (Digest(data) != row[field + 3] || data.Length < 28 ||
                System.Text.Encoding.ASCII.GetString(data, 8, 4) != "RIFF" ||
                System.Text.Encoding.ASCII.GetString(data, 20, 4) != "EBXD")
                return null;
            return data;
        }

        // A team's alternate palette has the same three RGBA fields in a
        // different order. Require a one-to-one match and one changed field.
        static bool TransferColor(byte[] item, byte[] basis, byte[] revision)
        {
            const int start = 88, width = 16, end = start + 3 * width;
            if (item.Length < end || basis.Length < end) return false;
            for (int i = 0; i < basis.Length; i++)
                if ((i < start || i >= end) && basis[i] != revision[i]) return false;
            int change = -1, target = -1;
            var used = new HashSet<int>();
            for (int src = start; src < end; src += width)
            {
                int match = -1;
                for (int dst = start; dst < end; dst += width)
                {
                    if (!SameField(basis, src, item, dst, width)) continue;
                    if (match >= 0) return false;
                    match = dst;
                }
                if (match < 0 || !used.Add(match)) return false;
                if (SameField(basis, src, revision, src, width)) continue;
                if (change >= 0) return false;
                change = src;
                target = match;
            }
            if (change < 0) return false;
            Buffer.BlockCopy(revision, change, item, target, width);
            return true;
        }

        static bool SameField(byte[] a, int x, byte[] b, int y, int size)
        {
            for (int i = 0; i < size; i++)
                if (a[x + i] != b[y + i]) return false;
            return true;
        }

        // Target, original item, intact basis and its revision each use
        // four columns (CAS, offset, length, SHA-1). The last three columns
        // identify the bundle CAS, its digest location and the field offset.
        static byte[] Candidate(string game, string[] row)
        {
            if (Hex(Read(game, row[16], Position(row[17]), 20)) != row[3]) return null;
            var item = Source(game, row, 4);
            var basis = Source(game, row, 8);
            var revision = Source(game, row, 12);
            int field = Number(row[18]);
            if (item == null || basis == null || revision == null ||
                item.Length != Number(row[2]) || basis.Length != revision.Length ||
                field >= item.Length || field >= basis.Length)
                return null;
            if (field == 88)
            {
                if (!TransferColor(item, basis, revision)) return null;
            }
            else
            {
                if (field != 264 || item[field] != basis[field] || revision[field] == basis[field])
                    return null;
                for (int i = 0; i < basis.Length; i++)
                    if (i != field && basis[i] != revision[i]) return null;
                item[field] = revision[field];
            }
            return Digest(item) == row[3] ? item : null;
        }

        public static IEnumerable<Tuple<string, long, byte[]>> Items(string game)
        {
            var sep = new[] { '\r', '\n' };
            var expected = Core.Resource("cas-map.tsv").Split(sep, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Split('\t')).Where(r => r.Length == 5 && r[4] != "-" && r[2] == r[3])
                .ToDictionary(r => r[0] + "|" + r[1] + "|" + r[2], r => r[4]);
            var rows = Core.Resource("crowd.tsv").Split(sep, StringSplitOptions.RemoveEmptyEntries);
            if (rows.Length != 165) throw new InvalidDataException("Indice EBX della folla incompleto.");
            foreach (var line in rows)
            {
                string[] r = line.Split('\t');
                if (r.Length != 19 || !CasName.IsMatch(r[0]))
                    throw new InvalidDataException("Riferimento EBX della folla non valido.");
                string key = r[0] + "|" + r[1] + "|" + r[2], digest;
                if (!expected.TryGetValue(key, out digest) || digest != r[3])
                    throw new InvalidDataException("Riferimento della folla assente o duplicato nel catalogo.");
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
