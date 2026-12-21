using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace RadeonCity
{
    internal static class Tests
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "fixture-child")
            {
                Console.WriteLine("Fixture: " + Environment.GetEnvironmentVariable("LARP_UPSCALER") + "/" +
                    Environment.GetEnvironmentVariable("LARP_UPSCALER_SCALE") + "/" +
                    Environment.GetEnvironmentVariable("LARP_FRAME_GENERATION") + "/" +
                    Environment.GetEnvironmentVariable("LARP_ALIAS_OVERLAP_LIMIT"));
                Console.WriteLine("settings       test.ini: 1 of 50 options set: frame_generation=4x; fixed by the environment: frame_generation=0 (LARP_FRAME_GENERATION)");
                Console.Error.WriteLine("INFO larp_gpu::host: 30.0 fps, 33.3 ms/frame (3.6 ms preparing), 3200 draws/frame;");
                return 17;
            }
            try
            {
                string work = Path.GetFullPath(args[0]);
                Directory.CreateDirectory(work);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var installation = new Installation();
                TestBenchmark();
                TestOfficialBenchmark();
                TestWindowDiagnostics();
                TestGpuPassCapture();
                TestPreferencesMigration();
                TestLaunch(installation, work);
                TestSherex2428(installation, work);
                TestCaches(work);
                TestLiveLog();
                SaveTransferTests.Main(new[] { Directory.CreateDirectory(Path.Combine(work, "saves fixture")).FullName }.Concat(args.Skip(1)).ToArray());
                ModsTests.Main(new[] { Directory.CreateDirectory(Path.Combine(work, "mods fixture")).FullName });
                RuntimeDownloadFixture.Main(new[] { Directory.CreateDirectory(Path.Combine(work, "download fixture")).FullName });
                using (var form = new LauncherForm(installation, new RadeonHardware("AMD Radeon RX 7600", 8UL << 30, 0x7480)))
                {
                    form.PerformLayout();
                    var fields = Descendants(form).ToArray();
                    Require(fields.OfType<TabControl>().Single().TabPages.Count == 4 &&
                        fields.OfType<Button>().Any(button => button.Name == "PrimaryAction"),
                        "A tela de jogo, o desempenho ou a ação principal estão ausentes.");
                    var tools = fields.OfType<LauncherToolsPage>().Single();
                    var toolButtons = Descendants(tools).OfType<Button>().ToArray();
                    Require(toolButtons.Select(button => button.AccessibleName).SequenceEqual(
                        new[] { "Gerenciar saves", "Gerenciar mods", "Baixar runtime" }),
                        "As três ferramentas precisam estar disponíveis pelo teclado e com rótulos.");
                    tools.SetAvailable(false);
                    Require(toolButtons.All(button => !button.Enabled), "Ferramentas disponíveis durante sessão.");
                    tools.SetAvailable(true);
                    Require(toolButtons.All(button => button.Enabled), "Ferramentas não reativadas após sessão.");
                    var modes = fields.OfType<ComboBox>()
                        .Single(field => field.AccessibleName == "Modo do runtime");
                    Require(modes.Items.Cast<string>().SequenceEqual(new[] { "Sherex oficial", "Radeon City" }),
                        "O seletor deve conter apenas Sherex oficial e Radeon City.");
                    Require(fields.OfType<ComboBox>().Single(field => field.AccessibleName == "Trecho do benchmark").Items.Count == 2 &&
                        !fields.OfType<Button>().Single(button => button.AccessibleName == "Iniciar benchmark").Enabled,
                        "O benchmark precisa oferecer dois cenários e aguardar o jogo.");
                }
                using (var editor = new GraphicsForm(GraphicsOptions.FromPreset(Preset.All[0]), RuntimeVariant.RadeonCity))
                {
                    var fields = Descendants(editor).OfType<ComboBox>().ToArray();
                    var upscaler = fields.Single(field => field.AccessibleName == "Reconstrução de imagem");
                    var generation = fields.Single(field => field.AccessibleName == "Geração de quadros");
                    Require(upscaler.SelectedIndex == 1, "O editor não abriu com FSR selecionado.");
                    Require(fields.Single(field => field.AccessibleName == "Proteção de VRAM").SelectedIndex == 0 &&
                        fields.Single(field => field.AccessibleName == "Ajuste automático de detalhe").SelectedIndex == 0,
                        "Os controles de VRAM não abriram no automático.");
                    generation.SelectedIndex = 3;
                    upscaler.SelectedIndex = 2;
                    Require(generation.SelectedIndex == 0 && !generation.Enabled, "TAAU deixou habilitar interpolação incompatível.");
                    upscaler.SelectedIndex = 0;
                    Require(generation.Enabled, "XeSS não reabilitou o seletor.");
                    var textures = fields.Single(field => field.AccessibleName == "Texturas");
                    var near = fields.Single(field => field.AccessibleName == "Texturas perto da câmera");
                    Require(!near.Enabled, "A prioridade de texturas foi habilitada com texturas completas.");
                    textures.SelectedIndex = 1;
                    Require(near.Enabled, "A prioridade de texturas próximas não está disponível a um nível abaixo.");
                }
                Runtime2528Tests.Verify(work);
                UiLayoutTests.Verify(work);
                var detected = RadeonHardware.Detect();
                Console.WriteLine("Interface construída. Adaptador detectado: " + (detected == null ? "indisponível no ambiente de teste" : detected.Label));
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (var descendant in Descendants(child)) yield return descendant;
            }
        }

        private static void TestBenchmark()
        {
            var now = DateTime.UtcNow;
            var telemetry = new Telemetry();
            telemetry.Ingest("dlss frame generation off at the start; changed in the layer's menu", now);
            for (int i = 0; i < 12; i++) Feed(telemetry, now.AddSeconds(i * 5), 60.0, 11, 17.0);
            Require(!telemetry.Evaluate(now, now.AddSeconds(60)).Valid, "O menu contaminou a medição.");

            var city = now.AddMinutes(2);
            for (int i = 0; i < 12; i++) Feed(telemetry, city.AddSeconds(i * 5), 11.6, 3530, 98.0);
            var low = telemetry.Evaluate(city, city.AddSeconds(60));
            Require(low.Valid && !low.Pass && low.Median == 11.6 && low.WorstWindowP95 == 98, "O resultado de 11,6 FPS está errado.");

            var stable = city.AddMinutes(2);
            for (int i = 0; i < 12; i++) Feed(telemetry, stable.AddSeconds(i * 5), 30.0, 3500, 35.2);
            Require(telemetry.Evaluate(stable, stable.AddSeconds(60)).Pass, "O teste estável de 30 FPS foi rejeitado.");
            Require(!telemetry.Evaluate(stable, stable.AddSeconds(60), requireFloor: true).Valid,
                "O log antigo foi aceito como confirmação do piso de 26 FPS.");
            var fpsFloor = stable.AddMinutes(2);
            for (int i = 0; i < 12; i++) Feed(telemetry, fpsFloor.AddSeconds(i * 5), 30.0, 3500, 34.0, i == 7 ? 1 : 0);
            var miss = telemetry.Evaluate(fpsFloor, fpsFloor.AddSeconds(60), requireFloor: true);
            Require(miss.Valid && miss.Pass && miss.Over26Budget == 1 && miss.FrameCount == 1440 && miss.PeakIntervalUs == 38462,
                "Uma queda isolada corrompeu a medição do piso de 26 FPS.");
            var atFloor = fpsFloor.AddMinutes(2);
            for (int i = 0; i < 12; i++) Feed(telemetry, atFloor.AddSeconds(i * 5), 30.0, 3500, 34.0, 0);
            Require(telemetry.Evaluate(atFloor, atFloor.AddSeconds(60), requireFloor: true).Pass,
                "O trecho estável foi rejeitado.");
            Require(!telemetry.Evaluate(atFloor, atFloor.AddSeconds(60), limit30: false).Pass,
                "Uma mediana de 30 FPS foi aceita como folga de 40 FPS.");
            var headroom = atFloor.AddMinutes(2);
            for (int i = 0; i < 12; i++) Feed(telemetry, headroom.AddSeconds(i * 5), 40.1, 3500, 26.0, 0);
            Require(telemetry.Evaluate(headroom, headroom.AddSeconds(60), limit30: false).Pass,
                "A mediana acima de 40 FPS não foi reconhecida.");
            var matchedWindows = headroom.AddMinutes(2);
            for (int i = 0; i < 12; i++) Feed(telemetry, matchedWindows.AddSeconds(i * 5), 12.0, 11, 34.0, 0, 3500);
            var sameWindow = telemetry.Evaluate(matchedWindows, matchedWindows.AddSeconds(60), requireFloor: true);
            Require(sameWindow.Pass && sameWindow.Median == 30.0 && sameWindow.SampleCount == 11 && sameWindow.FrameCount == 1320,
                "O FPS ou os draws de um segundo contaminaram a janela do frametime.");
            var repeatedDrops = matchedWindows.AddMinutes(2);
            for (int i = 0; i < 12; i++) Feed(telemetry, repeatedDrops.AddSeconds(i * 5), 30, 3500, 38, 7, 3500);
            Require(!telemetry.Evaluate(repeatedDrops, repeatedDrops.AddSeconds(60), requireFloor: true).Pass,
                "Uma sessão com mais de 5% dos intervalos acima de 38,462 ms passou pelo piso.");
            var lowWindow = repeatedDrops.AddMinutes(2);
            for (int i = 0; i < 12; i++) Feed(telemetry, lowWindow.AddSeconds(i * 5), i == 7 ? 25 : 30, 3500, 35.0, 0);
            Require(!telemetry.Evaluate(lowWindow, lowWindow.AddSeconds(60), requireFloor: true).Pass,
                "Uma janela inteira de 25 FPS passou pelo piso.");
            telemetry.Ingest("INFO larp_gpu::dlssfg: FSR frame generation: on", stable.AddSeconds(59));
            Require(!telemetry.Evaluate(stable, stable.AddSeconds(60)).Valid, "Geração ativa passou como FPS renderizado.");
            var requested = new Telemetry();
            requested.Ingest("dlss frame generation by XeSS at the start, 1 generated to each frame of the title", now);
            requested.Ingest("WARN XeSS frame generation: generating failed; paused for this frame", now);
            Require(!requested.Snapshot().GenerationEnabled && !requested.Evaluate(now, now.AddMinutes(1), true).Valid,
                "Pedido ou falha de geração reportado como ativação.");
            requested.Ingest("INFO larp_gpu::xefg: XeSS frame generation: generating shown=2", now);
            Require(requested.Snapshot().GenerationBackend == "XeSS" && requested.Evaluate(now, now.AddMinutes(1), true).GenerationBackend == "XeSS",
                "Geração XeSS efetiva não foi reconhecida.");
            Console.WriteLine("Telemetria: 30 FPS, piso de 26, folga de 40 e exclusão de menu e frame gen verificados.");
        }

        private static void Feed(Telemetry telemetry, DateTime when, double fps, int draws, double p95,
            int? overBudget = null, int? windowDraws = null, string diagnostics = "")
        {
            string budget = overBudget.HasValue ? String.Format(CultureInfo.InvariantCulture,
                "; total interval 4000000 us; over_28_budget={0} peak_us={1}", overBudget.Value, overBudget.Value == 0 ? 35714 : 38462) : "";
            if (windowDraws.HasValue) budget += " draws_per_frame=" + windowDraws.Value.ToString(CultureInfo.InvariantCulture);
            if (overBudget.HasValue) budget += " over_26_budget=" + overBudget.Value.ToString(CultureInfo.InvariantCulture);
            telemetry.Ingest(String.Format(CultureInfo.InvariantCulture,
                "INFO larp_gpu::host: times between presents over 120 frames: shortest 15.0, median 25.0, 95th percentile {0}, 99th 35.0{1}{2}",
                p95, budget, diagnostics), when);
            telemetry.Ingest(String.Format(CultureInfo.InvariantCulture,
                "INFO larp_gpu::host: {0} fps, {1:0.0} ms/frame (4.0 ms preparing), {2} draws/frame;", fps, 1000 / fps, draws), when);
        }

        private static void TestOfficialBenchmark()
        {
            var start = DateTime.UtcNow;
            var telemetry = new Telemetry();
            telemetry.Ingest("frame generation off at the start", start);
            for (int i = 1; i <= 3; i++)
            {
                var time = start.AddSeconds(5 * i);
                telemetry.Ingest("INFO larp_gpu::host: times between presents over 120 frames: shortest 33.0 ms, median 33.3, " +
                    "95th percentile 42.0, 99th 85.7, longest 111.6; change from one to the next: median 0.1 ms, " +
                    "95th percentile 35.0, largest 52.0; total interval 5000000 us", time);
                telemetry.Ingest("INFO larp_gpu::host: 31.0 fps, 32.2 ms/frame (4.0 ms preparing), 350 draws/frame;", time);
            }
            telemetry.Ingest("INFO larp_gpu::cardmem: card memory summary card_mb=6220 budget_mb=6250 target_mb=6000", start.AddSeconds(5));
            telemetry.Ingest("INFO larp_gpu::cardmem: streaming budget: percent=35 scene=true card_mb=6190 system_mb=6090", start.AddSeconds(7));
            telemetry.Ingest("INFO larp_gpu::cardmem: card memory summary card_mb=9990 budget_mb=6100", start.AddSeconds(20));

            var city = telemetry.Evaluate(start, start.AddSeconds(18));
            var scene = telemetry.Evaluate(start, start.AddSeconds(18), scene: true);
            Require(city.SampleCount == 0 && scene.SampleCount == 3 && scene.Under26Windows == 3 && scene.Median == 24.0,
                "O FPS precisa usar a duração da mesma janela de apresentações e preservar cenas com poucos draws.");
            Require(scene.WorstWindowP95 == 42.0 && scene.WorstWindowP99 == 85.7 && scene.PeakIntervalUs == 111600 &&
                !scene.Over26Budget.HasValue && scene.WindowDetails.Contains("5.000 s"),
                "O Sherex 2.5.28 deve informar p95, p99 e maior intervalo sem inferir contagem de quadros lentos.");
            Require(scene.PeakVramMiB == 6220 && scene.MinDxgiHeadroomMiB == -100 &&
                !telemetry.Evaluate(start, start.AddSeconds(6), scene: true).MinDxgiHeadroomMiB.HasValue,
                "A VRAM precisa respeitar o trecho e usar DXGI somente onde ele foi medido.");
        }

        private static void TestWindowDiagnostics()
        {
            const string phases = " prep_us=480000 translate_wait_us=60000 gpu_wait_us=100000 pso_wait_us=0" +
                " gpu_busy_us=3600000 gpu_sample_us=4000000 storage_requests=1400 storage_read_us=30000 storage_decode_us=60000 storage_queue_us=6000";
            var start = DateTime.UtcNow;
            var telemetry = new Telemetry();
            telemetry.Ingest("frame generation off at the start", start);
            for (int i = 0; i < 12; i++)
                Feed(telemetry, start.AddSeconds(5 * i), 30, 3500, 34, 0, 3500, " menu_frames=" + (i == 5 ? "1" : "0") + phases);
            var result = telemetry.Evaluate(start, start.AddSeconds(60), requireFloor: true);
            Require(result.Valid && result.SampleCount == 10 && result.MenuWindows == 1 && result.WorkWindows == 10,
                "Uma janela mista de menu entrou no teste ou perdeu sua medição de fases.");
            Require(result.WorkSummary.Contains(90.0.ToString("0.0", CultureInfo.CurrentCulture) + "%") &&
                result.WorkSummary.Contains("14000 pedidos") && result.WorstWorkSummary.Contains("p95"),
                "A ocupação de GPU ou os contadores de streaming foram agregados incorretamente.");
        }

        private static void TestGpuPassCapture()
        {
            const string path = "larp_gpu::cardzones: the card's time by what ran (LARP_CARD_TIMES), per frame over {0} " +
                "frames: graphics queue 26.50 ms in 19 kinds, compute queue 3.40 ms in 5 kinds, 0.0 marks not taken (list full); " +
                "the heaviest as ms a frame (stretches a frame, the longest stretch in ms): {1} 4.000 (12.0, 0.750); " +
                "the draws of all pipelines by their last stage's program (the pixel program where there is one), the heaviest thirty of 5 as ms a frame: ps abcd 2.250";
            const string dispatch = "compute 39f0e9aeb156a61c";
            var telemetry = new Telemetry();
            var start = DateTime.UtcNow;
            Feed(telemetry, start.AddSeconds(5), 30, 4000, 34, 0, 4000, " menu_frames=0");
            telemetry.Ingest(String.Format(CultureInfo.InvariantCulture, path, 120, dispatch), start.AddSeconds(5));
            Feed(telemetry, start.AddSeconds(10), 30, 4000, 34, 0, 4000, " menu_frames=1");
            telemetry.Ingest(String.Format(CultureInfo.InvariantCulture, path, 120, "cs shader_menu"), start.AddSeconds(10));
            Feed(telemetry, start.AddSeconds(15), 30, 4000, 34, 0, 4000, " menu_frames=0 pso_wait_us=50");
            telemetry.Ingest(String.Format(CultureInfo.InvariantCulture, path, 120, "cs shader_loading"), start.AddSeconds(15));
            Feed(telemetry, start.AddSeconds(20), 30, 4000, 34, 0, 4000, " menu_frames=0");
            telemetry.Ingest(String.Format(CultureInfo.InvariantCulture, path, 150, "cs shader_wrong_window"), start.AddSeconds(20));
            string report = telemetry.Evaluate(start, start.AddSeconds(60)).GpuPassSummary;
            Require(report != null && report.Contains(dispatch) && report.Contains("ps abcd") &&
                !report.Contains("cs shader_menu") && !report.Contains("cs shader_loading") &&
                !report.Contains("cs shader_wrong_window"), "A captura atribuiu um custo à janela errada.");
        }

        private static void TestPreferencesMigration()
        {
            foreach (int previousMode in new[] { 2, 3 })
            {
                var custom = GraphicsOptions.FromPreset(Preset.All[0]);
                var prefs = new Preferences { LauncherVersion = "0.5.1", PresetIndex = 5, RuntimeVariant = previousMode, CustomGraphics = custom };
                Installation.MigratePreferences(prefs);
                Require(prefs.RuntimeVariant == (int)RuntimeVariant.RadeonCity && prefs.PresetIndex == Preset.All.Length &&
                    prefs.CustomGraphics == custom, "A migração perdeu a seleção personalizada.");
            }
            var official = new Preferences { RuntimeVariant = 0, PresetIndex = 4, LauncherVersion = "0.5.1" };
            Installation.MigratePreferences(official);
            Require(official.RuntimeVariant == (int)RuntimeVariant.Official && official.PresetIndex == 4,
                "A migração mudou o modo oficial ou a posição do perfil de 80%.");
            var previousCustom = new Preferences {
                LauncherVersion = "0.5.2", PresetIndex = 6, CustomGraphics = GraphicsOptions.FromPreset(Preset.All[4])
            };
            Installation.MigratePreferences(previousCustom);
            Require(previousCustom.PresetIndex == Preset.All.Length && previousCustom.CustomGraphics.DrawPercent == 80,
                "Um perfil novo substituiu o personalizado salvo pelo launcher 0.5.2.");
            var recentCustom = new Preferences { LauncherVersion = "0.5.9", PresetIndex = 8,
                CustomGraphics = GraphicsOptions.FromPreset(Preset.All[5]) };
            Installation.MigratePreferences(recentCustom);
            Require(recentCustom.PresetIndex == Preset.All.Length && recentCustom.CustomGraphics.DrawPercent == 75,
                "A atualização substituiu o perfil personalizado da 0.5.9.");
        }

        private static void TestLaunch(Installation installation, string work)
        {
            string sherex = Path.Combine(work, "fixture Sherex"), game = Path.Combine(work, "fixture Jogo");
            Directory.CreateDirectory(Path.Combine(sherex, "shader-replace-amd-wide"));
            Directory.CreateDirectory(Path.Combine(sherex, "fsr"));
            Directory.CreateDirectory(game);
            var official = Path.Combine(sherex, Installation.RuntimeFile);
            File.WriteAllText(official, "VODKA-BUILD-ID:sherex-amd-1.16.28;");
            foreach (string file in new[] { "amd_fidelityfx_loader_dx12.dll", "amd_fidelityfx_upscaler_dx12.dll" })
                File.WriteAllText(Path.Combine(sherex, "fsr", file), "Fixture");
            File.WriteAllText(Path.Combine(game, Installation.GameFile), "Fixture");
            var gpu = new RadeonHardware("RX 7600", 8UL << 30, 0x7480);
            var graphics = GraphicsOptions.FromPreset(Preset.All[0]);
            Require(LaunchPlan.Validate(sherex, game, graphics).Contains("2.0.28"), "O launcher aceitou a base antiga.");
            File.WriteAllText(official, new string('_', 32760) + "VODKA-BUILD-ID:" + Installation.OfficialBuild + ";");
            Require(LaunchPlan.Validate(sherex, game, graphics) == null && LaunchPlan.Validate(sherex, work, graphics) != null,
                "Validação das pastas falhou.");
            var prefs = new Preferences { Sherex = sherex, Game = game, Limit = true };
            var start = LaunchPlan.Create(installation, graphics, prefs, gpu);
            Require(start.Arguments.Contains("\"" + Path.Combine(game, Installation.GameFile) + "\""), "Caminho com espaço sem aspas.");
            Require(start.Arguments.Contains("--stream-budget 2800 --card-budget 6500"), "Orçamento divergente.");
            Require(start.EnvironmentVariables["LARP_FRAME_RATE"] == "30" && start.EnvironmentVariables["LARP_RT"] == "hardware", "Limite ou RT divergente.");
            Require(start.EnvironmentVariables["LARP_DRAW_SCALE"] == "0.60" &&
                start.EnvironmentVariables["LARP_CROWD_DENSITY"] == "0.50" && start.EnvironmentVariables["LARP_TRAFFIC_DENSITY"] == "0.45",
                "O perfil Cidade perdeu o ajuste para áreas densas.");
            Require(start.EnvironmentVariables["LARP_RESOLUTION"] == "1920x1080" &&
                start.EnvironmentVariables["LARP_UPSCALER_SCALE"] == "0.50" && start.EnvironmentVariables["LARP_TEXTURE_DETAIL"] == "0",
                "O ajuste de densidade alterou a resolução ou as texturas.");
            Require(start.EnvironmentVariables["LARP_DSTORAGE_RAM_MB"] == "0" && start.EnvironmentVariables["LARP_VRAM_RESERVE_PCT"] == "85", "Opções de memória ausentes.");
            Require(start.EnvironmentVariables["LARP_UPSCALER"] == "fsr" && start.EnvironmentVariables["LARP_FSR_VERSION"] == "4" &&
                start.EnvironmentVariables["LARP_POOL_LIMIT"] == "1" && start.EnvironmentVariables["LARP_DETAIL_GOVERNOR"] == "1",
                "O perfil da RX 7600 perdeu o FSR e a proteção de memória da base nova.");
            Require(Preset.All.Select(GraphicsOptions.FromPreset).All(p => p.IsValid() && p.Upscaler == "fsr" && !p.HasGeneration),
                "Os perfis padrão devem funcionar com FSR e sem geração no ZIP oficial.");
            TestCustomGraphics(installation, prefs, gpu);

            start.FileName = Assembly.GetExecutingAssembly().Location;
            start.Arguments = "fixture-child";
            int code = -1;
            using (var done = new ManualResetEvent(false))
            {
                var session = GameSession.Start(start, "Cidade", work, (result, error) => { code = result; done.Set(); });
                Require(done.WaitOne(10000) && code == 17, "Falha ao observar a saída do processo simulado.");
                var view = session.Telemetry.Snapshot();
                Require(view.ConfirmedNoGeneration && view.Last != null && view.Last.Fps == 30.0,
                    "O log do processo simulado não chegou à telemetria.");
                string log = File.ReadAllText(session.LogPath);
                Require(log.Contains("Radeon City " + Installation.Version + " | Perfil: Cidade"), "O log não identifica a versão do perfil.");
                Require(log.Contains("Fixture: fsr/0.50/0/0"), "O processo filho não herdou o perfil.");
            }
            TestRuntimeVariants(installation, prefs, graphics, gpu);
            TestDenseProfile(installation, prefs, gpu);
            Console.WriteLine("Inicialização: argumentos, caminhos com espaços, perfil, log e código de saída verificados com processo simulado.");
        }

        private static void TestDenseProfile(Installation installation, Preferences prefs, RadeonHardware gpu)
        {
            var graphics = GraphicsOptions.FromPreset(Preset.All.Single(profile => profile.Name == "Cidade densa · 80%"));
            Require(graphics.DenseCity && graphics.VramProtection == "cenas" && graphics.TextureLevelsDown == 1 &&
                graphics.DrawPercent == 80 && graphics.CrowdPercent == 80 && graphics.TrafficPercent == 80,
                "O perfil denso diverge da qualidade solicitada.");
            prefs.Limit = true;
            prefs.SubmitAhead = true;
            prefs.AdaptiveDetail30 = true;
            prefs.RuntimeVariant = (int)RuntimeVariant.RadeonCity;
            var env = LaunchPlan.Create(installation, graphics, prefs, gpu).EnvironmentVariables;
            Require(env["LARP_RC_CITY_STREAMING"] == "1" && env["LARP_RC_DENSE_DETAIL"] == "1" && env["LARP_RC_COMPACT_BACKOFF"] == null &&
                env["LARP_SUBMIT_AHEAD"] == null && env["LARP_RC_DETAIL_30"] == null && env["LARP_FRAME_GENERATION"] == "0" &&
                env["LARP_SEND_AS_PREPARED"] == "1" && env["LARP_UPSCALER_SCALE"] == "1.0" && env["LARP_FRAME_RATE"] == "30",
                "O perfil denso não selecionou o caminho de streaming e envio direto.");
            var paced = LaunchPlan.Create(installation, graphics, prefs, gpu, compactBackoff: true).EnvironmentVariables;
            var pacingChanges = paced.Keys.Cast<string>().Concat(env.Keys.Cast<string>()).Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(key => paced[key] != env[key]);
            Require(pacingChanges.SequenceEqual(new[] { "LARP_RC_COMPACT_BACKOFF" }) && paced["LARP_RC_COMPACT_BACKOFF"] == "1",
                "O intervalo de compactação alterou outro parâmetro da sessão.");
            var standard = LaunchPlan.Create(installation, graphics, prefs, gpu, compactBackoff: true, standardAmd: true).EnvironmentVariables;
            var standardChanges = standard.Keys.Cast<string>().Concat(paced.Keys.Cast<string>()).Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(key => standard[key] != paced[key]);
            Require(standardChanges.SequenceEqual(new[] { "LARP_RC_RDNA3" }) && standard["LARP_RC_RDNA3"] == "0",
                "O teste do caminho AMD padrão alterou a configuração gráfica ou o cache.");
            var highVram = LaunchPlan.Create(installation, graphics, prefs, new RadeonHardware("Radeon 16 GB", 16UL << 30), compactBackoff: true);
            Require(highVram.EnvironmentVariables["LARP_RC_COMPACT_BACKOFF"] == null,
                "O ajuste de compactação da RX 7600 foi aplicado a uma placa de 16 GB.");
            var rx6600 = LaunchPlan.Create(installation, graphics, prefs, new RadeonHardware("Radeon RX 6600", 8UL << 30, 0x73ff), compactBackoff: true, standardAmd: true).EnvironmentVariables;
            Require(rx6600["LARP_RC_RDNA3"] == null && rx6600["LARP_RC_COMPACT_BACKOFF"] == null,
                "A RX 6600 recebeu opções exclusivas da RX 7600.");
            graphics = GraphicsOptions.FromPreset(Preset.All.Single(profile => profile.Name == "Cidade densa · 75%"));
            var reference = LaunchPlan.Create(installation, graphics, prefs, gpu).EnvironmentVariables;
            foreach (string item in new[] { "LARP_DRAW_SCALE", "LARP_CROWD_DENSITY", "LARP_TRAFFIC_DENSITY" })
                Require(reference[item] == "0.75" && env[item] == "0.80", "Um dos três controles não mudou com o perfil.");
            Require(reference.Keys.Cast<string>().Where(key => key.StartsWith("LARP_") && key != "LARP_DRAW_SCALE" &&
                key != "LARP_CROWD_DENSITY" && key != "LARP_TRAFFIC_DENSITY").All(key => reference[key] == env[key]),
                "A comparação de 75% e 80% alterou outra configuração.");
            var scaledProfiles = Preset.All.Where(profile => profile.KeepCityStreaming && !profile.StandardAmd).ToArray();
            Require(scaledProfiles.Select(profile => profile.Scale).SequenceEqual(new[] { "0.58", "0.50" }),
                "Os perfis de comparação não oferecem os dois níveis de FSR esperados.");
            var baseline = LaunchPlan.Create(installation, graphics, prefs, gpu);
            foreach (var profile in scaledProfiles)
            {
                var reduced = LaunchPlan.Create(installation, GraphicsOptions.FromPreset(profile), prefs, gpu);
                Require(reduced.FileName == baseline.FileName && Path.GetFileName(reduced.FileName) == Installation.ExperimentalFile,
                    "O perfil de comparação trocou o executável do runtime.");
                var comparisonKeys = baseline.EnvironmentVariables.Keys.Cast<string>()
                    .Concat(reduced.EnvironmentVariables.Keys.Cast<string>()).Distinct(StringComparer.OrdinalIgnoreCase)
                    .Where(key => key.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase) &&
                        baseline.EnvironmentVariables[key] != reduced.EnvironmentVariables[key]);
                Require(comparisonKeys.SequenceEqual(new[] { "LARP_UPSCALER_SCALE" }) &&
                    reduced.EnvironmentVariables["LARP_UPSCALER_SCALE"] == profile.Scale,
                    "O perfil de comparação alterou outros parâmetros além da escala interna.");
            }
            foreach (int index in new[] { Preset.City30Index, Preset.CityTextureIndex })
            {
                var preset = Preset.All[index];
                var options = GraphicsOptions.FromPreset(preset);
                var launch = LaunchPlan.Create(installation, options, prefs, gpu).EnvironmentVariables;
                Require(options.DenseCity && launch["LARP_RC_RDNA3"] == "0" && launch["LARP_RC_NEAR_TEXTURES"] == "1" &&
                    launch["LARP_FSR_VERSION"] == preset.FsrVersion && launch["LARP_UPSCALER_SCALE"] == preset.Scale &&
                    launch["LARP_TEXTURE_DETAIL"] == "1" && launch["LARP_POOL_LIMIT"] == "1" && launch["LARP_FRAME_GENERATION"] == "0" &&
                    options.DrawPercent == 75 && options.CrowdPercent == 75 && options.TrafficPercent == 75,
                    "Um perfil novo perdeu a prioridade das texturas, a configuração de 75% ou o caminho AMD padrão.");
                if (index == Preset.CityTextureIndex) graphics = options;
            }
            prefs.RuntimeVariant = (int)RuntimeVariant.Official;
            env = LaunchPlan.Create(installation, graphics, prefs, gpu, compactBackoff: true, standardAmd: true).EnvironmentVariables;
            Require(env["LARP_RC_CITY_STREAMING"] == null && env["LARP_RC_DENSE_DETAIL"] == null && env["LARP_RC_COMPACT_BACKOFF"] == null &&
                env["LARP_RC_RDNA3"] == null && env["LARP_RC_NEAR_TEXTURES"] == null,
                "Os ajustes novos foram aplicados no executável oficial usado como referência.");
        }

        private static void TestRuntimeVariants(Installation installation, Preferences prefs, GraphicsOptions graphics, RadeonHardware gpu)
        {
            string package = Path.Combine(Path.GetDirectoryName(prefs.Sherex), "fixture Radeon City");
            Directory.CreateDirectory(Path.Combine(package, "RUNTIME"));
            string official = Path.Combine(prefs.Sherex, Installation.RuntimeFile);
            Require(LaunchPlan.Validate(prefs.Sherex, prefs.Game, graphics, RuntimeVariant.RadeonCity, packageDirectory: package).Contains("2.4.28"),
                "O Radeon City aceitou a base 2.0.28.");
            File.WriteAllText(official, "VODKA-BUILD-ID:sherex-amd-" + Installation.Sherex2428Version + ";");
            Require(LaunchPlan.Validate(prefs.Sherex, prefs.Game, graphics, RuntimeVariant.RadeonCity, packageDirectory: package) != null,
                "O launcher aceitou Radeon City sem o executável correspondente.");
            string experimental = Path.Combine(prefs.Sherex, Installation.ExperimentalFile);
            string bundled = Path.Combine(package, "RUNTIME", Installation.ExperimentalFile);
            File.WriteAllText(bundled, "VODKA-BUILD-ID:sherex-amd-1.16.28+radeoncity-0.3.0;");
            Require(LaunchPlan.Validate(prefs.Sherex, prefs.Game, graphics, RuntimeVariant.RadeonCity, packageDirectory: package) != null,
                "O launcher aceitou um runtime antigo com nome novo.");
            File.WriteAllText(bundled, "VODKA-BUILD-ID:" + Installation.ExperimentalBuild + ";");
            Require(LaunchPlan.Validate(prefs.Sherex, prefs.Game, graphics, RuntimeVariant.RadeonCity, packageDirectory: package).Contains("1.621.0"),
                "O runtime Radeon City foi aceito sem Agility SDK.");
            Directory.CreateDirectory(Path.Combine(prefs.Sherex, "D3D12"));
            File.WriteAllText(Path.Combine(prefs.Sherex, "D3D12", "D3D12Core.dll"), "Fixture");
            Require(LaunchPlan.Validate(prefs.Sherex, prefs.Game, graphics, RuntimeVariant.RadeonCity, packageDirectory: package) == null,
                "O runtime pronto para cópia foi rejeitado.");
            string original = File.ReadAllText(official);
            LaunchPlan.PrepareRuntime(prefs.Sherex, RuntimeVariant.RadeonCity, package);
            LaunchPlan.PrepareRuntime(prefs.Sherex, RuntimeVariant.RadeonCity, package);
            Require(File.ReadAllText(experimental) == File.ReadAllText(bundled) && File.ReadAllText(official) == original,
                "A preparação não preservou o executável oficial.");
            prefs.FastPipelineStartup = true;
            prefs.SubmitAhead = true;
            prefs.AdaptiveDetail30 = true;
            prefs.RuntimeVariant = (int)RuntimeVariant.RadeonCity;
            Require(LaunchPlan.Create(installation, graphics, prefs, gpu).EnvironmentVariables["LARP_RC_COMPACT_PACING"] == null,
                "A compactação experimental veio ativa por padrão.");
            TestReferenceProfile(installation, prefs, gpu);
            prefs.PacedTextureCompaction = true;
            foreach (var variant in new[] { RuntimeVariant.Official, RuntimeVariant.RadeonCity })
            {
                prefs.RuntimeVariant = (int)variant;
                var launch = LaunchPlan.Create(installation, graphics, prefs, gpu);
                Require(LaunchPlan.Validate(prefs.Sherex, prefs.Game, graphics, variant) == null,
                    "Validação do runtime selecionado falhou.");
                Require(Path.GetFileName(launch.FileName) == (variant == RuntimeVariant.Official ? Installation.RuntimeFile : Installation.ExperimentalFile),
                    "O runtime selecionado não corresponde ao executável.");
                Require(launch.EnvironmentVariables["LARP_DEFER_LISTS"] == "1",
                    "O launcher perdeu a tradução fixa das listas.");
                foreach (bool fast in new[] { false, true })
                {
                    prefs.FastPipelineStartup = fast;
                    var normal = LaunchPlan.Create(installation, graphics, prefs, gpu);
                    var capture = LaunchPlan.Create(installation, graphics, prefs, gpu, profileGpu: true);
                    var normalEnv = normal.EnvironmentVariables;
                    var captureEnv = capture.EnvironmentVariables;
                    var changed = normalEnv.Keys.Cast<string>().Union(captureEnv.Keys.Cast<string>(), StringComparer.OrdinalIgnoreCase)
                        .Where(key => normalEnv[key] != captureEnv[key]).ToArray();
                    bool radeon = variant == RuntimeVariant.RadeonCity;
                    Require(normalEnv["LARP_CARD_TIMES"] == null && captureEnv["LARP_CARD_TIMES"] == (radeon ? "1" : null) &&
                        normalEnv["LARP_LAZY_PIPELINES"] == "0" && captureEnv["LARP_LAZY_PIPELINES"] == "0" &&
                        normalEnv["LARP_RC_FAST_START"] == (radeon && fast ? "1" : null) &&
                        changed.Length == (radeon ? 1 : 0) && normal.Arguments == capture.Arguments &&
                        normal.FileName == capture.FileName && normal.WorkingDirectory == capture.WorkingDirectory,
                        "A captura mudou o plano além dos timestamps.");
                }
                Require(launch.EnvironmentVariables["LARP_CACHE_DIR"] == installation.CacheDirectoryFor(Installation.Sherex2428Version, variant),
                    "O lançamento não selecionou o cache da versão e do modo.");
                if (variant == RuntimeVariant.RadeonCity)
                    Require(Path.GetFileName(launch.EnvironmentVariables["LARP_CACHE_DIR"]) == "radeoncity-0.5.4-sherex-2.4.28",
                        "A atualização perdeu o diretório de cache do runtime anterior.");
                Require(LaunchPlan.Create(installation, graphics, prefs, gpu, compactBackoff: true).EnvironmentVariables["LARP_RC_COMPACT_BACKOFF"] == null,
                    "O ajuste de compactação foi aplicado fora do perfil denso.");
                string expected = variant == RuntimeVariant.Official ? null : "1";
                Require(launch.EnvironmentVariables["LARP_SUBMIT_AHEAD"] == expected && launch.EnvironmentVariables["LARP_RC_SESSION_METRICS"] == expected,
                    "Envio antecipado e diagnóstico devem ser exclusivos do Radeon City.");
                Require(launch.EnvironmentVariables["LARP_RC_FAST_START"] == expected && launch.EnvironmentVariables["LARP_RC_DETAIL_30"] == expected,
                    "As opções novas não corresponderam ao runtime selecionado.");
                Require(launch.EnvironmentVariables["LARP_RC_COMPACT_PACING"] == expected,
                    "A configuração anterior deve ativar os lotes nos modos Radeon City.");
            }
            prefs.Limit = false;
            Require(LaunchPlan.Create(installation, graphics, prefs, gpu).EnvironmentVariables["LARP_RC_DETAIL_30"] == null,
                "O ajuste de 30 FPS foi aplicado com outro limite de quadros.");
            prefs.PacedTextureCompaction = false;
            Require(LaunchPlan.Create(installation, graphics, prefs, gpu).EnvironmentVariables["LARP_RC_COMPACT_PACING"] == null,
                "Desativar a compactação em lotes deve restaurar a cadência anterior.");
            Console.WriteLine("Captura GPU: paridade de ambiente, executável e argumentos nos dois motores, com carga rápida ligada e desligada.");
        }

        private static void TestReferenceProfile(Installation installation, Preferences prefs, RadeonHardware gpu)
        {
            var original = GraphicsOptions.FromPreset(Preset.All[0]);
            original.TextureLevelsDown = 1;
            original.PreferNearTextures = true;
            original.CorrectWaterAndGlass = false;
            original.Generation = "fsr2";
            using (var official = new GraphicsForm(original, RuntimeVariant.Official))
            {
                var near = Descendants(official).OfType<ComboBox>()
                    .Single(field => field.AccessibleName == "Texturas perto da câmera");
                Require(!near.Enabled && near.SelectedIndex == 1, "O modo oficial perdeu a escolha salva ou habilitou um ajuste exclusivo.");
            }
            using (var editor = new GraphicsForm(original, RuntimeVariant.RadeonCity))
            {
                editor.ShowInTaskbar = false;
                editor.Opacity = 0;
                editor.Show();
                Descendants(editor).OfType<Button>().Single(button => button.Text == "Usar referência 75/75/75").PerformClick();
                Require(editor.Value == null && original.Generation == "fsr2" && original.DrawPercent == 60,
                    "Carregar a referência salvou o perfil sem confirmação.");
                Descendants(editor).OfType<Button>().Single(button => button.Text == "Salvar perfil").PerformClick();
                Require(editor.Value != null && editor.Value.DenseCity && editor.Value.TextureLevelsDown == 1 &&
                    editor.Value.PreferNearTextures && editor.Value.CorrectWaterAndGlass == false,
                    "A referência perdeu a política de cidade densa ou alterou outro ajuste visual.");
                var serializer = new JavaScriptSerializer();
                var restored = serializer.Deserialize<GraphicsOptions>(serializer.Serialize(editor.Value));
                var plan = LaunchPlan.Create(installation, restored, prefs, gpu);
                var env = plan.EnvironmentVariables;
                Require(env["LARP_RESOLUTION"] == "1920x1080" && env["LARP_UPSCALER"] == "fsr" &&
                    env["LARP_FSR_VERSION"] == "4" && env["LARP_UPSCALER_SCALE"] == "0.77" &&
                    env["LARP_FRAME_GENERATION"] == "0" && env["LARP_XESS_FG"] == "0" &&
                    env["LARP_DRAW_SCALE"] == "0.75" && env["LARP_CROWD_DENSITY"] == "0.75" &&
                    env["LARP_TRAFFIC_DENSITY"] == "0.75" && env["LARP_RC_CITY_STREAMING"] == "1" &&
                    env["LARP_RC_DENSE_DETAIL"] == "1" &&
                    env["LARP_RC_DETAIL_30"] == null && env["LARP_RT"] == "hardware",
                    "O perfil salvo não reproduziu a referência ou alterou o RT.");
                Require(!new[] { "--enable-hybrid-vram", "--directstorage-io", "--async-shader-cache", "--rdna-shader-patch" }
                    .Any(proposed => plan.Arguments.Contains(proposed)), "Uma proposta sem parser chegou à CLI.");
            }
            Console.WriteLine("Referência: ação da UI, serialização e saída 1080p / 75-75-75 / FSR 4 a 77% / FG off verificadas.");
        }

        private static void TestCustomGraphics(Installation installation, Preferences prefs, RadeonHardware gpu)
        {
            var custom = GraphicsOptions.FromPreset(Preset.All[0]);
            custom.Generation = "fsr4";
            custom.Resolution = "2560x1440";
            custom.CorrectWaterAndGlass = true;
            custom.DepthOfField = "off";
            Require(LaunchPlan.Validate(prefs.Sherex, prefs.Game, custom) != null, "FSR FG ausente não foi detectado.");
            File.WriteAllText(Path.Combine(prefs.Sherex, "fsr", "amd_fidelityfx_framegeneration_dx12.dll"), "Fixture");
            Require(LaunchPlan.Validate(prefs.Sherex, prefs.Game, custom) == null, "FSR 4× válido foi recusado.");
            var plan = LaunchPlan.Create(installation, custom, prefs, new RadeonHardware("Radeon 16 GB", 16UL << 30));
            var env = plan.EnvironmentVariables;
            Require(env["LARP_FRAME_GENERATOR"] == "fsr" && env["LARP_FRAME_GENERATION"] == "4" && env["LARP_XESS_FG"] == "0", "FSR 4× divergiu do seletor.");
            Require(env["LARP_RESOLUTION"] == "2560x1440" && env["LARP_ALIAS_OVERLAP_LIMIT"] == "1" && env["LARP_DEPTH_OF_FIELD"] == "off",
                "Ajustes de imagem personalizados divergiram.");
            Require(!plan.Arguments.Contains("--card-budget") && !plan.Arguments.Contains("--stream-budget"), "Placa de 16 GB recebeu limite destinado a 8 GB.");
            Require(env["LARP_POOL_LIMIT"] == null && env["LARP_DETAIL_GOVERNOR"] == null, "Placa de 16 GB recebeu proteção automática de 8 GB.");
            custom.VramProtection = "cenas";
            custom.AdaptiveDetail = "off";
            plan = LaunchPlan.Create(installation, custom, prefs, new RadeonHardware("Radeon 4 GB", 4UL << 30));
            env = plan.EnvironmentVariables;
            Require(plan.Arguments.Contains("--stream-budget 1200") && env["LARP_FSR_VERSION"] == "3" && env["LARP_POOL_LIMIT"] == "cenas" &&
                env["LARP_DETAIL_GOVERNOR"] == null, "Perfil pequeno ou ajuste manual da proteção divergiram.");
            custom.VramProtection = null;
            custom.AdaptiveDetail = null;
            env = LaunchPlan.Create(installation, custom, prefs, gpu).EnvironmentVariables;
            Require(env["LARP_POOL_LIMIT"] == "1" && env["LARP_DETAIL_GOVERNOR"] == "1", "Perfil salvo na 0.3.0 perdeu os padrões novos.");
            custom.Generation = "xess2";
            custom.Upscaler = "fsr";
            Require(LaunchPlan.Validate(prefs.Sherex, prefs.Game, custom) != null, "Bibliotecas XeSS FG ausentes não foram detectadas.");
            Directory.CreateDirectory(Path.Combine(prefs.Sherex, "xess"));
            foreach (string file in new[] { "libxess_fg.dll", "libxell.dll" }) File.WriteAllText(Path.Combine(prefs.Sherex, "xess", file), "Fixture");
            Require(LaunchPlan.Validate(prefs.Sherex, prefs.Game, custom) == null, "XeSS FG completo foi recusado.");
            env = LaunchPlan.Create(installation, custom, prefs, gpu).EnvironmentVariables;
            Require(env["LARP_FRAME_GENERATOR"] == "xess" && env["LARP_FRAME_GENERATION"] == "2" && env["LARP_XESS_FG"] == "2",
                "XeSS FG 2× divergiu do seletor.");
            custom.Upscaler = "off";
            Require(!custom.IsValid(), "Combinação TAAU com FG foi aceita.");
            custom.Generation = "off";
            env = LaunchPlan.Create(installation, custom, prefs, gpu).EnvironmentVariables;
            Require(env["LARP_UPSCALER_SCALE"] == null && env["LARP_XESS_FG"] == "0", "TAAU herdou escala XeSS ou geração.");
            Console.WriteLine("Gráficos: FSR/XeSS, geração, bibliotecas, proteção e orçamentos de 4, 8 e 16 GB verificados.");
        }

        private static void TestSherex2428(Installation installation, string work)
        {
            const string version = Installation.Sherex2428Version;
            string sherex = Directory.CreateDirectory(Path.Combine(work, "Sherex AMD " + version)).FullName;
            string game = Directory.CreateDirectory(Path.Combine(work, "Jogo " + version)).FullName;
            File.WriteAllText(Path.Combine(game, Installation.GameFile), "Fixture");
            string runtime = Path.Combine(sherex, Installation.RuntimeFile);
            File.WriteAllText(runtime, "VODKA-BUILD-ID:sherex-amd-" + version + ";");
            Directory.CreateDirectory(Path.Combine(sherex, "shader-replace-amd-wide"));
            string fsr = Directory.CreateDirectory(Path.Combine(sherex, "fsr")).FullName;
            foreach (string library in new[] { "amd_fidelityfx_loader_dx12.dll", "amd_fidelityfx_upscaler_dx12.dll" })
                File.WriteAllText(Path.Combine(fsr, library), "Fixture");
            var graphics = GraphicsOptions.FromPreset(Preset.All.Single(profile => profile.Scale == "0.58" && profile.KeepCityStreaming && !profile.StandardAmd));
            Require(LaunchPlan.Validate(sherex, game, graphics).Contains("D3D12"), "A 2.4.28 foi aceita sem o Agility SDK.");
            string d3d = Directory.CreateDirectory(Path.Combine(sherex, "D3D12")).FullName;
            File.WriteAllText(Path.Combine(d3d, "D3D12Core.dll"), "Fixture");
            Require(LaunchPlan.Validate(sherex, game, graphics) == null, "O modo oficial recusou a 2.4.28.");
            var prefs = new Preferences { Sherex = sherex, Game = game };
            var plan = LaunchPlan.Create(installation, graphics, prefs, new RadeonHardware("RX 7600", 8UL << 30));
            var env = plan.EnvironmentVariables;
            Require(plan.FileName == runtime && plan.Arguments.Contains("--stream-budget 2800 --card-budget 6500"),
                "O plano oficial não usou o runtime e o orçamento da 2.4.28.");
            Require(env["LARP_CACHE_DIR"] == installation.CacheDirectoryFor(version, RuntimeVariant.Official) &&
                env["LARP_CACHE_DIR"] != installation.CacheDirectoryFor(version, RuntimeVariant.RadeonCity),
                "A 2.4.28 não selecionou o cache da sua versão.");
            Require(env["LARP_FRAME_GENERATION"] == "0" && env["LARP_FRAME_RATE"] == "60" &&
                env["LARP_UPSCALER_SCALE"] == "0.58" && env["LARP_DRAW_SCALE"] == "0.75" &&
                env["LARP_CROWD_DENSITY"] == "0.75" && env["LARP_TRAFFIC_DENSITY"] == "0.75",
                "Os parâmetros gráficos da comparação oficial divergiram.");
            Require(env["LARP_POOL_LIMIT"] == "cenas" && env["LARP_ALIAS_WRITTEN_APART"] == null &&
                env["LARP_ALIAS_OVERLAP_LIMIT"] == "0" && env["LARP_RC_CITY_STREAMING"] == null,
                "A 2.4.28 perdeu a economia de VRAM ou recebeu os ajustes exclusivos do Radeon City.");
        }

        private static void TestCaches(string work)
        {
            var official = Path.Combine(work, "cache oficial");
            var isolated = Path.Combine(work, "cache Radeon City");
            var shaders = Directory.CreateDirectory(Path.Combine(official, "shaders"));
            var stamp = Path.Combine(shaders.FullName, "sherex-prepared.txt");
            string original = Installation.SherexVersion;
            string updated = Installation.Sherex2428Version;
            Require(Installation.SelectCacheDirectory(official, isolated, original) == isolated, "Cache sem preparação foi reaproveitado.");
            File.WriteAllText(stamp, "launcher 1.16.28\n");
            Require(Installation.SelectCacheDirectory(official, isolated, original) == isolated, "Cache 1.16.28 foi reaproveitado.");
            File.WriteAllText(stamp, "launcher " + original + "\n");
            Require(Installation.SelectCacheDirectory(official, isolated, original) == official &&
                Installation.SelectCacheDirectory(official, isolated, updated) == isolated, "O cache 2.0.28 foi usado na versão errada.");
            File.WriteAllText(stamp, "launcher " + updated + "\n");
            Require(Installation.SelectCacheDirectory(official, isolated, updated) == official &&
                Installation.SelectCacheDirectory(official, isolated, original) == isolated, "O cache 2.4.28 foi usado na versão errada.");
        }

        private static void TestLiveLog()
        {
            var telemetry = new Telemetry();
            var now = DateTime.UtcNow;
            telemetry.Ingest("INFO larp_gpu::cardmem: card memory summary pools=Textures 800, AliasPool 514, Streamed 989 card_mb=5710 budget_mb=6290", now);
            Require(!telemetry.Snapshot().SystemBudget.HasValue, "O orçamento interno foi lido como orçamento do DXGI.");
            telemetry.Ingest("INFO larp_gpu::cardmem: card memory summary pools=Textures 800, AliasPool 514, Streamed 989 card_mb=5710 budget_mb=6290 system_budget_mb=6500", now.AddSeconds(1));
            telemetry.Ingest("INFO vodka: vodka build build=some-build", now);
            telemetry.Ingest("INFO larp_gpu::pipeline::make: pipelines: those of the title's creations in earlier runs are queued cached_before_queue=1200 speculative_quads_deferred=10500 unseen_graphics_deferred=77000 selective=true without_a_stored_shader=0 ms=900", now.AddSeconds(4));
            telemetry.Ingest("INFO larp_gpu::pipeline::manifest: pipeline warm manifest: loaded, entries=800", now.AddSeconds(3));
            telemetry.Ingest("INFO larp_gpu::pipeline::make: pipelines: startup queue drained, switching to steady workers made=700 compiled_fresh=40 loaded_from_blob=200 skipped_with_blob=60 manifest_skipped=500", now.AddSeconds(31.5));
            telemetry.Ingest("INFO larp_gpu::fsr: FSR: the title's upscaler context made flags=0x29 max_render=1600x900 max_upscale=1920x1080", now.AddSeconds(30));
            telemetry.Ingest("INFO larp_gpu::session_metrics: Radeon City FSR: submitted render dimensions render_width=1280 render_height=720 output_width=1920 output_height=1080", now.AddSeconds(46));
            telemetry.Ingest("INFO larp_gpu::session_metrics: Radeon City transition: first frame in the world id=1 kind=\"first_world\" first_interval_us=4569128", now.AddSeconds(46));
            telemetry.Ingest("INFO larp_gpu::session_metrics: Radeon City transition: sampled after returning to the world id=1 kind=\"first_world\" complete=true peak_us=4569128 prep_us=20000 translate_wait_us=1267200 gpu_wait_us=0 pso_wait_us=0 pre_exposure_stable_ms=-1", now.AddSeconds(54));
            telemetry.Ingest("INFO larp_gpu::session_metrics: Radeon City transition: first frame in the world id=2 kind=\"pause_resume\" first_interval_us=89000", now.AddSeconds(57));
            telemetry.Ingest("INFO larp_gpu::session_metrics: Radeon City transition: visual confirmed id=2 visual_ms=950", now.AddSeconds(58));
            telemetry.Ingest("settings       Radeon City 30 fps: draw distance 93% of profile (mean 37.5 ms, p95 49.0 ms)", now.AddSeconds(65));
            var view = telemetry.Snapshot();
            Require(view.Vram == 5710 && view.Budget == 6290 && view.SystemBudget == 6500 && view.AliasPool == 514,
                "Contadores de memória divergentes.");
            Require(view.StartupSeconds == 31.5 && view.PipelinesReused == 1200 && view.SpeculativeDeferred == 10500 &&
                view.UnseenGraphicsDeferred == 77000 && view.PipelineReplayMs == 900 && view.DrawDistancePercent == 93,
                "Os dados de carga e de distância não chegaram à telemetria.");
            Require(view.StartupQueueHandled == 700 && view.ManifestEntries == 800 && view.FreshPipelines == 40 &&
                view.LoadedBlobs == 200 && view.SkippedWithBlob == 60 && view.ManifestSkipped == 500,
                "Compilações novas e reaproveitamento foram confundidos.");
            Require(view.RenderResolution == "1280×720" && view.OutputResolution == "1920×1080" && view.ActualRender &&
                view.FirstWorld.PeakUs == 4569128 && view.FirstWorld.TranslateWaitUs == 1267200 &&
                view.LastTransition.VisualMs == 950 && view.LastTransition.Kind == "pause_resume",
                "Resolução efetiva ou diagnósticos de transição não chegaram ao relatório.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
