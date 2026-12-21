using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

[assembly: AssemblyTitle("Radeon City")]
[assembly: AssemblyVersion("0.7.4.0")]
[assembly: AssemblyFileVersion("0.7.4.0")]

namespace RadeonCity
{
    internal sealed class Preset
    {
        public readonly string Name, Resolution, Scale, Texture, Draw, Crowd, Traffic, Description;
        public readonly bool KeepCityStreaming;
        public readonly bool StandardAmd, PreferNearTextures;
        public readonly string FsrVersion;
        public readonly string VramProtection;

        private Preset(string name, string resolution, string scale, string texture,
            string draw, string crowd, string traffic, string description, bool keepCityStreaming = false,
            bool standardAmd = false, string fsrVersion = null, string vramProtection = null, bool preferNearTextures = false)
        {
            Name = name; Resolution = resolution; Scale = scale; Texture = texture;
            Draw = draw; Crowd = crowd; Traffic = traffic; Description = description;
            KeepCityStreaming = keepCityStreaming;
            StandardAmd = standardAmd;
            PreferNearTextures = preferNearTextures;
            FsrVersion = fsrVersion;
            VramProtection = vramProtection;
        }

        public override string ToString() { return Name; }

        public const int City30Index = 8;
        public const int CityTextureIndex = 9;
        public static readonly Preset[] All = {
            new Preset("Cidade", "1920x1080", "0.50", "0", "0.60", "0.50", "0.45",
                "1080p, FSR Desempenho e texturas completas. Detalhe a 60%, pedestres a 50% e tráfego a 45%."),
            new Preset("Referência", "1920x1080", "0.58", "1", "0.80", "0.75", "0.75",
                "1080p, FSR Equilibrado e texturas um nível abaixo. Detalhe a 80%, pedestres e tráfego a 75%."),
            new Preset("Imagem", "1920x1080", "0.6666667", "0", "0.80", "0.75", "0.75",
                "1080p, FSR Qualidade e texturas completas. Detalhe a 80%, pedestres e tráfego a 75%."),
            new Preset("Desempenho", "1664x936", "0.50", "1", "0.60", "0.50", "0.50",
                "1664×936, FSR Desempenho e texturas um nível abaixo. Detalhe a 60%, pedestres e tráfego a 50%."),
            new Preset("Cidade densa · 80%", "1920x1080", "1.0", "1", "0.80", "0.80", "0.80",
                "1080p e texturas um nível abaixo. Detalhe, pedestres e tráfego a 80%."),
            new Preset("Cidade densa · 75%", "1920x1080", "1.0", "1", "0.75", "0.75", "0.75",
                "1080p e texturas um nível abaixo. Detalhe, pedestres e tráfego a 75%."),
            new Preset("75% · FSR Equilibrado", "1920x1080", "0.58", "1", "0.75", "0.75", "0.75",
                "Saída 1080p, FSR a 58% e texturas um nível abaixo. A cidade continua a 75%.", keepCityStreaming: true),
            new Preset("75% · FSR Desempenho", "1920x1080", "0.50", "1", "0.75", "0.75", "0.75",
                "Saída 1080p, FSR a 50% e texturas um nível abaixo. A cidade continua a 75%.", keepCityStreaming: true),
            new Preset("Cidade · Meta de 30 FPS", "1920x1080", "0.58", "1", "0.75", "0.75", "0.75",
                "Alivia a GPU com FSR 3 e escala de 58%. Para medir a meta, use o teste de direção.",
                keepCityStreaming: true, standardAmd: true, fsrVersion: "3", vramProtection: "1", preferNearTextures: true),
            new Preset("Cidade · Texturas próximas", "1920x1080", "0.6666667", "1", "0.75", "0.75", "0.75",
                "FSR 4 a 67% e prioridade ao detalhe próximo à câmera quando houver margem de VRAM.",
                keepCityStreaming: true, standardAmd: true, fsrVersion: "4", vramProtection: "1", preferNearTextures: true)
        };
    }

    public sealed class Preferences
    {
        public string Sherex { get; set; }
        public string Game { get; set; }
        public int PresetIndex { get; set; }
        public bool Limit { get; set; }
        public bool Keyboard { get; set; }
        public bool RayTracingOff { get; set; }
        public bool SherexCustomProfile { get; set; }
        public GraphicsOptions CustomGraphics { get; set; }
        public int RuntimeVariant { get; set; }
        public bool FastPipelineStartup { get; set; }
        public bool SubmitAhead { get; set; }
        public bool? PacedTextureCompaction { get; set; }
        public bool? StandardAmd { get; set; }
        public bool AdaptiveDetail30 { get; set; }
        public string LauncherVersion { get; set; }
        public List<string> EnabledModProfiles { get; set; }
    }

    internal enum RuntimeVariant { Official, RadeonCity }

    internal sealed class Installation
    {
        public static readonly string Version = typeof(Installation).Assembly.GetName().Version.ToString(3);
        public const string RuntimeVersion = "0.6.1";
        private const string RuntimeCacheVersion = "0.5.4";
        public const string SherexVersion = "2.0.28";
        public const string Sherex2428Version = "2.4.28";
        public const string Sherex2528Version = "2.5.28";
        public const string Sherex2528Build = "sherex-2.5.28-reclaim3-luzes-sherex-vram-2";
        public const string OfficialBuild = "sherex-amd-" + SherexVersion;
        public const string ExperimentalBuild = "sherex-amd-" + Sherex2428Version + "+radeoncity-" + RuntimeVersion;
        public const string GameFile = "game_scarlett_master.exe";
        public const string RuntimeFile = "vodka.exe";
        public const string ExperimentalFile = "vodka-radeoncity-" + RuntimeVersion + ".exe";

        public static readonly string Home = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RadeonCity");
        public static readonly string Logs = Path.Combine(Home, "logs");
        public static readonly string RuntimePackages = Path.Combine(Home, "RuntimePackages");
        private readonly string PreferencesPath;
        public readonly string PortableRuntime;
        public bool IsPortable { get { return PortableRuntime != null; } }
        private static readonly string SherexConfig = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "app.sherex.amd", "launcher-config.json");
        public readonly string DataDirectory;
        private readonly string sherexCache;
        public readonly Preferences Preferences;

        public Installation(RadeonHardware hardware = null)
        {
            PortableRuntime = PortableDirectory(null);
            PreferencesPath = Path.Combine(Home, IsPortable ? "portable-config.json" : "config.json");
            if (IsPortable)
            {
                DataDirectory = Path.Combine(Home, "portable-data");
                sherexCache = Path.Combine(Home, "cache");
                Preferences = ReadJson<Preferences>(PreferencesPath) ?? new Preferences {
                    Limit = true, FastPipelineStartup = true,
                    PresetIndex = hardware != null && hardware.Rx7600Class ? Preset.City30Index : 0
                };
                MigratePreferences(Preferences);
                Preferences.Sherex = PortableRuntime;
                Preferences.RuntimeVariant = (int)RuntimeVariant.RadeonCity;
                return;
            }
            var legacy = ReadJson<IDictionary<string, object>>(SherexConfig);
            var paths = Section(legacy, "paths");
            var localSherex = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "sherex-amd");
            DataDirectory = ExistingDirectory(Value(paths, "dataDir"), Path.Combine(localSherex, "data"));
            sherexCache = ExistingDirectory(Value(paths, "cacheDir"), Path.Combine(localSherex, "cache"));
            bool keyboard = String.Equals(Value(Section(legacy, "launch"), "keyboardMouse"), "True", StringComparison.OrdinalIgnoreCase);
            string runtime = Value(paths, "larpExe");
            string configured = Path.IsPathRooted(runtime) ? Path.GetDirectoryName(runtime) : "";
            Preferences = ReadJson<Preferences>(PreferencesPath) ?? new Preferences {
                Sherex = configured,
                Game = Value(paths, "gameDir"), Limit = true, Keyboard = keyboard, FastPipelineStartup = true,
                PresetIndex = hardware != null && hardware.Rx7600Class ? Preset.City30Index :
                    hardware != null && hardware.LowVram ? 3 : 0
            };
            MigratePreferences(Preferences);
            string desktop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Sherex-AMD-" + Sherex2428Version);
            string selectedVersion = FindSherexVersion(Preferences.Sherex);
            if (selectedVersion == null)
            {
                selectedVersion = FindSherexVersion(configured);
                Preferences.Sherex = selectedVersion != null ? configured : desktop;
                if (selectedVersion == null) selectedVersion = FindSherexVersion(desktop);
            }
            if (String.IsNullOrEmpty(Preferences.LauncherVersion) && selectedVersion == Sherex2428Version)
                Preferences.RuntimeVariant = (int)RuntimeVariant.RadeonCity;
            Preferences.Sherex = ResolveRuntimeDirectory(Preferences.Sherex,
                (RuntimeVariant)Preferences.RuntimeVariant, RuntimePackages) ?? Preferences.Sherex;
        }

        internal static string PortableDirectory(string packageDirectory)
        {
            string root = packageDirectory ?? AppDomain.CurrentDomain.BaseDirectory;
            return File.Exists(Path.Combine(root, "PORTATIL")) ? Path.Combine(root, "RUNTIME", "Portable") : null;
        }

        internal static string ResolveRuntimeDirectory(string preferred, RuntimeVariant variant, string storage,
            string packageDirectory = null)
        {
            if (LaunchPlan.UsablePath(preferred) && Directory.Exists(preferred) &&
                LaunchPlan.ValidateSherex(preferred, variant, true, packageDirectory) == null)
                return preferred;
            return RuntimeDownload.FindInstalled(storage, variant, packageDirectory);
        }

        internal static void MigratePreferences(Preferences preferences)
        {
            if (preferences.CustomGraphics != null && !preferences.CustomGraphics.IsValid()) preferences.CustomGraphics = null;
            System.Version previous;
            if (!System.Version.TryParse(preferences.LauncherVersion, out previous)) previous = new System.Version(0, 0);
            if (previous < new System.Version(0, 5, 3))
            {
                int oldCustomIndex = previous < new System.Version(0, 5, 1) ? 4 :
                    previous < new System.Version(0, 5, 2) ? 5 : 6;
                if (preferences.PresetIndex == oldCustomIndex)
                    preferences.PresetIndex = preferences.CustomGraphics != null ? Preset.All.Length : 0;
            }
            else if (previous < new System.Version(0, 6, 0) && preferences.PresetIndex == 8)
                preferences.PresetIndex = preferences.CustomGraphics != null ? Preset.All.Length : Preset.City30Index;
            if (previous < new System.Version(0, 5, 2) && (preferences.RuntimeVariant == 2 || preferences.RuntimeVariant == 3))
                preferences.RuntimeVariant = (int)RuntimeVariant.RadeonCity;
            if (!Enum.IsDefined(typeof(RuntimeVariant), preferences.RuntimeVariant))
                preferences.RuntimeVariant = (int)RuntimeVariant.Official;
        }

        internal static string FindSherexVersion(string directory)
        {
            if (!Directory.Exists(directory)) return null;
            string executable = Path.Combine(directory, RuntimeFile);
            if (HasBuildId(executable, Sherex2528Build)) return Sherex2528Version;
            if (HasBuildId(executable, OfficialBuild)) return SherexVersion;
            return HasBuildId(executable, "sherex-amd-" + Sherex2428Version) ? Sherex2428Version : null;
        }

        internal static bool HasBuildId(string path, string build)
        {
            var marker = Encoding.ASCII.GetBytes("VODKA-BUILD-ID:" + build + ";");
            var buffer = new byte[32768];
            int matched = 0;
            try
            {
                using (var stream = File.OpenRead(path))
                {
                    int count;
                    while ((count = stream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        for (int i = 0; i < count; i++)
                        {
                            if (buffer[i] == marker[matched])
                            {
                                if (++matched == marker.Length) return true;
                            }
                            else matched = buffer[i] == marker[0] ? 1 : 0;
                        }
                    }
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            return false;
        }

        public string CacheDirectoryFor(string sherexVersion, RuntimeVariant variant)
        {
            if (variant == RuntimeVariant.RadeonCity)
                return Path.Combine(Home, "cache", "radeoncity-" + RuntimeCacheVersion + "-sherex-" + sherexVersion);
            return SelectCacheDirectory(sherexCache, Path.Combine(Home, "cache", "sherex-" + sherexVersion), sherexVersion);
        }

        internal static string SelectCacheDirectory(string sherexCache, string isolatedCache, string sherexVersion)
        {
            var prepared = Path.Combine(sherexCache, "shaders", "sherex-prepared.txt");
            try
            {
                using (var stamp = File.OpenText(prepared))
                    return stamp.ReadLine() == "launcher " + sherexVersion ? sherexCache : isolatedCache;
            }
            catch (IOException) { return isolatedCache; }
            catch (UnauthorizedAccessException) { return isolatedCache; }
        }

        public void SavePreferences()
        {
            Preferences.LauncherVersion = Version;
            Directory.CreateDirectory(Home);
            string temp = PreferencesPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, new JavaScriptSerializer().Serialize(Preferences), new UTF8Encoding(false));
                if (File.Exists(PreferencesPath)) File.Replace(temp, PreferencesPath, null);
                else File.Move(temp, PreferencesPath);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private static T ReadJson<T>(string path) where T : class
        {
            try { return new JavaScriptSerializer().Deserialize<T>(File.ReadAllText(path)); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        private static IDictionary<string, object> Section(IDictionary<string, object> container, string key)
        {
            object found;
            return container != null && container.TryGetValue(key, out found) ? found as IDictionary<string, object> : null;
        }

        private static string Value(IDictionary<string, object> container, string key)
        {
            object found;
            return container != null && container.TryGetValue(key, out found) && found != null ? found.ToString() : "";
        }

        private static string ExistingDirectory(string configured, string fallback)
        {
            return Path.IsPathRooted(configured) && Directory.Exists(configured) ? configured : fallback;
        }
    }

    internal static class LaunchPlan
    {
        public static string Validate(string directory, string game, GraphicsOptions graphics,
            RuntimeVariant variant = RuntimeVariant.Official, bool verifyBuild = true, string packageDirectory = null)
        {
            return ValidateRuntime(directory, graphics, variant, verifyBuild, packageDirectory) ?? ValidateGame(game, graphics);
        }

        internal static string ValidateGame(string game, GraphicsOptions graphics)
        {
            if (!UsablePath(game) || !File.Exists(Path.Combine(game, Installation.GameFile)))
                return "Escolha a pasta que contém " + Installation.GameFile + ".";
            return graphics.IsValid() ? null : "Confira a combinação de resolução, upscaler e geração de quadros.";
        }

        internal static string ValidateRuntime(string directory, GraphicsOptions graphics,
            RuntimeVariant variant, bool verifyBuild, string packageDirectory = null)
        {
            if (!UsablePath(directory)) return "Instale os runtimes ou selecione uma pasta existente.";
            string runtimeError = ValidateSherex(directory, variant, verifyBuild, packageDirectory);
            if (runtimeError != null) return runtimeError;
            if (graphics.Upscaler == "xess" && !RuntimeFiles(directory, "xess", "libxess.dll"))
                return "XeSS ausente. Selecione AMD FSR em Ajustar gráficos ou adicione o runtime XeSS.";
            if (graphics.Generation == "xess2" && !RuntimeFiles(directory, "xess", "libxess_fg.dll", "libxell.dll"))
                return "XeSS 2× precisa de libxess_fg.dll e libxell.dll na pasta xess do runtime.";
            if (graphics.UsesFsr && !RuntimeFiles(directory, "fsr", "amd_fidelityfx_loader_dx12.dll"))
                return "O perfil precisa do carregador FidelityFX na pasta fsr do Sherex.";
            if (graphics.Upscaler == "fsr" && !RuntimeFiles(directory, "fsr", "amd_fidelityfx_upscaler_dx12.dll"))
                return "O perfil precisa do upscaler FidelityFX na pasta fsr do runtime.";
            if (graphics.HasGeneration && graphics.Generator == "fsr" && !RuntimeFiles(directory, "fsr", "amd_fidelityfx_framegeneration_dx12.dll"))
                return "O perfil precisa da biblioteca de geração FidelityFX na pasta fsr do runtime.";
            return null;
        }

        private static string BundledRuntime(string packageDirectory)
        {
            return Path.Combine(packageDirectory ?? AppDomain.CurrentDomain.BaseDirectory, "RUNTIME", Installation.ExperimentalFile);
        }

        internal static string ValidateSherex(string directory, RuntimeVariant variant, bool verifyBuild, string packageDirectory,
            string requiredVersion = null)
        {
            if (variant == RuntimeVariant.RadeonCity &&
                String.Equals(directory, Installation.PortableDirectory(packageDirectory), StringComparison.OrdinalIgnoreCase))
            {
                string executable = Path.Combine(directory, Installation.ExperimentalFile);
                if (!File.Exists(executable) || !Directory.Exists(Path.Combine(directory, "shader-replace-amd-wide")) ||
                    !RuntimeFiles(directory, "D3D12", "D3D12Core.dll"))
                    return "Extraia novamente todos os arquivos do pacote portátil.";
                return !verifyBuild || Installation.HasBuildId(executable, Installation.ExperimentalBuild)
                    ? null : "O motor do pacote portátil está inválido.";
            }
            string runtime = Path.Combine(directory, Installation.RuntimeFile);
            if (!File.Exists(runtime) || !Directory.Exists(Path.Combine(directory, "shader-replace-amd-wide")))
                return "Escolha a pasta do Sherex AMD com vodka.exe e os shaders AMD.";
            if (verifyBuild)
            {
                string installedVersion = Installation.FindSherexVersion(directory);
                if (installedVersion == null)
                    return "Selecione o Sherex AMD " + Installation.SherexVersion + ", " +
                        Installation.Sherex2428Version + " ou " + Installation.Sherex2528Version + ".";
                if (requiredVersion != null && installedVersion != requiredVersion)
                    return "O pacote precisa da versão " + requiredVersion + " para o motor selecionado.";
                if (variant == RuntimeVariant.RadeonCity && installedVersion == Installation.Sherex2528Version)
                    return "Selecione Sherex oficial em Avançado para usar a versão " + Installation.Sherex2528Version +
                        ". O motor Radeon City usa a base " + Installation.Sherex2428Version + ".";
                if (variant == RuntimeVariant.RadeonCity && installedVersion != Installation.Sherex2428Version)
                    return "Aponte para a pasta do Sherex AMD " + Installation.Sherex2428Version + " para usar o Radeon City " + Installation.Version + ".";
                if (variant == RuntimeVariant.Official && installedVersion != Installation.SherexVersion &&
                    !RuntimeFiles(directory, "D3D12", "D3D12Core.dll"))
                    return "Extraia o pacote completo do Sherex AMD " + installedVersion + " para incluir a pasta D3D12.";
            }
            if (variant != RuntimeVariant.RadeonCity) return null;
            string experiment = Path.Combine(directory, Installation.ExperimentalFile);
            if (!File.Exists(experiment)) experiment = BundledRuntime(packageDirectory);
            if (!File.Exists(experiment)) return "Extraia também a pasta RUNTIME da versão " + Installation.Version + ".";
            if (verifyBuild && !Installation.HasBuildId(experiment, Installation.ExperimentalBuild))
                return "Use o executável do runtime " + Installation.RuntimeVersion + " do Radeon City.";
            if (!RuntimeFiles(directory, "D3D12", "D3D12Core.dll"))
                return "Prepare o Direct3D 12 Agility SDK 1.621.0 na pasta D3D12 do Sherex AMD 2.4.28.";
            return null;
        }

        public static void PrepareRuntime(string directory, RuntimeVariant variant, string packageDirectory = null)
        {
            if (variant != RuntimeVariant.RadeonCity) return;
            string target = Path.Combine(directory, Installation.ExperimentalFile);
            if (File.Exists(target))
            {
                if (!Installation.HasBuildId(target, Installation.ExperimentalBuild))
                    throw new IOException("Executável do Radeon City com versão diferente na pasta do Sherex.");
                return;
            }
            string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.Copy(BundledRuntime(packageDirectory), temporary, false);
                if (!Installation.HasBuildId(temporary, Installation.ExperimentalBuild))
                    throw new IOException("Executável do Radeon City inválido no pacote.");
                File.Move(temporary, target);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        private static bool RuntimeFiles(string root, string folder, params string[] files)
        {
            return files.All(file => File.Exists(Path.Combine(root, folder, file)));
        }

        internal static bool UsablePath(string path)
        {
            return !String.IsNullOrWhiteSpace(path) && path.IndexOfAny(Path.GetInvalidPathChars()) < 0 &&
                Path.IsPathRooted(path);
        }

        public static ProcessStartInfo Create(Installation installation, GraphicsOptions graphics, Preferences prefs,
            RadeonHardware hardware, bool profileGpu = false, bool compactBackoff = false, bool? standardAmd = null)
        {
            if (!graphics.IsValid()) throw new ArgumentException("Configuração gráfica inválida.", "graphics");
            var variant = (RuntimeVariant)prefs.RuntimeVariant;
            if (!Enum.IsDefined(typeof(RuntimeVariant), variant)) throw new ArgumentException("Runtime inválido.", "prefs");
            string directory = Path.GetFullPath(prefs.Sherex);
            string game = Path.GetFullPath(prefs.Game);
            string sherexVersion = installation.IsPortable && variant == RuntimeVariant.RadeonCity &&
                String.Equals(directory, installation.PortableRuntime, StringComparison.OrdinalIgnoreCase)
                ? Installation.Sherex2428Version : Installation.FindSherexVersion(directory);
            if (sherexVersion == null || (variant == RuntimeVariant.RadeonCity && sherexVersion != Installation.Sherex2428Version))
                throw new InvalidOperationException("Confira a versão do Sherex AMD para o modo selecionado.");
            int? streamBudget = hardware.StreamBudget;
            string budgets = streamBudget.HasValue ? " --stream-budget " + streamBudget.Value.ToString(CultureInfo.InvariantCulture) : "";
            if (hardware.EightGiBClass) budgets += " --card-budget 6500";
            var start = new ProcessStartInfo {
                FileName = Path.Combine(directory, variant == RuntimeVariant.RadeonCity ? Installation.ExperimentalFile : Installation.RuntimeFile),
                WorkingDirectory = directory,
                Arguments = "run \"" + Path.Combine(game, Installation.GameFile) +
                    "\" --execute --console series-s" + budgets + " --",
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };

            var env = start.EnvironmentVariables;
            foreach (string key in env.Keys.Cast<string>().Where(key => key.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase)).ToArray())
                env.Remove(key);

            env["LARP_GAME_DIR"] = game;
            env["LARP_DATA_DIR"] = installation.DataDirectory;
            env["LARP_CACHE_DIR"] = installation.CacheDirectoryFor(sherexVersion, variant);
            env["LARP_SHADER_REPLACE"] = Path.Combine(directory, "shader-replace-amd-wide");
            env["LARP_XESS_PATH"] = Path.Combine(directory, "xess");
            env["LARP_FSR_PATH"] = Path.Combine(directory, "fsr");
            string bindings = Path.Combine(game, "bindings.ini");
            if (File.Exists(bindings)) env["LARP_MNK_BINDINGS"] = bindings;
            env["LARP_RESOLUTION"] = graphics.Resolution;
            env["LARP_UPSCALER"] = graphics.Upscaler;
            if (graphics.Upscaler != "off") env["LARP_UPSCALER_SCALE"] = graphics.Scale;
            if (graphics.Display != "auto") env["LARP_DISPLAY_MODE"] = graphics.Display;
            if (graphics.DepthOfField != "auto") env["LARP_DEPTH_OF_FIELD"] = graphics.DepthOfField;
            env["LARP_TEXTURE_DETAIL"] = graphics.TextureLevelsDown.ToString(CultureInfo.InvariantCulture);
            env["LARP_DRAW_SCALE"] = GraphicsOptions.Ratio(graphics.DrawPercent);
            env["LARP_CROWD_DENSITY"] = GraphicsOptions.Ratio(graphics.CrowdPercent);
            env["LARP_TRAFFIC_DENSITY"] = GraphicsOptions.Ratio(graphics.TrafficPercent);
            env["LARP_FRAME_GENERATION"] = graphics.Multiplier;
            env["LARP_FRAME_GENERATOR"] = graphics.Generator;
            env["LARP_XESS_FG"] = graphics.Generation == "xess2" ? "2" : "0";
            env["LARP_FRAME_RATE"] = prefs.Limit ? "30" : "60";
            env["LARP_MNK"] = prefs.Keyboard ? "1" : "0";
            env["LARP_RT"] = prefs.RayTracingOff ? "off" : "hardware";
            ModsProfile.Configure(Installation.Home, prefs, variant, game, directory, env);
            env["LARP_PERF_OVERLAY"] = "1";
            env["LARP_MEM_LOG"] = "1";
            env["LARP_LOG"] = "info";
            env["NO_COLOR"] = "1";
            ApplySherexOptions(env, directory, graphics, prefs, hardware, variant, sherexVersion);
            if (variant == RuntimeVariant.RadeonCity && graphics.DenseCity && hardware.Rx7600Class)
            {
                if (compactBackoff) env["LARP_RC_COMPACT_BACKOFF"] = "1";
                if (standardAmd ?? graphics.StandardAmd) env["LARP_RC_RDNA3"] = "0";
            }
            bool sherex2528 = variant == RuntimeVariant.Official && sherexVersion == Installation.Sherex2528Version;
            if (sherex2528 && prefs.SherexCustomProfile) env["SHEREX_PROFILE"] = "custom";
            else if (sherex2528) env.Remove("SHEREX_PROFILE");
            if (profileGpu && (variant == RuntimeVariant.RadeonCity || sherex2528))
                env["LARP_CARD_TIMES"] = "1";
            return start;
        }

        private static void ApplySherexOptions(StringDictionary env, string directory, GraphicsOptions graphics,
            Preferences prefs, RadeonHardware hardware, RuntimeVariant variant, string sherexVersion)
        {
            bool radeon = variant == RuntimeVariant.RadeonCity;
            bool dense = radeon && graphics.DenseCity;
            env["LARP_DLSS_PATH"] = Path.Combine(directory, "dlss");
            if (graphics.UsesFsr) env["LARP_FSR_VERSION"] =
                graphics.FsrVersion == null || graphics.FsrVersion == "auto" ? (hardware.TinyCard ? "3" : "4") : graphics.FsrVersion;
            env["LARP_RT_HOLD_FRAMES"] = "300";
            env["LARP_RT_FAST_TRACE"] = "0";
            string protection = graphics.VramProtection ?? "auto";
            if (protection == "auto") protection = hardware.AutoVramProtection ? "1" : "off";
            if (protection != "off") env["LARP_POOL_LIMIT"] = protection;
            if (!radeon && sherexVersion == Installation.Sherex2528Version)
            {
                if (hardware.Rx7600Class && protection != "off")
                    env["LARP_CARD_HEADROOM_MB"] = "640";
                env["LARP_RC_NEAR_TEXTURES"] = graphics.PreferNearTextures && graphics.TextureLevelsDown == 1 ? "1" : "0";
            }
            string detail = graphics.AdaptiveDetail ?? "auto";
            if (detail == "on" || (detail == "auto" && hardware.AutoVramProtection)) env["LARP_DETAIL_GOVERNOR"] = "1";
            env["LARP_ALIAS_OVERLAP_LIMIT"] = (graphics.CorrectWaterAndGlass ?? !hardware.SmallCard) ? "1" : "0";
            if (hardware.SmallCard)
            {
                env["LARP_VRAM_RESERVE_PCT"] = "85";
                env["LARP_RESIDENCY_ALIAS_POOL"] = "0";
                if (!hardware.TinyCard) env["LARP_AUTO_TEXTURES"] = "0";
            }
            env["LARP_KEPT_MIPS_MB"] = hardware.LowVram ? "128" : "256";
            env["LARP_DSTORAGE_WORKERS"] = Math.Max(2, Math.Min(8, Environment.ProcessorCount / 2)).ToString(CultureInfo.InvariantCulture);
            env["LARP_DSTORAGE_RAM_MB"] = "0";
            env["LARP_SUBRENDER_WORKERS"] = dense && hardware.EightGiBClass && Environment.ProcessorCount <= 12 ? "6" : "8";
            env["LARP_DEFER_LISTS"] = "1";
            env["LARP_ASYNC_COMPUTE"] = "0";
            env["LARP_LAZY_PIPELINES"] = "0";
            if (radeon && prefs.SubmitAhead && !dense) env["LARP_SUBMIT_AHEAD"] = "1";
            if (radeon)
            {
                env["LARP_RC_SESSION_METRICS"] = "1";
                if (graphics.PreferNearTextures && graphics.TextureLevelsDown == 1) env["LARP_RC_NEAR_TEXTURES"] = "1";
                if (dense)
                {
                    env["LARP_RC_CITY_STREAMING"] = "1";
                    env["LARP_RC_DENSE_DETAIL"] = "1";
                }
                if (!dense && prefs.PacedTextureCompaction.GetValueOrDefault()) env["LARP_RC_COMPACT_PACING"] = "1";
                if (prefs.FastPipelineStartup) env["LARP_RC_FAST_START"] = "1";
                if (!dense && prefs.Limit && prefs.AdaptiveDetail30) env["LARP_RC_DETAIL_30"] = "1";
            }
            env["LARP_SEND_AS_PREPARED"] = "1";
            env["LARP_SEND_AS_PREPARED_MIN_WEIGHT"] = "256";
            env["LARP_ALIAS_DIRECT"] = "0";
            env["LARP_PLACE_MOVE"] = "0";
            env["LARP_ANTILAG"] = "1";
        }
    }

    internal sealed class GameSession
    {
        private readonly Process process;
        private readonly StreamWriter log;
        private readonly object gate = new object();
        public readonly Telemetry Telemetry = new Telemetry();
        public readonly string LogPath;
        public readonly bool GpuCapture, SherexCustomProfile;

        private GameSession(ProcessStartInfo start, string path)
        {
            LogPath = path;
            GpuCapture = start.EnvironmentVariables["LARP_CARD_TIMES"] == "1";
            SherexCustomProfile = start.EnvironmentVariables["SHEREX_PROFILE"] == "custom";
            log = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
            process = new Process { StartInfo = start };
        }

        public static GameSession Start(ProcessStartInfo start, string profile, string logDirectory, Action<int, string> completed)
        {
            Directory.CreateDirectory(logDirectory);
            string id = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
            var session = new GameSession(start, Path.Combine(logDirectory, id + ".log"));
            try
            {
                session.log.WriteLine("Radeon City " + Installation.Version + " | Perfil: " + profile);
                session.log.WriteLine("Runtime: " + Path.GetFileName(start.FileName) + " | Tradução: " +
                    (start.EnvironmentVariables["LARP_DEFER_LISTS"] ?? "padrão do runtime"));
                foreach (string key in start.EnvironmentVariables.Keys.Cast<string>().Where(key =>
                    key.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(key, "SHEREX_PROFILE", StringComparison.OrdinalIgnoreCase)).OrderBy(key => key))
                    session.log.WriteLine(key.ToUpperInvariant() + "=" + start.EnvironmentVariables[key]);
                session.log.Flush();
                session.process.OutputDataReceived += session.AcceptLine;
                session.process.ErrorDataReceived += session.AcceptLine;
                session.process.Start();
                session.process.BeginOutputReadLine();
                session.process.BeginErrorReadLine();
                ThreadPool.QueueUserWorkItem(delegate { session.Wait(completed); });
                return session;
            }
            catch
            {
                session.log.Dispose();
                session.process.Dispose();
                throw;
            }
        }

        private void AcceptLine(object sender, DataReceivedEventArgs args)
        {
            if (args.Data == null) return;
            lock (gate)
            {
                try { log.WriteLine(args.Data); }
                catch (IOException) { Telemetry.MarkWriteError(); }
                Telemetry.Ingest(args.Data, DateTime.UtcNow);
            }
        }

        private void Wait(Action<int, string> completed)
        {
            int result = -1;
            string error = null;
            try { process.WaitForExit(); result = process.ExitCode; }
            catch (InvalidOperationException ex) { error = ex.Message; }
            finally
            {
                lock (gate)
                {
                    try { log.Dispose(); }
                    catch (IOException ex) { error = ex.Message; }
                }
                process.Dispose();
                completed(result, error);
            }
        }
    }
}
