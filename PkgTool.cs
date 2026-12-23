using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;

namespace Rink
{
    // One pinned upstream Windows release. No discovery, updater or process launch here.
    public static class PkgTool
    {
        const string Folder = "pkg-to-anyps5-v0.2.5";
        const string Bundle = Folder + "-windows-x86_64";
        const string ZipName = Bundle + ".zip";
        const string Url = "https://github.com/awake-devel/pkg-to-anyps5/releases/download/v0.2.5/" + ZipName;
        const int ZipSize = 300883;
        const string ZipHash = "af7e551e646c5430438b2a7f979d02484a537b2a1c30fd2fa9065cd6d07ba9b3";

        sealed class Part
        {
            public readonly string Name, Hash;
            public readonly int Size;
            public Part(string name, int size, string hash) { Name = name; Size = size; Hash = hash; }
        }

        static readonly Part[] Parts = {
            new Part("pkg-to-anyps5.exe", 642048, "6600ce3bab417066063e555dc96463ba1c133bba5a27e20ed5481ee7a7f0775d"),
            new Part("LICENSE", 35823, "230184f60bae2feaf244f10a8bac053c8ff33a183bcc365b4d8b876d2b7f4809"),
            new Part("README.md", 10754, "ac5c569d761a4d51af8cfac45656eb85b5af84b9d4e81a54b9e1dc166233f274")
        };

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateDirectory(string path, IntPtr security);

        static void Require(bool ok, string error)
        {
            if (!ok) throw new InvalidDataException(error);
        }

        // Unlike File.Exists, do not treat a denied or malformed path as absent.
        static bool Present(string path, bool directory)
        {
            FileAttributes attr;
            try { attr = File.GetAttributes(path); }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
            Require((attr & FileAttributes.ReparsePoint) == 0,
                "La cartella degli strumenti non ammette collegamenti o giunzioni.");
            Require(((attr & FileAttributes.Directory) != 0) == directory,
                "File o cartella inattesi nella cache del lettore PKG.");
            return true;
        }

        static string SafeRoot(string root, bool create)
        {
            Require(!String.IsNullOrWhiteSpace(root) && root.Length >= 4 &&
                root[1] == ':' && (root[2] == '\\' || root[2] == '/') && root.IndexOf(':', 2) < 0,
                "Scegli una cartella locale per il lettore PKG.");
            string full = Path.GetFullPath(root).TrimEnd('\\');
            Require(full.Length > 3, "Usa una sottocartella per gli strumenti.");
            var drive = new DriveInfo(Path.GetPathRoot(full));
            Require(drive.DriveType == DriveType.Fixed || drive.DriveType == DriveType.Removable ||
                drive.DriveType == DriveType.Ram, "La cache degli strumenti richiede un disco locale.");
            string path = drive.RootDirectory.FullName;
            foreach (string part in full.Substring(3).Split('\\'))
            {
                path = Path.Combine(path, part);
                if (Present(path, true)) continue;
                if (create) CreateDirectory(path, IntPtr.Zero);
                Require(Present(path, true), "Cartella degli strumenti non disponibile.");
            }
            return path;
        }

        // All reads are capped, including chunked HTTP responses and decompressed entries.
        static byte[] ReadVerified(Stream input, int size, string expected, string name, CancellationToken cancel)
        {
            var bytes = new byte[size];
            int pos = 0;
            while (pos < size)
            {
                cancel.ThrowIfCancellationRequested();
                int n = input.Read(bytes, pos, Math.Min(size - pos, 32768));
                Require(n != 0, "File incompleto    " + name);
                pos += n;
            }
            cancel.ThrowIfCancellationRequested();
            Require(input.ReadByte() == -1, "Dimensione eccessiva    " + name);
            using (var sha = SHA256.Create())
                Require(String.Equals(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""),
                    expected, StringComparison.OrdinalIgnoreCase), "Impronta SHA-256 diversa da quella ufficiale    " + name);
            return bytes;
        }

        static byte[] ReadLocal(string path, int size, string hash, CancellationToken cancel)
        {
            string name = Path.GetFileName(path);
            Require(Present(path, false), "File assente nella cache    " + name);
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Require(file.Length == size, "Dimensione inattesa    " + name);
                return ReadVerified(file, size, hash, name, cancel);
            }
        }

        static string Validate(string dir, CancellationToken cancel)
        {
            SafeRoot(dir, false);
            Require(Directory.GetFileSystemEntries(dir).Length == Parts.Length,
                "Cache del lettore PKG incompleta o con elementi inattesi. Scegli una nuova cartella.");
            foreach (var part in Parts) ReadLocal(Path.Combine(dir, part.Name), part.Size, part.Hash, cancel);
            return Path.Combine(dir, Parts[0].Name);
        }

        static bool Allowed(Uri u)
        {
            if (!u.IsAbsoluteUri || u.Scheme != Uri.UriSchemeHttps || !u.IsDefaultPort || u.UserInfo.Length != 0) return false;
            string host = u.IdnHost.ToLowerInvariant();
            return host == "github.com" || host == "release-assets.githubusercontent.com" ||
                host == "objects.githubusercontent.com" || host == "github-releases.githubusercontent.com";
        }

        static readonly object DownloadGate = new object();
        static byte[] Download(CancellationToken cancel)
        {
            // .NET Framework exposes TLS policy on ServicePointManager rather than per request.
            lock (DownloadGate)
            {
                cancel.ThrowIfCancellationRequested();
                var previous = ServicePointManager.SecurityProtocol;
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                try { return Fetch(cancel); }
                finally
                {
                    if (ServicePointManager.SecurityProtocol == SecurityProtocolType.Tls12)
                        ServicePointManager.SecurityProtocol = previous;
                }
            }
        }

        static byte[] Fetch(CancellationToken cancel)
        {
            var uri = new Uri(Url);
            for (int step = 0; step < 5; step++)
            {
                cancel.ThrowIfCancellationRequested();
                Require(Allowed(uri), "Reindirizzamento non autorizzato per il lettore PKG.");
                var req = (HttpWebRequest)WebRequest.Create(uri);
                req.UserAgent = "PuckLabs/1.0";
                req.AllowAutoRedirect = false;
                req.Timeout = req.ReadWriteTimeout = 30000;
                req.AutomaticDecompression = DecompressionMethods.None;
                using (cancel.Register(req.Abort))
                {
                    cancel.ThrowIfCancellationRequested();
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    {
                        int code = (int)resp.StatusCode;
                        if (code == 301 || code == 302 || code == 303 || code == 307 || code == 308)
                        {
                            Uri next;
                            Require(Uri.TryCreate(uri, resp.Headers["Location"], out next) && Allowed(next),
                                "Destinazione di download del lettore PKG non riconosciuta.");
                            uri = next;
                            continue;
                        }
                        Require(code == 200 && (resp.ContentLength == -1 || resp.ContentLength == ZipSize),
                            "La risposta di GitHub non corrisponde al pacchetto ufficiale.");
                        using (var stream = resp.GetResponseStream())
                            return ReadVerified(stream, ZipSize, ZipHash, ZipName, cancel);
                    }
                }
            }
            throw new IOException("Troppi reindirizzamenti durante il download del lettore PKG.");
        }

        static byte[][] Unpack(byte[] zip, CancellationToken cancel)
        {
            var files = new byte[Parts.Length][];
            using (var data = new MemoryStream(zip, false))
            using (var archive = new ZipArchive(data, ZipArchiveMode.Read))
            {
                Require(archive.Entries.Count == Parts.Length + 1 && archive.GetEntry(Bundle + "/") != null,
                    "Struttura dello ZIP del lettore PKG inattesa.");
                for (int i = 0; i < Parts.Length; i++)
                {
                    var p = Parts[i];
                    var entry = archive.GetEntry(Bundle + "/" + p.Name);
                    Require(entry != null && entry.Length == p.Size, "Voce ZIP mancante o incompleta    " + p.Name);
                    using (var input = entry.Open())
                        files[i] = ReadVerified(input, p.Size, p.Hash, p.Name, cancel);
                }
            }
            return files;
        }

        static string Install(string root, string dest, byte[][] files, CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            SafeRoot(root, false);
            var stage = Path.Combine(root, ".pkg-" + Guid.NewGuid().ToString("N"));
            Require(CreateDirectory(stage, IntPtr.Zero), "Impossibile creare la cartella temporanea del lettore PKG.");
            int created = 0;
            bool promoted = false;
            try
            {
                for (int i = 0; i < Parts.Length; i++)
                {
                    cancel.ThrowIfCancellationRequested();
                    SafeRoot(stage, false);
                    using (var output = new FileStream(Path.Combine(stage, Parts[i].Name),
                        FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        created++;
                        output.Write(files[i], 0, files[i].Length);
                        output.Flush(true);
                    }
                }
                Validate(stage, cancel);
                cancel.ThrowIfCancellationRequested();
                if (!Present(dest, true))
                {
                    Directory.Move(stage, dest);
                    promoted = true;
                }
                return Validate(dest, cancel);
            }
            finally
            {
                // Remove only files created by this invocation. Never traverse unexpected children.
                if (!promoted)
                {
                    try
                    {
                        SafeRoot(stage, false);
                        for (int i = 0; i < created; i++)
                        {
                            string path = Path.Combine(stage, Parts[i].Name);
                            if (Present(path, false)) File.Delete(path);
                        }
                        Directory.Delete(stage, false);
                    }
                    catch (IOException) { }
                    catch (InvalidDataException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        public static string Ensure(string root, bool online, Action<string> progress, CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            root = SafeRoot(root, true);
            string dest = Path.Combine(root, Folder);
            string local = Path.Combine(root, ZipName);
            if (progress != null) progress("Verifica del lettore PKG 0.2.5…");
            cancel.ThrowIfCancellationRequested();
            if (Present(dest, true)) return Validate(dest, cancel);
            byte[] zip;
            if (Present(local, false))
            {
                if (progress != null) progress("Verifica dello ZIP locale del lettore PKG…");
                zip = ReadLocal(local, ZipSize, ZipHash, cancel);
            }
            else
            {
                if (!online) throw new FileNotFoundException(
                    "Per l'installazione offline inserisci lo ZIP ufficiale in " + local, local);
                if (progress != null) progress("Download del lettore PKG 0.2.5 da GitHub…");
                try { zip = Download(cancel); }
                catch (WebException e)
                {
                    cancel.ThrowIfCancellationRequested();
                    throw new IOException("Download del lettore PKG non riuscito. Riprova o usa lo ZIP ufficiale locale.", e);
                }
                catch (IOException) { cancel.ThrowIfCancellationRequested(); throw; }
                catch (ObjectDisposedException) { cancel.ThrowIfCancellationRequested(); throw; }
            }
            if (progress != null) progress("Controllo SHA-256 del programma, della licenza e della guida…");
            return Install(root, dest, Unpack(zip, cancel), cancel);
        }
    }
}
