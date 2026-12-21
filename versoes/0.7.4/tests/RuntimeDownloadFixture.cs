using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading;

namespace RadeonCity
{
    internal static class RuntimeDownloadFixture
    {
        private static void Add(ZipArchive zip, string name, string value)
        {
            using (var entry = new StreamWriter(zip.CreateEntry(name).Open())) entry.Write(value);
        }

        private static string Hash(string path)
        {
            using (var input = File.OpenRead(path))
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "");
        }

        private static void MustFail<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new Exception("Expected failure: " + typeof(T).Name);
        }

        public static void Main(string[] args)
        {
            string root = args[0];
            string valid = Path.Combine(root, "valid.zip");
            using (var file = File.Create(valid))
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
            {
                Add(zip, "wrapper/vodka.exe", "VODKA-BUILD-ID:sherex-amd-2.4.28;");
                Add(zip, "wrapper/D3D12/D3D12Core.dll", "test");
                Add(zip, "wrapper/shader-replace-amd-wide/test.txt", "test");
            }
            Action<string> stageCopy = path => File.Copy(valid, path);
            string installed = RuntimeDownload.Stage(root, RuntimeVariant.Official, CancellationToken.None, _ => { }, stageCopy, Hash(valid));
            if (!File.Exists(Path.Combine(installed, "vodka.exe")) || Path.GetFileName(installed) != "wrapper")
                throw new Exception("Compatible nested runtime not selected.");
            MustFail<InvalidDataException>(() => RuntimeDownload.Stage(root, RuntimeVariant.Official, CancellationToken.None,
                _ => { }, stageCopy, new String('0', 64)));
            MustFail<InvalidDataException>(() => RuntimeDownload.ParseUrl("http://example.test/runtime.zip"));
            MustFail<InvalidDataException>(() => RuntimeDownload.ParseUrl("https://user@example.test/runtime.zip"));
            MustFail<InvalidDataException>(() => RuntimeDownload.ParseHash("x"));
            foreach (string badName in new[] { "../fora.txt", "C:/fora.txt", "/fora.txt", "COM1.txt", "test./x.txt", "sdk/a.txt:stream" })
            {
                string invalid = Path.Combine(root, Guid.NewGuid().ToString("N") + ".zip");
                using (var file = File.Create(invalid))
                using (var zip = new ZipArchive(file, ZipArchiveMode.Create)) Add(zip, badName, "bad");
                MustFail<InvalidDataException>(() => RuntimeDownload.Stage(root, RuntimeVariant.Official, CancellationToken.None,
                    _ => { }, path => File.Copy(invalid, path), Hash(invalid)));
            }
            using (var source = new CancellationTokenSource())
                MustFail<OperationCanceledException>(() => RuntimeDownload.Stage(root, RuntimeVariant.Official, source.Token,
                    _ => { }, path => { File.Copy(valid, path); source.Cancel(); }, Hash(valid)));
            if (Directory.GetDirectories(root, "runtime-*").Length != 1 ||
                Directory.GetDirectories(root, "preparando-*").Length != 0)
                throw new Exception("Unsuccessful operations must leave the previous runtime and clear staging.");
            Console.WriteLine("Fixture validada: instalação aninhada, SHA divergente, HTTP/credenciais, caminhos maliciosos e cancelamento.");
        }
    }
}
