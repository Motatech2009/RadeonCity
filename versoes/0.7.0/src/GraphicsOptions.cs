using System;
using System.Globalization;
using System.Linq;

namespace RadeonCity
{
    public sealed class GraphicsOptions
    {
        internal static readonly string[] Resolutions = { "1280x720", "1664x936", "1920x1080", "2560x1440" };
        internal static readonly string[] Upscalers = { "xess", "fsr", "off" };
        internal static readonly string[] FsrVersions = { "auto", "3", "4" };
        internal static readonly string[] Scales = { "0.50", "0.58", "0.6666667", "0.77", "1.0" };
        internal static readonly string[] GenerationModes = { "off", "fsr2", "fsr3", "fsr4", "xess2" };
        internal static readonly string[] GenerationLabels = { "Desligada", "FSR 2×", "FSR 3× (experimental)", "FSR 4× (experimental)", "XeSS 2×" };
        internal static readonly string[] DisplayModes = { "auto", "borderless", "exclusive" };
        internal static readonly string[] DepthModes = { "auto", "off", "on" };
        internal static readonly string[] VramModes = { "auto", "cenas", "1", "total", "off" };
        internal static readonly string[] DetailModes = { "auto", "on", "off" };

        public string Resolution { get; set; }
        public string Upscaler { get; set; }
        public string FsrVersion { get; set; }
        public string Scale { get; set; }
        public int TextureLevelsDown { get; set; }
        public int DrawPercent { get; set; }
        public int CrowdPercent { get; set; }
        public int TrafficPercent { get; set; }
        public string Generation { get; set; }
        public string Display { get; set; }
        public string DepthOfField { get; set; }
        public bool? CorrectWaterAndGlass { get; set; }
        public string VramProtection { get; set; }
        public string AdaptiveDetail { get; set; }
        public bool KeepCityStreaming { get; set; }
        public bool StandardAmd { get; set; }
        public bool PreferNearTextures { get; set; }

        internal bool HasGeneration { get { return Generation != "off"; } }
        internal bool DenseCity
        {
            get {
                return DrawPercent >= 75 && CrowdPercent >= 75 && TrafficPercent >= 75 && !HasGeneration &&
                    (Scale == "1.0" || (KeepCityStreaming && Upscaler == "fsr"));
            }
        }
        internal bool UsesFsr { get { return Upscaler == "fsr" || Generation.StartsWith("fsr", StringComparison.Ordinal); } }
        internal string Generator { get { return Generation == "xess2" ? "xess" : "fsr"; } }
        internal string Multiplier { get { return HasGeneration ? Generation.Substring(Generation.Length - 1) : "0"; } }
        internal string GenerationLabel { get { return GenerationLabels[Array.IndexOf(GenerationModes, Generation)]; } }

        internal static GraphicsOptions FromPreset(Preset preset)
        {
            var graphics = new GraphicsOptions {
                Resolution = preset.Resolution, Upscaler = "fsr", FsrVersion = preset.FsrVersion, Scale = preset.Scale,
                TextureLevelsDown = Int32.Parse(preset.Texture, CultureInfo.InvariantCulture),
                DrawPercent = RatioToPercent(preset.Draw), CrowdPercent = RatioToPercent(preset.Crowd),
                TrafficPercent = RatioToPercent(preset.Traffic), Generation = "off", Display = "auto", DepthOfField = "auto",
                VramProtection = preset.VramProtection ?? "auto", AdaptiveDetail = "auto",
                KeepCityStreaming = preset.KeepCityStreaming, StandardAmd = preset.StandardAmd,
                PreferNearTextures = preset.PreferNearTextures
            };
            if (graphics.DenseCity && preset.VramProtection == null) graphics.VramProtection = "cenas";
            return graphics;
        }

        internal bool IsValid()
        {
            return Resolutions.Contains(Resolution) && Upscalers.Contains(Upscaler) && Scales.Contains(Scale) &&
                FsrVersions.Contains(FsrVersion ?? "auto") &&
                GenerationModes.Contains(Generation) && DisplayModes.Contains(Display) && DepthModes.Contains(DepthOfField) &&
                VramModes.Contains(VramProtection ?? "auto") && DetailModes.Contains(AdaptiveDetail ?? "auto") &&
                TextureLevelsDown >= 0 && TextureLevelsDown <= 2 && DrawPercent >= 20 && DrawPercent <= 150 &&
                CrowdPercent >= 0 && CrowdPercent <= 150 && TrafficPercent >= 0 && TrafficPercent <= 150 &&
                (Upscaler != "off" || !HasGeneration);
        }

        internal string Summary
        {
            get {
                string fsr = FsrVersion == "3" || FsrVersion == "4" ? "FSR " + FsrVersion : "FSR";
                string mode = Upscaler == "off" ? "TAAU do jogo" : (Upscaler == "xess" ? "XeSS" : fsr) + " a " + RatioToPercent(Scale) + "%";
                return Resolution.Replace("x", "×") + " · " + mode + " · geração de quadros " + GenerationLabel.ToLowerInvariant();
            }
        }

        internal static string Ratio(int value) { return (value / 100.0).ToString("0.00", CultureInfo.InvariantCulture); }
        private static int RatioToPercent(string value) { return (int)Math.Round(100 * Double.Parse(value, CultureInfo.InvariantCulture)); }
    }
}
