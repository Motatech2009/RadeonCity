using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;

namespace RadeonCity
{
    internal static class SaveTransfer
    {
        internal sealed class Entry
        {
            internal string Relative;
            internal bool Directory;
            internal long Length;
            internal DateTime Modified;
        }

        internal sealed class Plan
        {
            internal string Source;
            internal string Parent;
            internal string Destination;
            internal bool Conflict;
            internal Entry[] Entries;
            internal int FileCount { get { return Entries.Count(x => !x.Directory); } }
            internal long Bytes { get { return Entries.Where(x => !x.Directory).Sum(x => x.Length); } }
        }

        internal static string FindTitleDirectory(string data, string game)
        {
            if (String.IsNullOrWhiteSpace(game) || String.IsNullOrWhiteSpace(data)) return null;
            try
            {
                string path = Path.Combine(game, "MicrosoftGame.config");
                if (!File.Exists(path)) return null;
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 1024 * 1024 };
                var manifest = new XmlDocument { XmlResolver = null };
                using (var reader = XmlReader.Create(path, settings)) manifest.Load(reader);
                var node = manifest.SelectSingleNode("/Game/TitleId");
                uint title;
                return node != null && UInt32.TryParse(node.InnerText.Trim(), NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out title) && title != 0
                    ? Path.Combine(data, title.ToString("X8", CultureInfo.InvariantCulture)) : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
            catch (XmlException) { return null; }
            catch (NotSupportedException) { return null; }
        }

        internal static Plan Prepare(string source, string parent, bool import)
        {
            source = ExistingDirectory(source);
            parent = ExistingDirectory(parent);
            if (Same(source, parent) || IsUnder(parent, source))
                throw new IOException("Escolha um destino fora da pasta de saves selecionada.");

            var entries = Inventory(source);
            if (!entries.Any(x => !x.Directory))
                throw new IOException("A pasta selecionada não contém arquivos para copiar.");

            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string active = Path.Combine(parent, "saves");
            bool conflict = import && Exists(active);
            string name = import && !conflict ? "saves" :
                (import ? "saves-import-" : "RadeonCity-save-") + stamp + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string destination = Path.Combine(parent, name);
            if (Same(destination, source) || IsUnder(source, destination))
                throw new IOException("A origem e o destino dos saves se sobrepõem.");

            return new Plan {
                Source = source, Parent = parent, Destination = destination, Conflict = conflict, Entries = entries
            };
        }

        internal static void Copy(Plan plan)
        {
            ExistingDirectory(plan.Source);
            ExistingDirectory(plan.Parent);
            if (Exists(plan.Destination)) throw new IOException("O destino foi criado após a revisão. Revise novamente.");
            string stage = Path.Combine(plan.Parent, ".radeoncity-save-" + Guid.NewGuid().ToString("N"));
            if (Exists(stage)) throw new IOException("Não foi possível reservar a pasta temporária.");
            Directory.CreateDirectory(stage);
            try
            {
                foreach (var entry in plan.Entries)
                {
                    string source = Path.Combine(plan.Source, entry.Relative);
                    string target = Path.Combine(stage, entry.Relative);
                    if (entry.Directory)
                    {
                        ExistingDirectory(source);
                        ExistingDirectory(Path.GetDirectoryName(target));
                        Directory.CreateDirectory(target);
                    }
                    else
                    {
                        CheckFile(source, entry);
                        ExistingDirectory(Path.GetDirectoryName(target));
                        using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
                        using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            input.CopyTo(output);
                            if (output.Length != entry.Length) throw Changed();
                        }
                        File.SetLastWriteTimeUtc(target, entry.Modified);
                    }
                }

                var latest = Inventory(plan.Source);
                if (latest.Length != plan.Entries.Length || latest.Where((entry, index) =>
                    !SameEntry(entry, plan.Entries[index])).Any()) throw Changed();

                ExistingDirectory(plan.Parent);
                ExistingDirectory(stage);
                Directory.Move(stage, plan.Destination);
            }
            finally
            {
                if (Directory.Exists(stage)) TryCleanStage(stage, plan.Parent);
            }
        }

        internal static string Activate(Plan imported)
        {
            if (!imported.Conflict) throw new ArgumentException("A importação já aponta para a pasta ativa.");
            ExistingDirectory(imported.Parent);
            ExistingDirectory(imported.Destination);
            string active = Path.Combine(imported.Parent, "saves");
            ExistingDirectory(active);
            string backup = Path.Combine(imported.Parent, "saves-backup-" +
                DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));

            Directory.Move(active, backup);
            try
            {
                Directory.Move(imported.Destination, active);
                return backup;
            }
            catch (Exception activateError)
            {
                if (!(activateError is IOException) && !(activateError is UnauthorizedAccessException)) throw;
                try
                {
                    Directory.Move(backup, active);
                }
                catch (Exception restoreError)
                {
                    if (!(restoreError is IOException) && !(restoreError is UnauthorizedAccessException)) throw;
                    throw new IOException("A ativação falhou. Os saves anteriores estão em " + backup +
                        " e a cópia importada permanece em " + imported.Destination + ".", restoreError);
                }
                throw new IOException("A ativação falhou. Os saves anteriores foram restaurados e a cópia importada foi preservada.", activateError);
            }
        }


        private static Entry[] Inventory(string root)
        {
            var entries = new List<Entry>();
            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                string directory = ExistingDirectory(pending.Pop());
                foreach (string item in Directory.GetFileSystemEntries(directory))
                {
                    var attributes = File.GetAttributes(item);
                    RejectLink(item, attributes);
                    bool folder = (attributes & FileAttributes.Directory) != 0;
                    if (folder) pending.Push(item);
                    var file = folder ? null : new FileInfo(item);
                    entries.Add(new Entry {
                        Relative = item.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar),
                        Directory = folder, Length = folder ? 0 : file.Length,
                        Modified = folder ? DateTime.MinValue : file.LastWriteTimeUtc
                    });
                }
            }
            return entries.OrderBy(x => x.Relative, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        private static void CheckFile(string path, Entry expected)
        {
            ExistingDirectory(Path.GetDirectoryName(path));
            var file = new FileInfo(path);
            RejectLink(path, file.Attributes);
            if (file.Length != expected.Length || file.LastWriteTimeUtc != expected.Modified) throw Changed();
        }

        private static bool SameEntry(Entry a, Entry b)
        {
            return String.Equals(a.Relative, b.Relative, StringComparison.Ordinal) &&
                a.Directory == b.Directory && a.Length == b.Length && a.Modified == b.Modified;
        }

        private static IOException Changed()
        {
            return new IOException("Os saves mudaram durante a cópia. Feche o jogo e faça uma nova revisão.");
        }

        private static string ExistingDirectory(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) throw new IOException("Selecione uma pasta.");
            var directory = new DirectoryInfo(Path.GetFullPath(path));
            for (var current = directory; current != null; current = current.Parent)
            {
                var attr = File.GetAttributes(current.FullName);
                RejectLink(current.FullName, attr);
                if ((attr & FileAttributes.Directory) == 0) throw new IOException("O caminho selecionado deve ser uma pasta.");
            }
            return directory.FullName.TrimEnd(Path.DirectorySeparatorChar) == Path.GetPathRoot(directory.FullName).TrimEnd(Path.DirectorySeparatorChar)
                ? Path.GetPathRoot(directory.FullName) : directory.FullName.TrimEnd(Path.DirectorySeparatorChar);
        }

        private static bool IsUnder(string child, string parent)
        {
            return child.StartsWith(parent.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
        }

        private static bool Same(string a, string b)
        {
            return String.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static void RejectLink(string path, FileAttributes attributes)
        {
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("A cópia requer pastas e arquivos sem links ou redirecionamentos. Confira " + path);
        }

        private static bool Exists(string path)
        {
            try { File.GetAttributes(path); return true; }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
        }

        private static void TryCleanStage(string stage, string parent)
        {
            try
            {
                if (!Same(Path.GetDirectoryName(ExistingDirectory(stage)), parent)) return;
                var entries = Inventory(stage);
                foreach (var entry in entries.Where(x => !x.Directory))
                    File.Delete(Path.Combine(stage, entry.Relative));
                foreach (var entry in entries.Where(x => x.Directory).OrderByDescending(x => x.Relative.Length))
                    Directory.Delete(Path.Combine(stage, entry.Relative));
                Directory.Delete(stage);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}

