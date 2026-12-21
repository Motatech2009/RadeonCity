using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading;

namespace RadeonCity
{
    internal static class RuntimeDownload
    {
        internal const long MaxZipBytes = 1024L * 1024 * 1024;
        private const long MaxExtractedBytes = 4L * MaxZipBytes;

        internal static Uri ParseUrl(string value)
        {
            Uri uri;
            if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out uri) ||
                uri.Scheme != Uri.UriSchemeHttps || !String.IsNullOrEmpty(uri.UserInfo))
                throw new InvalidDataException("Informe uma URL HTTPS sem credenciais.");
            return uri;
        }

        internal static string ParseHash(string value)
        {
            string hash = value.Trim();
            if (hash.Length != 64 || !hash.All(Uri.IsHexDigit))
                throw new InvalidDataException("Informe o SHA-256 de 64 caracteres publicado pela fonte do pacote.");
            return hash;
        }

        internal static string Install(Uri url, string expectedHash, string storage, RuntimeVariant variant,
            CancellationToken cancellation, Action<string> report)
        {
            return Stage(storage, variant, cancellation, report, zip => Download(url, zip, cancellation), expectedHash);
        }

        internal static string Import(string archive, string expectedHash, string storage, RuntimeVariant variant,
            CancellationToken cancellation, Action<string> report)
        {
            return Stage(storage, variant, cancellation, report, zip =>
            {
                cancellation.ThrowIfCancellationRequested();
                using (var input = new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (input.Length > MaxZipBytes) throw new InvalidDataException("O pacote excede 1 GiB.");
                    using (var output = new FileStream(zip, FileMode.CreateNew, FileAccess.Write))
                        CopyLimited(input, output, MaxZipBytes, cancellation);
                }
            }, expectedHash);
        }

        internal static string FindInstalled(string storage, RuntimeVariant variant, string packageDirectory)
        {
            if (!Directory.Exists(storage)) return null;
            try
            {
                AssertOrdinaryAncestors(storage);
                var packages = new DirectoryInfo(storage).GetDirectories("runtime-*")
                    .OrderByDescending(package => package.CreationTimeUtc).ThenBy(package => package.Name);
                foreach (var package in packages)
                {
                    Guid id;
                    if (!Guid.TryParseExact(package.Name.Substring("runtime-".Length), "N", out id)) continue;
                    try
                    {
                        return FindCompatibleRoot(package.FullName, variant, CancellationToken.None,
                            packageDirectory, RuntimeCatalog.VersionFor(variant));
                    }
                    catch (InvalidDataException) { }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        internal static string Stage(string storage, RuntimeVariant variant, CancellationToken cancellation,
            Action<string> report, Action<string> writeZip, string expectedHash)
        {
            cancellation.ThrowIfCancellationRequested();
            AssertOrdinaryAncestors(storage);
            Directory.CreateDirectory(storage);
            string id = Guid.NewGuid().ToString("N");
            string stage = Path.Combine(storage, "preparando-" + id);
            string extracted = Path.Combine(stage, "extraido");
            string zip = Path.Combine(stage, "pacote.zip");
            string destination = Path.Combine(storage, "runtime-" + id);
            Directory.CreateDirectory(stage);
            try
            {
                report("Preparando pacote…");
                writeZip(zip);
                report("Verificando SHA-256…");
                VerifyHash(zip, expectedHash, cancellation);
                report("Extraindo e conferindo a versão…");
                Extract(zip, extracted, cancellation);
                string root = FindCompatibleRoot(extracted, variant, cancellation);
                string relative = root.Substring(extracted.Length).TrimStart(Path.DirectorySeparatorChar);
                cancellation.ThrowIfCancellationRequested();
                Directory.Move(extracted, destination);
                return Path.Combine(destination, relative);
            }
            finally
            {
                try
                {
                    AssertOrdinaryAncestors(stage);
                    if (String.Equals(Path.GetDirectoryName(Path.GetFullPath(stage)),
                        Path.GetFullPath(storage).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                        Directory.Delete(stage, true);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static void AssertOrdinaryAncestors(string path)
        {
            for (var item = new DirectoryInfo(Path.GetFullPath(path)); item != null; item = item.Parent)
                if (item.Exists && (item.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("A pasta do instalador passa por um atalho ou ponto de junção.");
        }

        private static void Download(Uri source, string path, CancellationToken cancellation)
        {
            Uri url = ParseUrl(source.AbsoluteUri);
            for (int redirects = 0; redirects < 6; redirects++)
            {
                cancellation.ThrowIfCancellationRequested();
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.AllowAutoRedirect = false;
                request.Timeout = 30000;
                request.ReadWriteTimeout = 30000;
                request.UserAgent = "RadeonCity/" + Installation.Version;
                using (cancellation.Register(request.Abort))
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    int status = (int)response.StatusCode;
                    if (status >= 300 && status < 400)
                    {
                        string location = response.Headers["Location"];
                        Uri redirect;
                        if (String.IsNullOrEmpty(location) || !Uri.TryCreate(url, location, out redirect))
                            throw new IOException("A fonte do pacote retornou um redirecionamento inválido.");
                        url = ParseUrl(redirect.AbsoluteUri);
                        continue;
                    }
                    if (response.StatusCode != HttpStatusCode.OK)
                        throw new IOException("A fonte do pacote retornou um status HTTP inesperado.");
                    if (response.ContentLength > MaxZipBytes)
                        throw new IOException("O pacote excede 1 GiB.");
                    using (var input = response.GetResponseStream())
                    using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                        CopyLimited(input, output, MaxZipBytes, cancellation);
                    return;
                }
            }
            throw new IOException("A fonte do pacote retornou redirecionamentos demais.");
        }

        private static void VerifyHash(string file, string expected, CancellationToken cancellation)
        {
            using (var input = File.OpenRead(file))
            using (var sha = SHA256.Create())
            {
                var buffer = new byte[65536];
                int length;
                while ((length = input.Read(buffer, 0, buffer.Length)) != 0)
                {
                    cancellation.ThrowIfCancellationRequested();
                    sha.TransformBlock(buffer, 0, length, buffer, 0);
                }
                sha.TransformFinalBlock(buffer, 0, 0);
                string hash = BitConverter.ToString(sha.Hash).Replace("-", "");
                if (!String.Equals(hash, expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("SHA-256 diferente do informado. Confira o pacote e a fonte.");
            }
        }

        internal static void Extract(string zip, string root, CancellationToken cancellation)
        {
            Directory.CreateDirectory(root);
            long remaining = MaxExtractedBytes;
            using (var input = File.OpenRead(zip))
            using (var archive = new ZipArchive(input, ZipArchiveMode.Read))
            {
                if (archive.Entries.Count > 25000) throw new InvalidDataException("O ZIP contém arquivos demais.");
                foreach (var entry in archive.Entries)
                {
                    cancellation.ThrowIfCancellationRequested();
                    string name = entry.FullName.Replace('\\', '/');
                    bool directory = name.EndsWith("/", StringComparison.Ordinal);
                    string target = root;
                    string path = directory ? name.Substring(0, name.Length - 1) : name;
                    foreach (string part in path.Split('/'))
                    {
                        ValidateSegment(part);
                        target = Path.Combine(target, part);
                    }
                    if (directory)
                    {
                        if (entry.Length != 0) throw new InvalidDataException("Diretório ZIP contém dados inválidos.");
                        Directory.CreateDirectory(target);
                        continue;
                    }
                    if (entry.Length > remaining) throw new InvalidDataException("O ZIP extraído excede 4 GiB.");
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    using (var entryStream = entry.Open())
                    using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write))
                    {
                        long length = CopyLimited(entryStream, output, entry.Length, cancellation);
                        if (length != entry.Length) throw new InvalidDataException("Uma entrada ZIP foi truncada.");
                        remaining -= length;
                    }
                }
            }
        }

        private static void ValidateSegment(string part)
        {
            if (part.Length == 0 || part.EndsWith(".") || part.EndsWith(" ") ||
                part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InvalidDataException("O ZIP contém um caminho inválido.");
            string stem = part.Split('.')[0].TrimEnd().ToUpperInvariant();
            if (stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL" ||
                stem == "CONIN$" || stem == "CONOUT$" ||
                stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) &&
                "0123456789¹²³".Contains(stem[3]))
                throw new InvalidDataException("O ZIP contém um nome reservado do Windows.");
        }

        private static long CopyLimited(Stream input, Stream output, long limit, CancellationToken cancellation)
        {
            var buffer = new byte[65536];
            long total = 0;
            int count;
            while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
            {
                cancellation.ThrowIfCancellationRequested();
                total += count;
                if (total > limit) throw new InvalidDataException("O pacote excede o tamanho permitido.");
                output.Write(buffer, 0, count);
            }
            return total;
        }

        private static IEnumerable<string> RuntimeRoots(DirectoryInfo root, CancellationToken cancellation)
        {
            var pending = new Stack<DirectoryInfo>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                cancellation.ThrowIfCancellationRequested();
                var folder = pending.Pop();
                if ((folder.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                var runtime = new FileInfo(Path.Combine(folder.FullName, Installation.RuntimeFile));
                if (runtime.Exists && (runtime.Attributes & FileAttributes.ReparsePoint) == 0)
                    yield return folder.FullName;
                foreach (var child in folder.EnumerateDirectories()) pending.Push(child);
            }
        }

        private static string FindCompatibleRoot(string extracted, RuntimeVariant variant, CancellationToken cancellation,
            string packageDirectory = null, string requiredVersion = null)
        {
            string match = null;
            string firstError = null;
            foreach (string directory in RuntimeRoots(new DirectoryInfo(extracted), cancellation))
            {
                string error = LaunchPlan.ValidateSherex(directory, variant, true, packageDirectory, requiredVersion);
                if (error != null)
                {
                    if (firstError == null) firstError = error;
                    continue;
                }
                if (match != null) throw new InvalidDataException("O ZIP contém mais de uma instalação compatível.");
                match = directory;
            }
            if (match == null)
                throw new InvalidDataException(firstError ?? "O ZIP não contém uma pasta de runtime Sherex AMD.");
            return match;
        }
    }
}
