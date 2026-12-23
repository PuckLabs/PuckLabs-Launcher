using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Rink
{
    // One team's new primary colour is shared by the alternate palette.
    // Copy only that complete RGBA field, backed by three catalogued sources.
    public static class ExtraCrowd
    {
        static readonly Regex Cas = new Regex(
            @"\A(?:Patch|Data)/Ps5/superbundlelayout/nhl_installpackage_05/cas_[0-9]{2}\.cas\z",
            RegexOptions.CultureInvariant);

        static long Offset(string s)
        {
            return long.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        static string Hash(byte[] bytes)
        {
            using (var h = SHA1.Create())
                return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        static byte[] Read(string root, string rel, long off, int count)
        {
            if (!Cas.IsMatch(rel) || count < 1 || count > 65536)
                throw new InvalidDataException("Indice dei colori non valido.");
            using (var input = File.OpenRead(Path.Combine(root, rel)))
            {
                if (off > input.Length - count) throw new EndOfStreamException();
                input.Position = off;
                var bytes = new byte[count];
                int used = 0;
                while (used < count)
                {
                    int n = input.Read(bytes, used, count - used);
                    if (n == 0) throw new EndOfStreamException();
                    used += n;
                }
                return bytes;
            }
        }

        static byte[] Verified(string game, string[] row, int field)
        {
            int length = checked((int)Offset(row[field + 2]));
            var bytes = Read(game, row[field], Offset(row[field + 1]), length);
            if (length < 136 || Hash(bytes) != row[field + 3] ||
                System.Text.Encoding.ASCII.GetString(bytes, 8, 4) != "RIFF" ||
                System.Text.Encoding.ASCII.GetString(bytes, 20, 4) != "EBXD") return null;
            return bytes;
        }

        // Target, original alternate, original primary, revised primary
        // (each path, offset, length, SHA-1), bundle path, digest offset, field.
        static byte[] Candidate(string game, string[] r)
        {
            var header = Read(game, r[16], Offset(r[17]), 20);
            if (BitConverter.ToString(header).Replace("-", "").ToLowerInvariant() != r[3]) return null;
            var alternate = Verified(game, r, 4);
            var prior = Verified(game, r, 8);
            var revised = Verified(game, r, 12);
            if (alternate == null || prior == null || revised == null ||
                alternate.Length != Offset(r[2]) || prior.Length != revised.Length || r[18] != "88")
                return null;
            for (int i = 0; i < prior.Length; i++)
            {
                if (i >= 88 && i < 104)
                {
                    if (alternate[i] != prior[i]) return null;
                }
                else if (prior[i] != revised[i]) return null;
            }
            Buffer.BlockCopy(revised, 88, alternate, 88, 16);
            return Hash(alternate) == r[3] ? alternate : null;
        }

        public static IEnumerable<Tuple<string, long, byte[]>> Items(string game)
        {
            var sep = new[] { '\r', '\n' };
            var map = Core.Resource("cas-map.tsv").Split(sep, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Split('\t')).Where(r => r.Length == 5 && r[4] != "-" && r[2] == r[3])
                .ToDictionary(r => r[0] + "|" + r[1] + "|" + r[2], r => r[4]);
            var lines = Core.Resource("extra-crowd.tsv").Split(sep, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length != 1) throw new InvalidDataException("Indice dei colori incompleto.");
            foreach (var line in lines)
            {
                var r = line.Split('\t');
                string expected;
                if (r.Length != 19 || !Cas.IsMatch(r[0]) ||
                    !map.TryGetValue(r[0] + "|" + r[1] + "|" + r[2], out expected) || r[3] != expected)
                    throw new InvalidDataException("Il riferimento non coincide con il catalogo dei colori.");
                byte[] result;
                try { result = Candidate(game, r); }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                if (result != null) yield return Tuple.Create(r[0], Offset(r[1]), result);
            }
        }
    }
}
