using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace RadeonCity
{
    internal sealed class FrameSample
    {
        public DateTime Time;
        public double Fps, FrameMs;
        public FrameIntervals Intervals;
        public int Draws;
        public double WindowFps { get { return Intervals != null ? Intervals.Fps ?? Fps : Fps; } }
        public int WindowDraws { get { return Intervals != null ? Intervals.Draws ?? Draws : Draws; } }
    }

    internal sealed class FrameIntervals
    {
        public double P95Ms;
        public double? P99Ms;
        public int Count;
        public int? Over26Budget, PeakUs;
        public int? Draws;
        public double? Fps, Seconds;
        public WindowWork Work;
        public GpuPassTimings GpuPasses;
    }

    internal sealed class WindowWork
    {
        public long MenuFrames, PrepUs, TranslateWaitUs, GpuWaitUs, PsoWaitUs, GpuBusyUs, GpuSampleUs,
            StorageRequests, StorageReadUs, StorageDecodeUs, StorageQueueUs;

        public static string Describe(FrameSample[] frames)
        {
            if (frames.Length == 0) return null;
            double count = frames.Sum(frame => (long)frame.Intervals.Count);
            if (count == 0) return null;
            var work = frames.Select(frame => frame.Intervals.Work).ToArray();
            long gpuSampleUs = work.Sum(window => window.GpuSampleUs);
            long gpuBusyUs = work.Sum(window => window.GpuBusyUs);
            return String.Format(
                "Por quadro · preparação {0:0.00} ms, espera de tradução {1:0.00} ms, espera da GPU {2:0.00} ms, espera de pipeline {3:0.00} ms" +
                Environment.NewLine + "GPU · {4}" +
                Environment.NewLine + "Streaming · {5} pedidos concluídos, {6:0.0} ms de leitura, {7:0.0} ms de descompressão e {8:0.0} ms acumulados em filas",
                work.Sum(window => window.PrepUs) / count / 1000.0,
                work.Sum(window => window.TranslateWaitUs) / count / 1000.0,
                work.Sum(window => window.GpuWaitUs) / count / 1000.0,
                work.Sum(window => window.PsoWaitUs) / count / 1000.0,
                gpuSampleUs > 0 ? String.Format("{0:0.0}% de ocupação estimada das filas ({1:0.00} ms por quadro)",
                    100.0 * gpuBusyUs / gpuSampleUs, gpuBusyUs / count / 1000.0) : "ocupação indisponível",
                work.Sum(window => window.StorageRequests), work.Sum(window => window.StorageReadUs) / 1000.0,
                work.Sum(window => window.StorageDecodeUs) / 1000.0, work.Sum(window => window.StorageQueueUs) / 1000.0);
        }
    }

    internal sealed class TransitionObservation
    {
        public long Id, FirstIntervalUs, PeakUs, PrepUs, TranslateWaitUs, GpuWaitUs, PsoWaitUs;
        public long StorageRequests, StorageReadUs, StorageDecodeUs, StorageQueueUs, ExposureStableMs = -1, FsrResets, InvalidExposure;
        public long? VisualMs;
        public bool Complete;
        public string Kind;

        public TransitionObservation Copy() { return (TransitionObservation)MemberwiseClone(); }

        public string Summary
        {
            get
            {
                string name = Kind == "first_world" ? "Primeira entrada no mundo" :
                    Kind == "pause_resume" ? "Retorno da pausa" : "Retorno de carregamento";
                return String.Format("{0} · primeiro intervalo {1:0.0} ms{2}{3}",
                    name, FirstIntervalUs / 1000.0,
                    PeakUs > 0 ? String.Format(" · pico {0:0.0} ms", PeakUs / 1000.0) : "",
                    VisualMs.HasValue ? String.Format(" · visual em {0:0.00} s", VisualMs.Value / 1000.0) : "");
            }
        }

        public string Details
        {
            get
            {
                if (PeakUs == 0) return Summary;
                return Summary + Environment.NewLine + String.Format(
                    "No quadro mais lento · preparo {0:0.0} ms, espera de tradução {1:0.0} ms, espera da GPU {2:0.0} ms, espera de pipeline {3:0.0} ms. " +
                    "Streaming · {4} conclusões, leitura {5:0.0} ms, descompressão {6:0.0} ms, filas {7:0.0} ms.",
                    PrepUs / 1000.0, TranslateWaitUs / 1000.0, GpuWaitUs / 1000.0, PsoWaitUs / 1000.0,
                    StorageRequests, StorageReadUs / 1000.0, StorageDecodeUs / 1000.0, StorageQueueUs / 1000.0) +
                    Environment.NewLine + String.Format("FSR · {0} resets de histórico, {1} amostras de pré-exposição inválida. {2}.",
                        FsrResets, InvalidExposure, ExposureStableMs >= 0 && Complete
                            ? String.Format("Pré-exposição estável a partir de {0:0.00} s", ExposureStableMs / 1000.0)
                            : "Estabilidade da pré-exposição sem confirmação na amostra");
            }
        }
    }

    internal sealed class TelemetryView
    {
        public FrameSample Last;
        public int Vram, Budget, AliasPool;
        public int? SystemBudget;
        public bool ConfirmedNoGeneration, GenerationEnabled, WriteError;
        public string GenerationBackend;
        public double? StartupSeconds;
        public int? PipelinesReused, SpeculativeDeferred, UnseenGraphicsDeferred, PipelineReplayMs, DrawDistancePercent;
        public long? StartupQueueHandled, FreshPipelines, LoadedBlobs, SkippedWithBlob, ManifestSkipped, ManifestEntries;
        public string RenderResolution, OutputResolution;
        public bool ActualRender;
        public TransitionObservation FirstWorld, LastTransition;

        public string StartupSummary
        {
            get
            {
                if (!StartupSeconds.HasValue) return null;
                string counts = FreshPipelines.HasValue && LoadedBlobs.HasValue
                    ? String.Format(" · {0} compilados, {1} blobs aceitos, {2} via manifesto", FreshPipelines, LoadedBlobs, ManifestSkipped ?? 0)
                    : StartupQueueHandled.HasValue ? String.Format(" · {0} itens atendidos", StartupQueueHandled) : "";
                return String.Format("Pipelines prontos em {0:0.0} s{1}", StartupSeconds, counts);
            }
        }

        public string RenderSummary
        {
            get {
                return RenderResolution == null ? null : (ActualRender ? "Render " : "Render máximo informado ") +
                    RenderResolution + " · Saída " + OutputResolution + " · FSR";
            }
        }
    }

    internal sealed class Telemetry
    {
        private static readonly Regex Frames = new Regex(@"larp_gpu::host: ([0-9.]+) fps, ([0-9.]+) ms/frame .*?, (\d+) draws/frame", RegexOptions.CultureInvariant);
        private static readonly Regex SlowFrames = new Regex(@"times between presents over (\d+) frames: .*?95th percentile ([0-9.]+)", RegexOptions.CultureInvariant);
        private static readonly Regex P99 = new Regex(@"\b99th(?: percentile)? ([0-9.]+)", RegexOptions.CultureInvariant);
        private static readonly Regex Longest = new Regex(@"\blongest ([0-9.]+)(?: ms)?;", RegexOptions.CultureInvariant);
        private static readonly Regex FrameBudget = new Regex(@"\bover_28_budget=(\d+) peak_us=(\d+)(?:\s|$)", RegexOptions.CultureInvariant);
        private static readonly Regex FrameFloor = new Regex(@"\bover_26_budget=(\d+)(?:\s|$)", RegexOptions.CultureInvariant);
        private static readonly Regex FrameWindow = new Regex(@"total interval (\d+) us", RegexOptions.CultureInvariant);
        private static readonly Regex WindowDraws = new Regex(@"\bdraws_per_frame=(\d+)(?:\s|$)", RegexOptions.CultureInvariant);
        private static readonly Regex Memory = new Regex(@"card memory summary.*?\bcard_mb=(\d+) budget_mb=(\d+)(?: system_budget_mb=(\d+))?", RegexOptions.CultureInvariant);
        private static readonly Regex Alias = new Regex(@"\bAliasPool (\d+)", RegexOptions.CultureInvariant);
        private static readonly Regex Replay = new Regex(@"\bcached_before_queue=(\d+) speculative_quads_deferred=(\d+)(?: unseen_graphics_deferred=(\d+))?", RegexOptions.CultureInvariant);
        private static readonly Regex ReplayTime = new Regex(@"\bwithout_a_stored_shader=\d+ ms=(\d+)", RegexOptions.CultureInvariant);
        private static readonly Regex Detail = new Regex(@"Radeon City 30 fps: draw distance (\d+)%", RegexOptions.CultureInvariant);
        private static readonly Regex NumericField = new Regex(@"\b([a-z_]+)=(-?\d+)(?=\s|$)", RegexOptions.CultureInvariant);
        private static readonly Regex TransitionKind = new Regex("\\bkind=\"?(first_world|pause_resume|loading_return)\"?(?=\\s|$)", RegexOptions.CultureInvariant);
        private static readonly Regex UpscaleSize = new Regex(@"max_render=(\d+x\d+) max_upscale=(\d+x\d+)", RegexOptions.CultureInvariant);
        public const int CityDrawThreshold = 1000;

        private readonly object gate = new object();
        private readonly Queue<FrameSample> samples = new Queue<FrameSample>();
        private readonly Queue<MemorySample> memorySamples = new Queue<MemorySample>();
        private readonly TelemetryView state = new TelemetryView();
        private FrameIntervals pendingIntervals;
        private DateTime pendingTime;
        private DateTime? runtimeStarted;

        private struct MemorySample
        {
            internal DateTime Time;
            internal long CardMiB;
            internal long? DxgiHeadroomMiB;
        }

        // The session writes every line to disk. Only these records can update the live view.
        private static readonly string[] LiveMarkers = {
            "INFO vodka: vodka build build=", "pipelines: startup queue drained", "pipeline warm manifest:",
            "Radeon City FSR: submitted render dimensions", "FSR: the title's upscaler context made",
            "Radeon City transition:", "cached_before_queue=", "Radeon City 30 fps:",
            GpuPassTimings.Marker, " draws/frame", "times between presents over ", "card memory summary",
            "streaming budget:", "AliasPool "
        };

        private static bool CanUpdateLiveView(string line)
        {
            foreach (string marker in LiveMarkers)
                if (line.IndexOf(marker, StringComparison.Ordinal) >= 0) return true;

            return line.StartsWith("settings ", StringComparison.Ordinal) ||
                line.IndexOf("frame generation", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public void Ingest(string line, DateTime now)
        {
            if (!CanUpdateLiveView(line)) return;

            int timeEnd = line.IndexOf(' ');
            DateTime recorded;
            if (timeEnd >= 20 && timeEnd <= 30 && line[10] == 'T' && line[timeEnd - 1] == 'Z' &&
                DateTime.TryParse(line.Substring(0, timeEnd), CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out recorded))
                now = recorded;
            lock (gate)
            {
                if (!runtimeStarted.HasValue && line.Contains("INFO vodka: vodka build build=")) runtimeStarted = now;
                if (line.Contains("pipelines: startup queue drained") && !state.StartupQueueHandled.HasValue)
                {
                    if (runtimeStarted.HasValue) state.StartupSeconds = Math.Max(0, (now - runtimeStarted.Value).TotalSeconds);
                    var fields = ReadFields(line);
                    state.StartupQueueHandled = Field(fields, "made");
                    state.FreshPipelines = Field(fields, "compiled_fresh");
                    state.LoadedBlobs = Field(fields, "loaded_from_blob");
                    state.SkippedWithBlob = Field(fields, "skipped_with_blob");
                    state.ManifestSkipped = Field(fields, "manifest_skipped");
                }
                if (line.Contains("pipeline warm manifest:") && (line.Contains("loaded,") || line.Contains("no entries")))
                    state.ManifestEntries = Field(ReadFields(line), "entries");
                if (line.Contains("Radeon City FSR: submitted render dimensions"))
                {
                    var fields = ReadFields(line);
                    long renderWidth = Field(fields, "render_width").GetValueOrDefault();
                    long renderHeight = Field(fields, "render_height").GetValueOrDefault();
                    long outputWidth = Field(fields, "output_width").GetValueOrDefault();
                    long outputHeight = Field(fields, "output_height").GetValueOrDefault();
                    if (renderWidth > 0 && renderHeight > 0 && outputWidth > 0 && outputHeight > 0)
                    {
                        state.RenderResolution = renderWidth + "×" + renderHeight;
                        state.OutputResolution = outputWidth + "×" + outputHeight;
                        state.ActualRender = true;
                    }
                }
                if (!state.ActualRender && line.Contains("FSR: the title's upscaler context made"))
                {
                    var sizes = UpscaleSize.Match(line);
                    if (sizes.Success)
                    {
                        state.RenderResolution = sizes.Groups[1].Value.Replace('x', '×');
                        state.OutputResolution = sizes.Groups[2].Value.Replace('x', '×');
                    }
                }
                if (line.Contains("Radeon City transition:")) ReadTransition(line);
                if (line.Contains("cached_before_queue="))
                {
                    var replay = Replay.Match(line);
                    if (replay.Success)
                    {
                        state.PipelinesReused = Int32.Parse(replay.Groups[1].Value, CultureInfo.InvariantCulture);
                        state.SpeculativeDeferred = Int32.Parse(replay.Groups[2].Value, CultureInfo.InvariantCulture);
                        if (replay.Groups[3].Success)
                            state.UnseenGraphicsDeferred = Int32.Parse(replay.Groups[3].Value, CultureInfo.InvariantCulture);
                        var time = ReplayTime.Match(line);
                        if (time.Success) state.PipelineReplayMs = Int32.Parse(time.Groups[1].Value, CultureInfo.InvariantCulture);
                    }
                }
                if (line.Contains("Radeon City 30 fps:"))
                {
                    var detail = Detail.Match(line);
                    if (detail.Success) state.DrawDistancePercent = Int32.Parse(detail.Groups[1].Value, CultureInfo.InvariantCulture);
                }

                if (line.IndexOf("frame generation off at the start", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (line.StartsWith("settings ", StringComparison.Ordinal) &&
                     line.Contains("; fixed by the environment: ") &&
                     line.Contains("frame_generation=0 (LARP_FRAME_GENERATION)")))
                    state.ConfirmedNoGeneration = true;
                if (line.IndexOf("FSR frame generation: on", StringComparison.OrdinalIgnoreCase) >= 0)
                    state.GenerationBackend = "FSR";
                else if (line.IndexOf("XeSS frame generation: generating", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    line.IndexOf("failed", StringComparison.OrdinalIgnoreCase) < 0)
                    state.GenerationBackend = "XeSS";
                state.GenerationEnabled = state.GenerationBackend != null;

                if (line.Contains(GpuPassTimings.Marker))
                {
                    var last = state.Last;
                    if (last != null && last.Intervals != null && now >= last.Time && (now - last.Time).TotalSeconds < 2)
                        last.Intervals.GpuPasses = GpuPassTimings.Read(line, last.Intervals.Count);
                    return;
                }

                var matches = Frames.Match(line);
                if (matches.Success)
                {
                    bool intervalMatches = now >= pendingTime && (now - pendingTime).TotalSeconds < 2;
                    var sample = new FrameSample {
                        Time = now, Fps = Number(matches.Groups[1].Value), FrameMs = Number(matches.Groups[2].Value),
                        Draws = Int32.Parse(matches.Groups[3].Value, CultureInfo.InvariantCulture),
                        Intervals = intervalMatches ? pendingIntervals : null
                    };
                    pendingIntervals = null;
                    state.Last = sample;
                    samples.Enqueue(sample);
                    while (samples.Count > 360) samples.Dequeue();
                    return;
                }

                matches = SlowFrames.Match(line);
                if (matches.Success)
                {
                    var intervals = new FrameIntervals {
                        Count = Int32.Parse(matches.Groups[1].Value, CultureInfo.InvariantCulture),
                        P95Ms = Number(matches.Groups[2].Value)
                    };
                    var percentile = P99.Match(line);
                    if (percentile.Success) intervals.P99Ms = Number(percentile.Groups[1].Value);
                    var longest = Longest.Match(line);
                    if (longest.Success)
                    {
                        double ms = Number(longest.Groups[1].Value);
                        if (ms <= Int32.MaxValue / 1000.0) intervals.PeakUs = (int)Math.Round(ms * 1000);
                    }
                    var budget = FrameBudget.Match(line);
                    int late, peak;
                    if (budget.Success && Int32.TryParse(budget.Groups[1].Value, out late) && late <= intervals.Count &&
                        Int32.TryParse(budget.Groups[2].Value, out peak) && peak > 0 && (late == 0) == (peak <= 1000000 / 28))
                    {
                        intervals.PeakUs = peak;
                        var floor = FrameFloor.Match(line);
                        int late26;
                        if (floor.Success && Int32.TryParse(floor.Groups[1].Value, out late26) &&
                            late26 <= late && (late26 == 0) == (peak <= 1000000 / 26))
                            intervals.Over26Budget = late26;
                    }
                    var windowDraws = WindowDraws.Match(line);
                    int draws;
                    if (windowDraws.Success && Int32.TryParse(windowDraws.Groups[1].Value, out draws))
                        intervals.Draws = draws;

                    // Sherex 2.5.28 logs this interval over several seconds and its FPS line over a shorter sample.
                    var window = FrameWindow.Match(line);
                    long totalUs;
                    if (window.Success && (longest.Success || intervals.Draws.HasValue) &&
                        Int64.TryParse(window.Groups[1].Value, out totalUs) && totalUs > 0 && intervals.Count > 0)
                    {
                        intervals.Seconds = totalUs / 1000000.0;
                        intervals.Fps = intervals.Count / intervals.Seconds.Value;
                    }
                    if (line.Contains(" menu_frames="))
                    {
                        var fields = ReadFields(line);
                        var work = new WindowWork {
                            MenuFrames = Required(fields, "menu_frames"), PrepUs = Required(fields, "prep_us"),
                            TranslateWaitUs = Required(fields, "translate_wait_us"), GpuWaitUs = Required(fields, "gpu_wait_us"),
                            PsoWaitUs = Required(fields, "pso_wait_us"), GpuBusyUs = Required(fields, "gpu_busy_us"),
                            GpuSampleUs = Required(fields, "gpu_sample_us"), StorageRequests = Required(fields, "storage_requests"),
                            StorageReadUs = Required(fields, "storage_read_us"), StorageDecodeUs = Required(fields, "storage_decode_us"),
                            StorageQueueUs = Required(fields, "storage_queue_us")
                        };
                        if (work.MenuFrames <= intervals.Count && work.GpuBusyUs <= work.GpuSampleUs) intervals.Work = work;
                    }
                    pendingIntervals = intervals;
                    pendingTime = now;
                    return;
                }

                matches = Memory.Match(line);
                if (!matches.Success)
                {
                    if (line.Contains("streaming budget:"))
                    {
                        var fields = ReadFields(line);
                        long? card = Field(fields, "card_mb");
                        if (card.HasValue) RecordMemory(now, card.Value, Field(fields, "system_mb"));
                    }
                    return;
                }
                state.Vram = Int32.Parse(matches.Groups[1].Value, CultureInfo.InvariantCulture);
                state.Budget = Int32.Parse(matches.Groups[2].Value, CultureInfo.InvariantCulture);
                int system;
                state.SystemBudget = Int32.TryParse(matches.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out system) && system > 0
                    ? (int?)system : null;
                RecordMemory(now, state.Vram, state.SystemBudget);
                matches = Alias.Match(line);
                state.AliasPool = matches.Success ? Int32.Parse(matches.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
            }
        }

        private void RecordMemory(DateTime time, long cardMiB, long? systemMiB)
        {
            memorySamples.Enqueue(new MemorySample {
                Time = time, CardMiB = cardMiB,
                DxgiHeadroomMiB = systemMiB > 0 ? systemMiB - cardMiB : null
            });
            while (memorySamples.Count > 360) memorySamples.Dequeue();
        }

        private void ReadTransition(string line)
        {
            var fields = ReadFields(line);
            long id = Required(fields, "id");
            if (id == 0) return;
            if (line.Contains("first frame in the world"))
            {
                var kind = TransitionKind.Match(line);
                if (!kind.Success) return;
                state.LastTransition = new TransitionObservation {
                    Id = id, Kind = kind.Groups[1].Value, FirstIntervalUs = Required(fields, "first_interval_us")
                };
                if (state.LastTransition.Kind == "first_world") state.FirstWorld = state.LastTransition;
            }
            var current = state.LastTransition;
            if (current == null || current.Id != id) return;
            if (line.Contains("visual confirmed")) current.VisualMs = Field(fields, "visual_ms");
            if (!line.Contains("sampled after returning")) return;
            current.Complete = line.Contains("complete=true");
            current.PeakUs = Required(fields, "peak_us");
            current.PrepUs = Required(fields, "prep_us");
            current.TranslateWaitUs = Required(fields, "translate_wait_us");
            current.GpuWaitUs = Required(fields, "gpu_wait_us");
            current.PsoWaitUs = Required(fields, "pso_wait_us");
            current.StorageRequests = Required(fields, "storage_requests");
            current.StorageReadUs = Required(fields, "storage_read_us");
            current.StorageDecodeUs = Required(fields, "storage_decode_us");
            current.StorageQueueUs = Required(fields, "storage_queue_us");
            current.ExposureStableMs = Field(fields, "pre_exposure_stable_ms") ?? -1;
            current.FsrResets = Required(fields, "fsr_resets");
            current.InvalidExposure = Required(fields, "fsr_invalid");
        }

        private static Dictionary<string, long> ReadFields(string line)
        {
            var fields = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (Match match in NumericField.Matches(line))
            {
                long value;
                if (Int64.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                    fields[match.Groups[1].Value] = value;
            }
            return fields;
        }

        private static long? Field(Dictionary<string, long> fields, string name)
        {
            long value;
            return fields.TryGetValue(name, out value) ? (long?)value : null;
        }

        private static long Required(Dictionary<string, long> fields, string name) { return Field(fields, name).GetValueOrDefault(); }

        public void MarkWriteError() { lock (gate) state.WriteError = true; }

        public TelemetryView Snapshot()
        {
            lock (gate)
                return new TelemetryView {
                    Last = state.Last, Vram = state.Vram, Budget = state.Budget, SystemBudget = state.SystemBudget, AliasPool = state.AliasPool,
                    ConfirmedNoGeneration = state.ConfirmedNoGeneration, GenerationEnabled = state.GenerationEnabled,
                    GenerationBackend = state.GenerationBackend, WriteError = state.WriteError,
                    StartupSeconds = state.StartupSeconds, PipelinesReused = state.PipelinesReused,
                    SpeculativeDeferred = state.SpeculativeDeferred, UnseenGraphicsDeferred = state.UnseenGraphicsDeferred,
                    PipelineReplayMs = state.PipelineReplayMs, DrawDistancePercent = state.DrawDistancePercent,
                    StartupQueueHandled = state.StartupQueueHandled, FreshPipelines = state.FreshPipelines, LoadedBlobs = state.LoadedBlobs,
                    SkippedWithBlob = state.SkippedWithBlob, ManifestSkipped = state.ManifestSkipped, ManifestEntries = state.ManifestEntries,
                    RenderResolution = state.RenderResolution, OutputResolution = state.OutputResolution, ActualRender = state.ActualRender,
                    FirstWorld = state.FirstWorld == null ? null : state.FirstWorld.Copy(),
                    LastTransition = state.LastTransition == null ? null : state.LastTransition.Copy()
                };
        }

        public BenchmarkResult Evaluate(DateTime begin, DateTime end, bool generationRequested = false,
            bool limit30 = true, bool requireFloor = false, bool scene = false)
        {
            lock (gate)
            {
                var observed = samples.Where(sample => sample.Time >= begin && sample.Time < end &&
                    (sample.Intervals == null || !sample.Intervals.Seconds.HasValue ||
                        (sample.Time - begin).TotalSeconds >= sample.Intervals.Seconds.Value)).ToArray();
                int menu = observed.Count(HasMenu);
                var city = observed.Where(sample => scene || (!HasMenu(sample) && sample.WindowDraws >= CityDrawThreshold))
                    .OrderBy(sample => sample.WindowFps).ToArray();
                var timed = city.Where(sample => sample.Intervals != null).ToArray();
                var withWork = timed.Where(sample => sample.Intervals.Work != null).ToArray();
                var worst = withWork.OrderByDescending(sample => sample.Intervals.P95Ms).FirstOrDefault();
                double median = city.Length == 0 ? 0 : (city[(city.Length - 1) / 2].WindowFps + city[city.Length / 2].WindowFps) / 2;
                double? p95 = timed.Length == 0 ? (double?)null : timed.Max(sample => sample.Intervals.P95Ms);
                int hits = timed.Count(sample => sample.WindowFps >= 29.5 && sample.Intervals.P95Ms <= 38.5);
                bool hasFloor = city.Length > 0 && timed.Length == city.Length && timed.All(sample => sample.Intervals.Over26Budget.HasValue);
                long frames = timed.Sum(sample => (long)sample.Intervals.Count);
                long? late26 = hasFloor ? timed.Sum(sample => (long?)sample.Intervals.Over26Budget.Value) : null;
                double? lowestFps = city.Length == 0 ? (double?)null : city[0].WindowFps;
                bool sustained = observed.Length >= 10 && city.Length >= 10 && timed.Length == city.Length &&
                    city.Max(s => s.Time).Subtract(city.Min(s => s.Time)).TotalSeconds >= 45;
                bool valid = !scene && sustained && !generationRequested && state.ConfirmedNoGeneration && !state.GenerationEnabled &&
                    (!limit30 || !requireFloor || hasFloor);
                bool pass30 = median >= 29.7 && hits >= Math.Ceiling(city.Length * .90) && lowestFps >= 26 &&
                    (!hasFloor || late26 * 20 <= frames);
                var memory = memorySamples.Where(sample => sample.Time >= begin && sample.Time < end).ToArray();
                var captured = timed.Where(frame => !HasMenu(frame) &&
                    (frame.Intervals.Work == null || frame.Intervals.Work.PsoWaitUs == 0));
                return new BenchmarkResult {
                    Scene = scene, SampleCount = city.Length, Observed = observed.Length, MenuWindows = menu,
                    Under26Windows = city.Count(sample => sample.WindowFps < 26), Median = median, WorstWindowP95 = p95,
                    WorstWindowP99 = timed.Max(sample => sample.Intervals.P99Ms),
                    LowestWindowFps = lowestFps,
                    PeakVramMiB = memory.Select(sample => (long?)sample.CardMiB).Max(),
                    MinDxgiHeadroomMiB = memory.Select(sample => sample.DxgiHeadroomMiB).Min(),
                    WindowDetails = String.Join(Environment.NewLine, city.OrderBy(sample => sample.Time)
                        .Select(sample => String.Format(CultureInfo.InvariantCulture, "{0:0.000} s desde o início · {1:0.0} FPS · p95 {2} ms · p99 {3} ms",
                            (sample.Time - begin).TotalSeconds, sample.WindowFps, Metric(sample.Intervals == null ? null : (double?)sample.Intervals.P95Ms),
                            Metric(sample.Intervals == null ? null : sample.Intervals.P99Ms)))),
                    FrameCount = timed.Length > 0 ? (long?)frames : null,
                    Over26Budget = late26, PeakIntervalUs = timed.Length > 0 ? timed.Max(sample => sample.Intervals.PeakUs) : null,
                    Hits = hits, NativeConfirmed = state.ConfirmedNoGeneration && !state.GenerationEnabled,
                    GenerationRequested = generationRequested, GenerationBackend = state.GenerationBackend,
                    Limit30 = limit30, Valid = valid, Pass = valid && (limit30 ? pass30 : median >= 40),
                    WorkWindows = withWork.Length, WorkSummary = WindowWork.Describe(withWork),
                    GpuPassSummary = GpuPassTimings.Describe(captured),
                    WorstWorkSummary = worst == null ? null : String.Format("Janela com p95 de {0:0.0} ms" + Environment.NewLine + "{1}",
                        worst.Intervals.P95Ms, WindowWork.Describe(new[] { worst }))
                };
            }
        }

        private static string Metric(double? value)
        {
            return value.HasValue ? value.Value.ToString("0.0", CultureInfo.InvariantCulture) : "—";
        }

        private static bool HasMenu(FrameSample sample)
        {
            return sample.Intervals != null && sample.Intervals.Work != null && sample.Intervals.Work.MenuFrames > 0;
        }

        private static double Number(string value) { return Double.Parse(value, CultureInfo.InvariantCulture); }
    }

    internal sealed class BenchmarkResult
    {
        public int SampleCount, Observed, Hits, MenuWindows, WorkWindows, Under26Windows;
        public double Median;
        public double? WorstWindowP95, WorstWindowP99, LowestWindowFps;
        public long? FrameCount, Over26Budget, PeakVramMiB, MinDxgiHeadroomMiB;
        public int? PeakIntervalUs;
        public bool NativeConfirmed, Valid, Pass, Limit30, Scene;
        public bool GenerationRequested;
        public string GenerationBackend;
        public string WorkSummary, WorstWorkSummary, GpuPassSummary, WindowDetails;

        public string Verdict
        {
            get
            {
                if (GenerationRequested) return GenerationBackend == null ? "Geração solicitada · ativação sem confirmação no log" :
                    "Teste com geração " + GenerationBackend + " · sem classificação de FPS renderizados";
                if (!NativeConfirmed) return "Inconclusivo · geração de quadros não confirmada como desligada";
                if (Scene) return SampleCount > 0 ? "Medição de cena registrada" : "Sem janelas de apresentação no trecho";
                if (!Valid) return "Inconclusivo · poucas amostras em direção ou dados incompletos";
                if (!Limit30) return Pass ? "Mediana de 40 FPS atingida neste trajeto" : "Mediana abaixo de 40 FPS neste trajeto";
                return Pass ? (Over26Budget.HasValue ? "Meta de 30 FPS atingida neste trajeto" :
                    "Meta de FPS atingida com medição parcial do piso") : "Abaixo da meta neste trajeto";
            }
        }
    }
}
