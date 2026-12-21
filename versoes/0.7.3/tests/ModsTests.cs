using System;
using System.Collections.Specialized;
using System.IO;

namespace RadeonCity
{
    internal static class ModsTests
    {
        private static void Require(bool passed, string message)
        {
            if (!passed) throw new InvalidOperationException(message);
        }

        private static void Reject<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new InvalidOperationException("Esperava " + typeof(T).Name);
        }

        public static void Main(string[] args)
        {
            var home = Path.Combine(args[0], "home");
            var game = Directory.CreateDirectory(Path.Combine(args[0], "Game Path")).FullName;
            var otherGame = Directory.CreateDirectory(Path.Combine(args[0], "Another Game")).FullName;
            var runtime = Directory.CreateDirectory(Path.Combine(args[0], "runtime")).FullName;
            var prefs = new Preferences { PresetIndex = 7 };
            var env = new StringDictionary { {"LARP_CACHE_DIR", Path.Combine(home, "cache")} };
            ModsProfile.Configure(home, prefs, RuntimeVariant.RadeonCity, game, runtime, env);
            Require(env["LARP_NO_MODS"] == "1" && env["LARP_MODS_DIR"] == null, "Default off");
            var fixture = Path.Combine(args[0], "my mod.asi");
            var bytes = new byte[256];
            bytes[0] = 0x4d; bytes[1] = 0x5a; bytes[0x3c] = 0x40;
            bytes[0x40] = 0x50; bytes[0x41] = 0x45;
            bytes[0x44] = 0x64; bytes[0x45] = 0x86; bytes[0x57] = 0x20; bytes[0x58] = 0x0b; bytes[0x59] = 0x02;
            File.WriteAllBytes(fixture, bytes);
            var invalid = Path.Combine(args[0], "not-native.dll");
            File.WriteAllText(invalid, "Fixture");
            var profile = new ModsProfile(home, game, 7);
            Reject<InvalidDataException>(() => profile.Import(invalid));
            Require(profile.Files().Length == 0, "Invalid plugin or staging residue");
            profile.Import(fixture);
            Reject<IOException>(() => profile.Import(fixture));
            profile.SetEnabled(prefs, true);
            Require(new ModsProfile(home, game, 7).IsEnabled(prefs) &&
                !new ModsProfile(home, game, 8).IsEnabled(prefs) &&
                !new ModsProfile(home, otherGame, 7).IsEnabled(prefs), "Isolation");
            ModsProfile.Configure(home, prefs, RuntimeVariant.RadeonCity, game, runtime, env);
            Require(env["LARP_NO_MODS"] == null && env["LARP_MODS_DIR"] != null &&
                env["LARP_CACHE_DIR"].EndsWith(profile.Key), "Radeon City contract");
            var adjacent = Directory.CreateDirectory(Path.Combine(runtime, "mods")).FullName;
            File.Copy(fixture, Path.Combine(adjacent, "unlisted.dll"));
            Reject<InvalidOperationException>(() => profile.ValidateForLaunch(runtime));
            var archived = profile.Archive(Path.GetFileName(fixture));
            Require(profile.Files().Length == 0 && File.Exists(archived) && File.Exists(fixture), "Archive and source");
            profile.SetEnabled(prefs, false);
            Require(!profile.IsEnabled(prefs), "Toggle off");
            Console.WriteLine("Mods: formatos, importação, conflito, perfil, isolamento, ativação e arquivo verificados.");
        }
    }
}
