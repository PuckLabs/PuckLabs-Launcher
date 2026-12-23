using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace Rink
{
    // NTFS only. CAS files are shared; do not edit the composed copy in place.
    public static class Playable
    {
        const string Report = "Riepilogo.txt";
        static readonly StringComparer CI = StringComparer.OrdinalIgnoreCase;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateHardLink(string link, string target, IntPtr security);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateDirectory(string path, IntPtr security);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetLongPathName(string path, StringBuilder full, uint length);
        [StructLayout(LayoutKind.Sequential)]
        struct Info
        {
            public uint Attributes, CreatedLo, CreatedHi, AccessLo, AccessHi, WrittenLo, WrittenHi;
            public uint Volume, LengthHi, LengthLo, Links, IndexHi, IndexLo;
        }
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle h, out Info i);

        static void Need(bool ok, string issue)
        {
            if (!ok) throw new InvalidDataException(issue);
        }

        static string Root(string raw)
        {
            Need(!String.IsNullOrWhiteSpace(raw) && Regex.IsMatch(raw, @"\A[A-Za-z]:[\\/]") &&
                raw.IndexOf(':', 2) < 0, "Scegli una cartella locale assoluta.");
            string path = Path.GetFullPath(raw).TrimEnd('\\');
            Need(path.Length > 3, "Non usare la radice del disco.");
            var d = new DriveInfo(Path.GetPathRoot(path));
            Need((d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable) &&
                d.DriveFormat == "NTFS", "Serve un disco NTFS locale.");
            string cursor = d.RootDirectory.FullName;
            foreach (string part in path.Substring(3).Split('\\'))
            {
                cursor = Path.Combine(cursor, part);
                Need((File.GetAttributes(cursor) & (FileAttributes.Directory | FileAttributes.ReparsePoint))
                    == FileAttributes.Directory, "Cartella assente, collegata o non valida.");
            }
            var buf = new StringBuilder(1024);
            uint n = GetLongPathName(path, buf, (uint)buf.Capacity);
            Need(n > 0 && n < buf.Capacity, "Impossibile risolvere la cartella.");
            return buf.ToString().TrimEnd('\\');
        }

        sealed class Tree
        {
            internal readonly HashSet<string> Files = new HashSet<string>(CI);
            internal readonly HashSet<string> Dirs = new HashSet<string>(CI);
            public Tree(string root)
            {
                var folders = new Stack<string>();
                folders.Push(root);
                while (folders.Count != 0)
                {
                    var current = folders.Pop();
                    foreach (var item in new DirectoryInfo(current).EnumerateFileSystemInfos())
                    {
                        Need((item.Attributes & FileAttributes.ReparsePoint) == 0 &&
                            item.Name == item.Name.TrimEnd('.', ' ') && !item.Name.Contains(":") &&
                            item.FullName.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase),
                            "Collegamento o percorso anomalo nella cartella.");
                        string rel = item.FullName.Substring(root.Length + 1).Replace('\\', '/');
                        if ((item.Attributes & FileAttributes.Directory) != 0)
                        {
                            Need(Dirs.Add(rel), "Cartella duplicata.");
                            folders.Push(item.FullName);
                        }
                        else Need(Files.Add(rel), "File duplicato.");
                        Need(Dirs.Count + Files.Count <= 10000, "Cartella troppo estesa per il gioco supportato.");
                    }
                }
            }
        }

        sealed class Change
        {
            public long Start, End;
        }

        // Match every reported change against the embedded index, never trust paths from a report.
        static Dictionary<string, List<Change>> Changes(string overlay, Tree patch, HashSet<string> keys)
        {
            var ret = new Dictionary<string, List<Change>>(CI);
            var sep = new[] { '\r', '\n' };
            var indexed = new HashSet<string>(Core.Resource("cas-map.tsv").Split(sep, StringSplitOptions.RemoveEmptyEntries)
                .Where(x => !x.EndsWith("\t-", StringComparison.Ordinal)), StringComparer.Ordinal);
            string report = Path.Combine(overlay, Report);
            Need(patch.Files.Contains(Report) && new FileInfo(report).Length <= 1024 * 1024, "Riepilogo mancante o eccessivo.");
            var lines = File.ReadAllLines(report);
            Need(lines.Length > 0 && lines[0].StartsWith("PPSA34063    /    01.003.001", StringComparison.Ordinal),
                "Riepilogo di recupero non riconosciuto.");
            foreach (string line in lines.Where(s => s.StartsWith("Patch/", StringComparison.Ordinal)))
            {
                var r = line.Split('\t');
                Need(r.Length == 7 && indexed.Contains(String.Join("\t", r.Take(5))) &&
                    keys.Add(r[0] + "|" + r[1]), "Risorsa inattesa o duplicata nel riepilogo.");
                List<Change> list;
                if (!ret.TryGetValue(r[0], out list)) ret.Add(r[0], list = new List<Change>());
                long start = Int64.Parse(r[1]);
                list.Add(new Change { Start = start, End = checked(start + Int64.Parse(r[2])) });
            }
            Need(patch.Files.SetEquals(ret.Keys.Concat(new[] { Report })) &&
                patch.Dirs.All(d => ret.Keys.Any(k => k.StartsWith(d + "/", StringComparison.OrdinalIgnoreCase))),
                "Nel recupero sono presenti file o cartelle inattesi, oppure manca un CAS.");
            return ret;
        }

        // Compare everything outside the intersection of claimed resources and known gaps.
        static void Compare(string path, string replacement, string rel, List<Change> changed)
        {
            var ranges = Core.Resource("ranges.txt").Split(new[] {'\n','\r'}, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Split('|')).Where(x => x[0] == rel)
                .Select(x => new Change { Start = Int64.Parse(x[1]), End = Int64.Parse(x[2]) }).ToArray();
            var allowed = changed.SelectMany(t => ranges.Select(g => new Change {
                Start = Math.Max(t.Start, g.Start), End = Math.Min(t.End, g.End) }))
                .Where(x => x.Start < x.End).OrderBy(x => x.Start).ToList();
            using (var a = File.OpenRead(path))
            using (var b = File.OpenRead(replacement))
            {
                Need(allowed.Count > 0 && a.Length == b.Length, "Dimensioni CAS non valide.");
                allowed.Add(new Change { Start = a.Length, End = a.Length });
                var x = new byte[262144];
                var y = new byte[x.Length];
                foreach (var gap in allowed)
                {
                    Need(gap.Start >= a.Position && gap.End <= a.Length, "Intervalli CAS non validi.");
                    while (a.Position < gap.Start)
                    {
                        int n = (int)Math.Min(x.Length, gap.Start - a.Position);
                        Need(a.Read(x, 0, n) == n && b.Read(y, 0, n) == n, "Lettura CAS incompleta.");
                        for (int i = 0; i < n; i++)
                            if (x[i] != y[i]) throw new InvalidDataException("Modifica esterna alle zone verificate in " + rel);
                    }
                    a.Position = b.Position = gap.End;
                }
            }
        }

        static void Link(string source, string dest)
        {
            if (!CreateHardLink(dest, source, IntPtr.Zero))
                throw new IOException("Collegamento NTFS non riuscito, codice " + Marshal.GetLastWin32Error());
            using (var a = File.OpenRead(source))
            using (var b = File.OpenRead(dest))
            {
                Info p, q;
                Need(GetFileInformationByHandle(a.SafeFileHandle, out p) && GetFileInformationByHandle(b.SafeFileHandle, out q)
                    && p.Volume == q.Volume && p.IndexHi == q.IndexHi && p.IndexLo == q.IndexLo && q.Links >= 2,
                    "Impossibile verificare il collegamento al CAS.");
            }
        }

        static void Copy(string source, string dest)
        {
            using (var a = File.OpenRead(source))
            using (var hash = SHA256.Create())
            {
                using (var b = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None)) a.CopyTo(b);
                a.Position = 0;
                using (var b = File.OpenRead(dest))
                    Need(a.Length == b.Length && hash.ComputeHash(a).SequenceEqual(hash.ComputeHash(b)),
                        "Controllo della copia non riuscito.");
            }
        }

        public static string Compose(string original, string overlay, Action<string> progress, bool arena=false)
        {
            original = Root(original);
            overlay = Root(overlay);
            Need(!(overlay + "\\").StartsWith(original + "\\", StringComparison.OrdinalIgnoreCase) &&
                !(original + "\\").StartsWith(overlay + "\\", StringComparison.OrdinalIgnoreCase) &&
                CI.Equals(Path.GetPathRoot(original), Path.GetPathRoot(overlay)),
                "Usa due cartelle separate sullo stesso volume NTFS.");
            var final = Path.Combine(overlay, "Gioco");
            Need(!Directory.Exists(final) && !File.Exists(final), "La cartella Gioco esiste già.");
            var patch = new Tree(overlay);
            if (arena) Need(Arena35.Recognized(original), "CAS 35 non riconosciuto. Ripeti la verifica.");
            if (!arena && patch.Files.SetEquals(new[] { Report }) && patch.Dirs.Count == 0)
                return "Nessun CAS recuperato da applicare. Nessuna copia creata.";
            var keys = new HashSet<string>(CI);
            var changes = Changes(overlay, patch, keys);
            var tree = new Tree(original);
            if (arena) Need(tree.Files.Contains(Arena35.Relative) && !changes.ContainsKey(Arena35.Relative),
                "CAS 35 non riconosciuto. Ripeti la verifica.");
            Need(Core.ValidGame(original) && changes.Keys.All(tree.Files.Contains), "Copia di partenza non compatibile.");
            long ordinary = 0;
            foreach (var f in tree.Files)
            {
                if (f.EndsWith(".cas", StringComparison.OrdinalIgnoreCase)) continue;
                long length = new FileInfo(Path.Combine(original, f)).Length;
                ordinary = checked(ordinary + length);
                Need(length <= 536870912 && ordinary <= 2147483648L, "File fuori formato nella cartella di partenza.");
            }
            long remaining = tree.Files.Where(f=>f.EndsWith("nhl_installpackage_05/cas_06.cas",StringComparison.OrdinalIgnoreCase)||
                f.EndsWith("nhl_installpackage_05/cas_35.cas",StringComparison.OrdinalIgnoreCase))
                .Where(f=>!changes.ContainsKey(f)).Sum(f=>new FileInfo(Path.Combine(original,f)).Length);
            Need(new DriveInfo(Path.GetPathRoot(overlay)).AvailableFreeSpace>=ordinary+remaining+512L*1024*1024,
                "Spazio insufficiente per la copia di prova.");
            if (progress != null) progress("Verifica della copia di partenza…");
            var before = ArchiveReport.Scan(original, null);
            Need(before.Complete && !keys.Any(before.Confirmed.ContainsKey), "Copia originale incompleta o già aggiornata.");
            foreach (var pair in changes)
                Compare(Path.Combine(original, pair.Key), Path.Combine(overlay, pair.Key), pair.Key, pair.Value);
            if (progress != null) progress("Creazione della copia separata…");
            string stage = Path.Combine(overlay, ".prova-" + Guid.NewGuid().ToString("N"));
            Need(CreateDirectory(stage, IntPtr.Zero), "Creazione cartella temporanea non riuscita.");
            try
            {
                foreach (string d in tree.Dirs.OrderBy(x => x.Length))
                    Need(CreateDirectory(Path.Combine(stage, d.Replace('/', '\\')), IntPtr.Zero), "Cartella di prova non creata.");
                foreach (string f in tree.Files)
                {
                    string rel = f.Replace('/', '\\');
                    string source = Path.Combine(changes.ContainsKey(f) ? overlay : original, rel);
                    string target = Path.Combine(stage, rel);
                    bool legacyPrivate=f.EndsWith("nhl_installpackage_05/cas_06.cas",StringComparison.OrdinalIgnoreCase)||f.EndsWith("nhl_installpackage_05/cas_35.cas",StringComparison.OrdinalIgnoreCase);
                    if (arena && CI.Equals(f,Arena35.Relative)) Arena35.CopyToStage(source,target);
                    else if (f.EndsWith(".cas", StringComparison.OrdinalIgnoreCase)&&(!legacyPrivate||changes.ContainsKey(f))) Link(source, target);
                    else Copy(source, target);
                }
                var assembled = new Tree(stage);
                Need(assembled.Files.SetEquals(tree.Files) && assembled.Dirs.SetEquals(tree.Dirs) &&
                    Core.ValidGame(stage), "La copia di prova non corrisponde al gioco atteso.");
                if (progress != null) progress("Verifica finale dei CAS…");
                var after = ArchiveReport.Scan(stage, null);
                // The five reconstructed headers have no catalog digest. Their bytes never
                // count as recovered. Only the exact validated pair may leave totals unchanged.
                if (arena) Need(Core.Hash(Path.Combine(stage,Arena35.Relative))==Arena35.Compatible &&
                    Core.Hash(Path.Combine(original,Arena35.Relative))==Arena35.Original,"CAS 35 non riconosciuto. Ripeti la verifica.");
                Need(after.Complete && (after.Pending < before.Pending || (arena && keys.Count==0 && after.Pending==before.Pending)) && after.BoundaryBytes >= before.BoundaryBytes &&
                    after.Matches == before.Matches + keys.Count && keys.All(after.Confirmed.ContainsKey) &&
                    before.Confirmed.All(p => after.Confirmed.ContainsKey(p.Key) && after.Confirmed[p.Key] == p.Value) &&
                    before.Pending - after.Pending == keys.Sum(k => after.Confirmed[k]),
                    "Non tutte le risorse sono confermate oppure una verifica precedente è peggiorata.");
                Directory.Move(stage, final);
                return final;
            }
            catch (Exception e)
            {
                throw new IOException("Composizione interrotta. Non usare la cartella temporanea " + stage + ". " + e.Message, e);
            }
        }
    }
}