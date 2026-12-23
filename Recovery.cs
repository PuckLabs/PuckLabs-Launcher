using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace Rink
{
    // Builds an offline overlay for PPSA34063 01.003.001. Never edits the installation.
    public static class Recovery
    {
        const int ExpectedHashes = 837;
        const string Patch06 = "Patch/Ps5/superbundlelayout/nhl_installpackage_05/cas_06.cas";
        const string Base07 = "Data/Ps5/superbundlelayout/nhl_installpackage_07/cas_07.cas";
        const string Base08 = "Data/Ps5/superbundlelayout/nhl_installpackage_07/cas_08.cas";
        const string Report = "Riepilogo.txt";

        sealed class Span
        {
            public long Start, End;
        }

        sealed class Resource
        {
            public long Start;
            public int Size, Suspect;
            public string Expected;
            public string Source;
            public long SourceOffset;
        }

        sealed class Archive
        {
            public string Path;
            public long Minimum;
            public readonly List<Span> Gaps = new List<Span>();
            public readonly List<Resource> Items = new List<Resource>();
        }

        static void Check(bool success, string message)
        {
            if (!success) throw new InvalidDataException(message);
        }

        // SHA-1 is the resource identifier stored in the game's existing catalogs.
        static string Hash(byte[] bytes, int count)
        {
            using (var h = SHA1.Create())
                return BitConverter.ToString(h.ComputeHash(bytes, 0, count)).Replace("-", "").ToLowerInvariant();
        }

        static long Number(string s)
        {
            return Int64.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        static List<Archive> Index()
        {
            const string error = "Le mappe CAS integrate non corrispondono alla versione supportata.";
            var files = new Dictionary<string, Archive>(StringComparer.OrdinalIgnoreCase);
            var sep = new[] { '\r', '\n' };
            foreach (var line in Core.Resource("ranges.txt").Split(sep, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] r = line.Split('|');
                Check(r.Length == 3 && Regex.IsMatch(r[0],
                    @"\APatch/Ps5/superbundlelayout/nhl_installpackage_[0-9]{2}/cas_[0-9]{2}\.cas\z"), error);
                Archive file;
                if (!files.TryGetValue(r[0], out file)) files.Add(r[0], file = new Archive { Path = r[0] });
                var gap = new Span { Start = Number(r[1]), End = Number(r[2]) };
                Check(gap.End > gap.Start && !file.Gaps.Any(g => gap.End > g.Start && gap.Start < g.End), error);
                file.Gaps.Add(gap);
                file.Minimum = Math.Max(file.Minimum, gap.End);
            }
            Check(files.Count == 32 && files.Values.Sum(f => f.Gaps.Count) == 62, error);
            foreach (var file in files.Values) file.Gaps.Sort((a, b) => a.Start.CompareTo(b.Start));
            foreach (var line in Core.Resource("cas-map.tsv").Split(sep, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] r = line.Split('\t');
                Check(r.Length == 5 && files.ContainsKey(r[0]), error);
                var file = files[r[0]];
                long start = Number(r[1]), size = Number(r[2]), end = checked(start + size), count = Number(r[3]);
                Check(size > 0 && count > 0 && count == file.Gaps.Sum(g =>
                    Math.Max(0L, Math.Min(end, g.End) - Math.Max(start, g.Start))), error);
                file.Minimum = Math.Max(file.Minimum, end);
                if (r[4] == "-") continue; // never transfer an unindexed header, tail or asset
                Check(size <= 8 * 1024 * 1024 && r[4].Length == 40 && r[4].All(Uri.IsHexDigit), error);
                Check(!file.Items.Any(x => x.Start + x.Size > start), error);
                file.Items.Add(new Resource { Start = start, Size = (int)size,
                    Suspect = (int)count, Expected = r[4].ToLowerInvariant() });
            }
            Check(files.Values.Sum(f => f.Items.Count) == ExpectedHashes, error);
            return files.Values.Where(f => f.Items.Count != 0).OrderBy(f => f.Path, StringComparer.Ordinal).ToList();
        }

        // Corresponding offsets in the base game, verified against the patch catalog.
        static string LocalSource(Archive file, Resource item, out long offset)
        {
            offset = 0;
            if (file.Path != Patch06) return null;
            switch (item.Start)
            {
                case 96849846: offset = 137089248; return Base07;
                case 102445158: offset = 139886904; return Base07;
                case 108046813: offset = 281916168; return Base08;
                default: return null;
            }
        }

        // The supported installations can use local junctions for read-only Data and Patch.
        // Resolve physical directories too, so aliases cannot put the output inside an input.
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFile(string path, uint access, FileShare share,
            IntPtr security, FileMode mode, uint flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetFinalPathNameByHandle(SafeFileHandle h, StringBuilder path, uint capacity, uint flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateDirectory(string path, IntPtr security);

        static string Local(string raw)
        {
            const string error = "Usa un percorso assoluto su un disco locale.";
            Check(!String.IsNullOrWhiteSpace(raw) && Regex.IsMatch(raw, @"\A[A-Za-z]:[\\/]") &&
                raw.IndexOf(':', 2) < 0 && !raw.Contains("\""), error);
            string path = Path.GetFullPath(raw);
            var type = new DriveInfo(Path.GetPathRoot(path)).DriveType;
            Check(type == DriveType.Fixed || type == DriveType.Removable || type == DriveType.Ram, error);
            return path.Length > 3 ? path.TrimEnd('\\') : path;
        }

        static string Physical(string folder)
        {
            using (var h = CreateFile(folder, 0, FileShare.ReadWrite | FileShare.Delete,
                IntPtr.Zero, FileMode.Open, 0x02000000, IntPtr.Zero))
            {
                Check(!h.IsInvalid, "Cartella locale non accessibile.");
                var buf = new StringBuilder(1024);
                uint n = GetFinalPathNameByHandle(h, buf, (uint)buf.Capacity, 0);
                Check(n > 0 && n < buf.Capacity && buf.ToString().StartsWith(@"\\?\", StringComparison.Ordinal),
                    "Impossibile verificare il percorso fisico.");
                return Local(buf.ToString().Substring(4));
            }
        }

        static void Outside(string output, string folder)
        {
            Check(!(output + "\\").StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase),
                "Scegli una destinazione esterna alle due installazioni.");
        }

        static string Destination(string raw)
        {
            var path = Local(raw);
            string parent = Path.GetDirectoryName(path), name = Path.GetFileName(path);
            Check(!String.IsNullOrEmpty(parent) && Directory.Exists(parent) && !Directory.Exists(path) &&
                !File.Exists(path) && !String.IsNullOrWhiteSpace(name) &&
                !Regex.IsMatch(name, @"^(?:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)", RegexOptions.IgnoreCase),
                "Scegli una nuova cartella in una posizione esistente.");
            for (var dir = new DirectoryInfo(parent); dir != null; dir = dir.Parent)
                Check((dir.Attributes & FileAttributes.ReparsePoint) == 0,
                    "La destinazione non può attraversare collegamenti o giunzioni.");
            return Path.Combine(Physical(parent), name);
        }

        static string Input(string value, string output, List<Archive> files)
        {
            string root = Physical(Local(value));
            Outside(output, root);
            foreach (var relative in new[] { "Data", "Patch", "sce_sys", "Data/Ps5", "Patch/Ps5",
                "Data/Ps5/superbundlelayout", "Patch/Ps5/superbundlelayout", Path.GetDirectoryName(Base07) }
                .Concat(files.Select(f => Path.GetDirectoryName(f.Path))).Distinct())
            {
                string dir = Path.Combine(root, relative);
                if (Directory.Exists(dir)) Outside(output, Physical(dir));
            }
            Check(Core.ValidGame(root), "La cartella scelta deve contenere PPSA34063, versione 01.003.001.");
            return root;
        }

        static FileStream Open(string root, string relative)
        {
            if (root == null) return null;
            var path = Path.Combine(root, relative.Replace('/', '\\'));
            if (!File.Exists(path)) return null;
            Check((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0,
                "Non sono ammessi collegamenti simbolici ai singoli CAS.");
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.RandomAccess);
        }

        static bool Read(FileStream file, long start, byte[] result, int count)
        {
            if (file == null || start < 0 || start > file.Length - count) return false;
            file.Position = start;
            int n = 0;
            while (n < count)
            {
                int next = file.Read(result, n, count - n);
                if (next == 0) throw new EndOfStreamException();
                n += next;
            }
            return true;
        }

        static bool Equal(byte[] a, byte[] b, int start, int end)
        {
            for (int i = start; i < end; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // A catalog match authorizes only the bytes inside the listed gaps.
        static bool Compatible(Archive arc, Resource item, byte[] original, byte[] candidate)
        {
            int cursor = 0;
            foreach (var gap in arc.Gaps)
            {
                long lo = Math.Max(item.Start, gap.Start), hi = Math.Min(item.Start + item.Size, gap.End);
                if (lo >= hi) continue;
                if (!Equal(original, candidate, cursor, (int)(lo - item.Start))) return false;
                cursor = (int)(hi - item.Start);
            }
            return Equal(original, candidate, cursor, item.Size);
        }

        sealed class Run
        {
            readonly byte[] original, candidate;
            readonly StringBuilder log = new StringBuilder();
            readonly ILookup<string, Tuple<string, long, byte[]>> textures;
            readonly string game, donor, stage;
            int existing, restored, copies, skipped, conflicts;
            long confirmed;

            public Run(string game, string donor, string stage, int bufferSize)
            {
                this.game = game;
                this.donor = donor;
                this.stage = stage;
                original = new byte[bufferSize];
                candidate = new byte[bufferSize];
                textures = TextureRecovery.Items(game).Concat(EbxRecovery.Items(game)).Concat(CrowdRecovery.Items(game)).Concat(ExtraCrowd.Items(game)).Concat(MeshRecovery.Items(game)).Concat(ImageRecovery.Items(game)).Where(t => t != null && t.Item3 != null &&
                    t.Item3.Length > 0 && t.Item3.Length <= bufferSize).ToLookup(t => t.Item1, StringComparer.Ordinal);
            }

            bool Choose(Archive arc, Resource item, FileStream other)
            {
                long from;
                string local = LocalSource(arc, item, out from);
                if (local != null)
                {
                    using (var data = Open(game, local))
                    {
                        if (Read(data, from, candidate, item.Size) && Hash(candidate, item.Size) == item.Expected)
                        {
                            item.Source = local;
                            item.SourceOffset = from;
                            return true;
                        }
                    }
                }
                if (textures.Contains(arc.Path))
                {
                    foreach (var t in textures[arc.Path])
                    {
                        if (t.Item2 != item.Start || t.Item3.Length != item.Size) continue;
                        Buffer.BlockCopy(t.Item3, 0, candidate, 0, item.Size);
                        if (Hash(candidate, item.Size) != item.Expected) continue;
                        item.Source = item.Size>65536?"Immagine locale":item.Size==192?"Metadati texture locali":arc.Path.Contains("package_02/")?"EBX folla locali":"Metadati EBX locali";
                        return true;
                    }
                }
                if (arc.Path == Cas22Repair.Relative)
                {
                    byte[] verified = Cas22Repair.Cached(item.Size, item.Expected);
                    if (verified != null)
                    {
                        Buffer.BlockCopy(verified, 0, candidate, 0, item.Size);
                        item.Source = "Cache CAS 22";
                        return true;
                    }
                }
                if (Read(other, item.Start, candidate, item.Size) && Hash(candidate, item.Size) == item.Expected)
                {
                    item.Source = "Seconda copia";
                    item.SourceOffset = item.Start;
                    return true;
                }
                return false;
            }

            // Write unchanged spans from the original, then compare them byte by byte on a second pass.
            void Unchanged(FileStream input, FileStream copy, long end, bool verify)
            {
                long pos = copy.Position;
                while (pos < end)
                {
                    int n = (int)Math.Min(end - pos, original.Length);
                    Check(Read(input, pos, original, n), "CAS originale troncato.");
                    if (verify)
                        Check(Read(copy, pos, candidate, n) && Equal(original, candidate, 0, n),
                            "La copia presenta differenze fuori dalle risorse recuperate.");
                    else copy.Write(original, 0, n);
                    pos += n;
                }
            }

            void Verify(Archive arc, FileStream input, string path, List<Resource> changes)
            {
                using (var copy = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    Check(copy.Length == input.Length, "Dimensione CAS inattesa dopo la copia.");
                    foreach (var item in changes)
                    {
                        Unchanged(input, copy, item.Start, true);
                        Check(Read(input, item.Start, original, item.Size) &&
                            Read(copy, item.Start, candidate, item.Size) &&
                            Hash(candidate, item.Size) == item.Expected &&
                            Compatible(arc, item, original, candidate), "Verifica finale della risorsa fallita.");
                    }
                    Unchanged(input, copy, input.Length, true);
                }
            }

            public void Process(Archive arc)
            {
                var changes = new List<Resource>();
                using (var source = Open(game, arc.Path))
                using (var other = Open(donor, arc.Path))
                {
                    if (source == null || source.Length < arc.Minimum || (arc.Path == Cas22Repair.Relative && source.Length != Cas22Repair.Length))
                    {
                        skipped += arc.Items.Count;
                        log.AppendLine("CAS assente o troncato, ignorato    " + arc.Path);
                        return;
                    }
                    string dest = Path.Combine(stage, arc.Path.Replace('/', '\\'));
                    FileStream copy = null;
                    try
                    {
                        foreach (var item in arc.Items)
                        {
                            Check(Read(source, item.Start, original, item.Size), "Lettura CAS incompleta.");
                            if (Hash(original, item.Size) == item.Expected) { existing++; continue; }
                            if (!Choose(arc, item, other)) continue;
                            if (!Compatible(arc, item, original, candidate))
                            {
                                conflicts++;
                                log.AppendLine("Differenze fuori area, risorsa ignorata    " + arc.Path + "    " + item.Start);
                                continue;
                            }
                            if (copy == null)
                            {
                                if (new DriveInfo(Path.GetPathRoot(dest)).AvailableFreeSpace < source.Length + 512L*1024*1024)
                                    throw new IOException("Spazio insufficiente per la copia di prova.");
                                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                                copy = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                            }
                            Unchanged(source, copy, item.Start, false);
                            copy.Write(candidate, 0, item.Size);
                            changes.Add(item);
                        }
                        if (copy == null) return;
                        Unchanged(source, copy, source.Length, false);
                        copy.Flush(true);
                    }
                    finally { if (copy != null) copy.Dispose(); }
                    Verify(arc, source, dest, changes);
                    copies++;
                    foreach (var item in changes)
                    {
                        restored++;
                        confirmed += item.Suspect;
                        log.AppendLine(String.Join("\t", new[] { arc.Path, item.Start.ToString(), item.Size.ToString(),
                            item.Suspect.ToString(), item.Expected, item.Source, item.SourceOffset.ToString() }));
                    }
                }
            }

            public string Finish()
            {
                string result = restored + " risorse recuperate    ·    " + copies + " CAS copiati";
                using (var file = new FileStream(Path.Combine(stage, Report), FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var w = new StreamWriter(file, Encoding.UTF8))
                {
                    w.WriteLine("PPSA34063    /    01.003.001    /    Recupero locale");
                    w.WriteLine(result);
                    w.WriteLine("Risorse con impronta controllate    " + (ExpectedHashes - skipped) + " / " + ExpectedHashes);
                    w.WriteLine("Già conformi    " + existing);
                    w.WriteLine("Ancora da verificare fra le risorse con impronta    " + (ExpectedHashes - existing - restored));
                    w.WriteLine("Scartate per differenze esterne alle aree sospette    " + conflicts);
                    w.WriteLine("Byte appena confermati nelle aree sospette    " + confirmed);
                    w.WriteLine("Gli originali restano invariati. Ogni CAS prodotto è una copia integrale con le sole");
                    w.WriteLine("risorse elencate ripristinate. Le altre risorse e i dati senza impronta possono");
                    w.WriteLine("essere ancora incompleti. Il controllo non certifica l'intero archivio.");
                    w.WriteLine();
                    w.WriteLine("CAS\tPosizione\tDimensione\tByte in zona sospetta\tSHA-1\tOrigine\tPosizione origine");
                    w.Write(log.ToString());
                }
                return result;
            }
        }

        public static string Build(string game, string donor, string output, Action<string> progress)
        {
            var files = Index();
            output = Destination(output);
            game = Input(game, output, files);
            if (!String.IsNullOrWhiteSpace(donor))
            {
                donor = Input(donor, output, files);
                Check(!String.Equals(game, donor, StringComparison.OrdinalIgnoreCase),
                    "Scegli una seconda installazione distinta oppure ometti la seconda cartella.");
            }
            else donor = null;

            // Publish by a same-volume rename only once all changed files pass readback.
            string stage = Path.Combine(Path.GetDirectoryName(output), ".rec-" + Guid.NewGuid().ToString("N"));
            Check(CreateDirectory(stage, IntPtr.Zero), "Impossibile creare la cartella temporanea.");
            try
            {
                if (progress != null) progress("Verifica delle risorse locali…");
                var run = new Run(game, donor, stage, files.Max(f => f.Items.Max(r => r.Size)));
                for (int i = 0; i < files.Count; i++)
                {
                    if (progress != null) progress("Verifica CAS    " + (i + 1) + " / " + files.Count);
                    run.Process(files[i]);
                }
                string result = run.Finish();
                Directory.Move(stage, output);
                return result;
            }
            catch (Exception ex)
            {
                throw new IOException("Recupero interrotto. Non usare la cartella temporanea " + stage + ". " + ex.Message, ex);
            }
        }
    }
}
