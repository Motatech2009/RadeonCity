using System;
using System.IO;

namespace RadeonCity
{
    internal static class SaveTransferTests
    {
        private static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        private static void Reject(Action action, string message)
        {
            try { action(); }
            catch (IOException) { return; }
            throw new InvalidOperationException(message);
        }

        internal static void Main(string[] args)
        {
            string root = args[0];
            string source = Directory.CreateDirectory(Path.Combine(root, "source")).FullName;
            string nested = Directory.CreateDirectory(Path.Combine(source, "provider", "slot")).FullName;
            string target = Directory.CreateDirectory(Path.Combine(root, "target")).FullName;
            string save = Path.Combine(nested, "part-01");
            File.WriteAllText(save, "fixture");
            var backup = SaveTransfer.Prepare(source, target, false);
            Require(backup.FileCount == 1 && backup.Bytes == 7, "Preview totals");
            SaveTransfer.Copy(backup);
            string backupFile = Path.Combine(backup.Destination, "provider", "slot", "part-01");
            Require(File.ReadAllText(backupFile) == "fixture", "Recursive copy");
            Require(File.ReadAllText(save) == "fixture", "Source preserved");

            var import = SaveTransfer.Prepare(backup.Destination, target, true);
            Require(Path.GetFileName(import.Destination) == "saves", "Canonical import");
            SaveTransfer.Copy(import);

            string active = Path.Combine(import.Destination, "provider", "slot", "part-01");
            File.WriteAllText(active, "active");
            var conflict = SaveTransfer.Prepare(source, target, true);
            Require(conflict.Conflict && conflict.Destination != import.Destination, "Conflicting import isolated");
            SaveTransfer.Copy(conflict);
            Require(File.ReadAllText(active) == "active", "Existing save preserved");
            using (var locked = new FileStream(Path.Combine(conflict.Destination, "provider", "slot", "part-01"),
                FileMode.Open, FileAccess.Read, FileShare.None))
                Reject(() => SaveTransfer.Activate(conflict), "Locked import activated");
            Require(File.ReadAllText(active) == "active", "Previous saves restored after activation failed");
            string previous = SaveTransfer.Activate(conflict);
            Require(File.ReadAllText(active) == "fixture", "Explicit activation");
            Require(File.ReadAllText(Path.Combine(previous, "provider", "slot", "part-01")) == "active", "Activation backup");

            var changed = SaveTransfer.Prepare(source, target, false);
            File.AppendAllText(save, "changed");
            Reject(() => SaveTransfer.Copy(changed), "Changed source accepted");
            Require(!Directory.Exists(changed.Destination), "Partial destination visible");
            Require(Directory.GetDirectories(target, ".radeoncity-save-*").Length == 0, "Temporary file left behind");

            var race = SaveTransfer.Prepare(source, target, false);
            Directory.CreateDirectory(race.Destination);
            File.WriteAllText(Path.Combine(race.Destination, "sentinel"), "keep");
            Reject(() => SaveTransfer.Copy(race), "Existing destination overwritten");
            Require(File.ReadAllText(Path.Combine(race.Destination, "sentinel")) == "keep", "Race destination altered");

            Reject(() => SaveTransfer.Prepare(source, nested, false), "Destination inside source accepted");
            if (args.Length > 1)
            {
                Require((File.GetAttributes(args[1]) & FileAttributes.ReparsePoint) != 0, "Fixture is not a junction");
                Reject(() => SaveTransfer.Prepare(args[1], target, false), "Linked source accepted");
                Reject(() => SaveTransfer.Prepare(source, args[1], false), "Linked destination accepted");
                Console.WriteLine("Saves: junctions rejeitadas na origem e no destino.");
            }


            var game = Directory.CreateDirectory(Path.Combine(root, "manifest-fixture")).FullName;
            string manifest = Path.Combine(game, "MicrosoftGame.config");
            File.WriteAllText(manifest, "<Game><TitleId>0ABC</TitleId></Game>");
            Require(SaveTransfer.FindTitleDirectory(target, game) == Path.Combine(target, "00000ABC"), "Runtime title lookup");
            File.WriteAllText(manifest, "<!DOCTYPE Game SYSTEM 'file:///unavailable'><Game><TitleId>0ABC</TitleId></Game>");
            Require(SaveTransfer.FindTitleDirectory(target, game) == null, "DTD accepted");
            Console.WriteLine("Saves: exportação, importação, colisão, origem alterada e TitleId verificados.");
        }
    }
}

