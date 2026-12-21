using System;
using System.Globalization;
using System.IO;
using System.Linq;

namespace RadeonCity
{
    internal sealed class VramReference
    {
        internal readonly int Used, Budget, Textures;
        internal readonly bool Reflections;

        private VramReference(TelemetryView view, int textures, bool reflections)
        {
            Used = view.Vram;
            Budget = view.SystemBudget.Value;
            Textures = textures;
            Reflections = reflections;
        }

        internal static VramReference ReadLatest(string directory, string game)
        {
            if (String.IsNullOrWhiteSpace(game) || !Directory.Exists(directory)) return null;
            try
            {
                var logs = new DirectoryInfo(directory).EnumerateFiles("*.log").OrderByDescending(file => file.LastWriteTimeUtc).Take(20);
                foreach (FileInfo log in logs)
                {
                    try
                    {
                        var reference = Read(log, game);
                        if (reference != null) return reference;
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    catch (FormatException) { }
                    catch (OverflowException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        private static VramReference Read(FileInfo log, string game)
        {
            const string gameKey = "LARP_GAME_DIR=";
            const string textureKey = "LARP_TEXTURE_DETAIL=";
            const string aliasKey = "LARP_ALIAS_OVERLAP_LIMIT=";
            using (var stream = log.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream))
            {
                string gamePath = null, reflections = null;
                int textures = -1;
                for (int i = 0; i < 96 && (i < 2 || reader.Peek() == 'L'); i++)
                {
                    string line = reader.ReadLine();
                    if (line == null) break;
                    if (line.StartsWith(gameKey, StringComparison.Ordinal)) gamePath = line.Substring(gameKey.Length);
                    if (line.StartsWith(textureKey, StringComparison.Ordinal) &&
                        !Int32.TryParse(line.Substring(textureKey.Length), NumberStyles.None, CultureInfo.InvariantCulture, out textures))
                        textures = -1;
                    if (line.StartsWith(aliasKey, StringComparison.Ordinal)) reflections = line.Substring(aliasKey.Length);
                }
                if (!String.Equals(game.TrimEnd('\\', '/'), (gamePath ?? "").TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase) ||
                    textures < 0 || textures > 2 || (reflections != "0" && reflections != "1")) return null;

                long start = Math.Max(0, stream.Length - 384 * 1024);
                stream.Seek(start, SeekOrigin.Begin);
                reader.DiscardBufferedData();
                if (start != 0) reader.ReadLine();
                var telemetry = new Telemetry();
                for (string line = reader.ReadLine(); line != null; line = reader.ReadLine())
                    if (line.Contains("card memory summary")) telemetry.Ingest(line, log.LastWriteTimeUtc);
                TelemetryView view = telemetry.Snapshot();
                return view.Vram > 0 && view.SystemBudget.GetValueOrDefault() > 0
                    ? new VramReference(view, textures, reflections == "1") : null;
            }
        }
    }
}
