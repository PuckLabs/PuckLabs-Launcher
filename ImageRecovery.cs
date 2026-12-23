using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Rink
{
    // An image can differ from its neighbours while sharing a complete
    // prefix or tail. Accept a donor only if the resulting WHOLE resource
    // matches the game's catalog. Each record contains locations only.
    public static class ImageRecovery
    {
        static readonly Regex CasName = new Regex(
            @"\A(?:Patch|Data)/Ps5/superbundlelayout/nhl_installpackage_[0-9]{2}/cas_[0-9]{2,3}\.cas\z",
            RegexOptions.CultureInvariant);

        static long Number(string s)
        {
            return Int64.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        static bool Read(string game, string path, long offset, byte[] buffer, int start, int count)
        {
            if (!CasName.IsMatch(path)) throw new InvalidDataException("Percorso immagine non valido.");
            try
            {
                using (var file = File.OpenRead(Path.Combine(game, path)))
                {
                    if (offset > file.Length - count) return false;
                    file.Position = offset;
                    while (count > 0)
                    {
                        int n = file.Read(buffer, start, count);
                        if (n == 0) return false;
                        count -= n;
                        start += n;
                    }
                    return true;
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        static string Hash(byte[] bytes)
        {
            using (var sha = SHA1.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        static bool FragmentMatches(byte[] input, int start, int count, string expected)
        {
            using (var h = SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(input, start, count))
                    .Replace("-", "").ToLowerInvariant() == expected;
        }

        // Some installations include a readable edge in the target already.
        // Otherwise an optional, separately extracted personal fragment can
        // supply it. Only a fixed leaf name, byte count and hash are accepted.
        static bool Fragment(string[] row, byte[] bytes, int start, int count)
        {
            if (count == 0) return row[8] == "-" && row[10] == "-";
            if (count != 131072 || !Regex.IsMatch(row[8], @"\Aedge_[0-9]{4}\.bin\z")) return false;
            if (FragmentMatches(bytes, start, count, row[10])) return true;
            string folder = Core.Fragments;
            if (String.IsNullOrWhiteSpace(folder) || !Regex.IsMatch(folder, @"\A[A-Za-z]:[\\/]") ||
                folder.IndexOf(':', 2) >= 0) return false;
            try
            {
                string dir = Path.GetFullPath(folder);
                var type = new DriveInfo(Path.GetPathRoot(dir)).DriveType;
                if (type != DriveType.Fixed && type != DriveType.Removable && type != DriveType.Ram)
                    return false;
                for (var d = new DirectoryInfo(dir); d != null; d = d.Parent)
                    if (!d.Exists || (d.Attributes & FileAttributes.ReparsePoint) != 0) return false;
                var file = new FileInfo(Path.Combine(dir, row[8]));
                if (!file.Exists || file.Length != count || (file.Attributes & FileAttributes.ReparsePoint) != 0)
                    return false;
                using (var f = file.OpenRead())
                {
                    if (f.Length != count) return false;
                    int used = 0;
                    while (used < count)
                    {
                        int n = f.Read(bytes, start + used, count - used);
                        if (n == 0) return false;
                        used += n;
                    }
                }
                return FragmentMatches(bytes, start, count, row[10]);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
        }

        public static IEnumerable<Tuple<string, long, byte[]>> Items(string game)
        {
            var sep = new[] { '\r', '\n' };
            var map = Core.Resource("cas-map.tsv").Split(sep, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Split('\t')).Where(r => r.Length == 5 && r[4] != "-" && r[2] != r[3])
                .ToDictionary(r => r[0] + "|" + r[1], r => r);
            var gaps = Core.Resource("ranges.txt").Split(sep, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Split('|')).Where(r => r.Length == 3).ToLookup(r => r[0]);

            // Target path/offset/size, relative gap start/length, expected
            // digest, donor path and absolute offset, optional leading fragment
            // file name, fragment length and SHA-256.
            var rows = Core.Resource("images.tsv").Split(sep, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Split('\t')).ToList();
            if (rows.Count == 0 || rows.Any(r => r.Length != 11))
                throw new InvalidDataException("Indice immagini incompleto.");

            foreach (var group in rows.GroupBy(r => r[0] + "|" + r[1]))
            {
                string[] expected;
                if (!map.TryGetValue(group.Key, out expected))
                    throw new InvalidDataException("Immagine assente dal catalogo.");
                string target = expected[0], digest = expected[4];
                long offset = Number(expected[1]);
                int size = checked((int)Number(expected[2]));
                int count = checked((int)Number(expected[3]));
                int start = checked((int)Number(group.First()[3]));
                if (size > 8 * 1024 * 1024 || count <= 0 || count >= size ||
                    start > size - count || (start != 0 && start + count != size) ||
                    !gaps[target].Any(g => Math.Max(Number(g[1]), offset) == offset + start &&
                        Math.Min(Number(g[2]), offset + size) == offset + start + count))
                    throw new InvalidDataException("Intervallo immagine non valido.");

                var bytes = new byte[size];
                if (!Read(game, target, offset, bytes, 0, size)) continue;
                if (Hash(bytes) == digest) continue;
                string[] first = group.First();
                int fragment = checked((int)Number(first[9]));
                if (fragment >= count || !Fragment(first, bytes, start, fragment)) continue;
                int remaining = count - fragment;
                foreach (var row in group)
                {
                    if (Number(row[2]) != size || Number(row[3]) != start ||
                        Number(row[4]) != count || row[5] != digest || row[8] != first[8] ||
                        row[9] != first[9] || row[10] != first[10])
                        throw new InvalidDataException("Indice immagine incompatibile con il catalogo.");
                    long donor = Number(row[7]);
                    if (gaps[row[6]].Any(g => Number(g[1]) < checked(donor + remaining) && donor < Number(g[2])))
                        throw new InvalidDataException("Il frammento sorgente comprende una lacuna.");
                    // Every alternative replaces the same span of the one buffer.
                    if (!Read(game, row[6], donor, bytes, start + fragment, remaining) || Hash(bytes) != digest) continue;
                    yield return Tuple.Create(target, offset, bytes);
                    break;
                }
            }
        }
    }
}
