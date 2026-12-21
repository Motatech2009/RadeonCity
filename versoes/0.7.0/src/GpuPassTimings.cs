using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace RadeonCity
{
    internal sealed class GpuPassTimings
    {
        internal const string Marker = "the card's time by what ran (LARP_CARD_TIMES)";
        private const string Decimal = @"[0-9]+(?:\.[0-9]+)?";
        private static readonly Regex Report = new Regex(
            Regex.Escape(Marker) + @", per frame over (\d+) frames: graphics queue (" + Decimal +
            @") ms in \d+ kinds, compute queue (" + Decimal + @") ms in \d+ kinds, (" + Decimal +
            @") marks not taken \(list full\); the heaviest as ms a frame \(stretches a frame, the longest stretch in ms\): (.*?); " +
            @"the draws of all pipelines by their last stage's program \(the pixel program where there is one\), the heaviest thirty of \d+ as ms a frame: (.*)$",
            RegexOptions.CultureInvariant);
        private static readonly Regex Pass = new Regex(@"^(.+) (" + Decimal + @") \(" + Decimal + ", " + Decimal + @"\)$", RegexOptions.CultureInvariant);
        private static readonly Regex Draw = new Regex(@"^(.+) (" + Decimal + @")$", RegexOptions.CultureInvariant);

        private readonly int frames;
        private readonly double graphicsMs, computeMs, droppedMarks;
        private readonly Timing[] passes, lastShaders;

        private sealed class Timing
        {
            public readonly string Name;
            public readonly double Ms;
            public Timing(string name, double ms) { Name = name; Ms = ms; }
        }

        private GpuPassTimings(int frames, double graphicsMs, double computeMs, double droppedMarks, Timing[] passes, Timing[] lastShaders)
        {
            this.frames = frames;
            this.graphicsMs = graphicsMs;
            this.computeMs = computeMs;
            this.droppedMarks = droppedMarks;
            this.passes = passes;
            this.lastShaders = lastShaders;
        }

        public static GpuPassTimings Read(string line, int frameIntervals)
        {
            var match = Report.Match(line);
            int count;
            if (!match.Success || !Int32.TryParse(match.Groups[1].Value, out count) || count <= 0 ||
                Math.Abs((long)count - frameIntervals) > 1)
                return null;
            return new GpuPassTimings(count, Number(match.Groups[2].Value), Number(match.Groups[3].Value),
                Number(match.Groups[4].Value), Parse(match.Groups[5].Value, Pass), Parse(match.Groups[6].Value, Draw));
        }

        private static Timing[] Parse(string text, Regex pattern)
        {
            return text.Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries)
                .Select(entry => pattern.Match(entry)).Where(match => match.Success)
                .Select(match => new Timing(match.Groups[1].Value, Number(match.Groups[2].Value))).ToArray();
        }

        public static string Describe(IEnumerable<FrameSample> city)
        {
            var windows = city.Select(frame => frame.Intervals.GpuPasses).Where(timing => timing != null).ToArray();
            if (windows.Length == 0) return null;
            double count = windows.Sum(window => (long)window.frames);
            var lines = new List<string> {
                String.Format("Etapas da GPU em {0} janelas da cidade sem espera de pipeline", windows.Length),
                String.Format("Por quadro · fila gráfica {0:0.00} ms · fila compute {1:0.00} ms · marcas omitidas {2:0.00}",
                    windows.Sum(window => window.frames * window.graphicsMs) / count,
                    windows.Sum(window => window.frames * window.computeMs) / count,
                    windows.Sum(window => window.frames * window.droppedMarks) / count),
                "As filas podem se sobrepor. Os tempos entre marcas incluem comandos e esperas daquele trecho.",
                "Maior tempo registrado por trecho de fila"
            };
            lines.AddRange(Rank(windows, count, window => window.passes));
            lines.Add("Maior tempo registrado em desenhos agrupados pelo último shader");
            lines.AddRange(Rank(windows, count, window => window.lastShaders));
            return String.Join(Environment.NewLine, lines);
        }

        private static IEnumerable<string> Rank(GpuPassTimings[] windows, double frameCount, Func<GpuPassTimings, Timing[]> select)
        {
            return windows.SelectMany(window => select(window).Select(timing => new Timing(timing.Name, timing.Ms * window.frames)))
                .GroupBy(timing => timing.Name, StringComparer.Ordinal)
                .Select(group => new { Name = group.Key, Ms = group.Sum(timing => timing.Ms) / frameCount, Windows = group.Count() })
                .OrderByDescending(timing => timing.Ms).Take(10)
                .Select(timing => String.Format("{0:0.000} ms/quadro · {1}/{2} janelas · {3}", timing.Ms, timing.Windows, windows.Length, timing.Name));
        }

        private static double Number(string value) { return Double.Parse(value, CultureInfo.InvariantCulture); }
    }
}
