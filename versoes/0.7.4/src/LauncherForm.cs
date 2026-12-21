using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace RadeonCity
{
    internal static class Program
    {
        [STAThread]
        public static void Main()
        {
            using (var single = new Mutex(false, @"Local\RadeonCityLauncher"))
            {
                bool owns;
                try { owns = single.WaitOne(0); }
                catch (AbandonedMutexException) { owns = true; }
                if (!owns)
                {
                    MessageBox.Show("O Radeon City já está aberto.", "Radeon City");
                    return;
                }
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    var hardware = RadeonHardware.Detect();
                    Application.Run(new LauncherForm(new Installation(hardware), hardware));
                }
                finally { single.ReleaseMutex(); }
            }
        }
    }

    internal sealed partial class LauncherForm : LauncherWindow
    {
        private readonly Installation installation;
        private readonly LauncherToolsPage toolsPage;
        private readonly RadeonHardware hardware;
        private readonly TextBox runtimePath, gamePath;
        private readonly Button chooseRuntime, chooseGame, play, measure, openLogs, editGraphics;
        private readonly ComboBox presets, runtime, benchmarkScenario;
        private readonly CheckBox limit, keyboard, rtOff, fastPipelines, adaptive30, submitAhead, pacedCompaction, profileGpu,
            compactBackoff, standardAmd, sherexCustomProfile;
        private readonly Label description, profileHint, metrics, renderInfo, startup, result, status;
        private readonly System.Windows.Forms.Timer timer;
        private GameSession session;
        private DateTime? benchmarkStart;
        private DateTime benchmarkEnd;
        private TelemetryView lastView;
        private bool benchmarkReported;
        private bool launching;
        private bool needsRuntime;
        private readonly string[] runtimeDirectories = new string[2];
        private RuntimeVariant runtimeDirectoryVariant;

        private Preset ActivePreset { get { return presets.SelectedItem as Preset; } }
        private string ActiveProfile { get { return presets.SelectedItem.ToString(); } }
        private RuntimeVariant SelectedRuntime { get { return (RuntimeVariant)runtime.SelectedIndex; } }
        private GraphicsOptions CurrentGraphics
        {
            get {
                var preset = ActivePreset;
                return preset == null ? installation.Preferences.CustomGraphics : GraphicsOptions.FromPreset(preset);
            }
        }

        private void UpdateProfileDescription()
        {
            var graphics = CurrentGraphics;
            description.Text = graphics.Summary + Environment.NewLine + "Detalhe " + graphics.DrawPercent + "% · Pedestres " +
                graphics.CrowdPercent + "% · Tráfego " + graphics.TrafficPercent + "%";
            string hint = ActivePreset == Preset.All[Preset.City30Index] || ActivePreset == Preset.All[Preset.CityTextureIndex] ? ActivePreset.Description :
                "Abra Ajustar gráficos para personalizar este perfil.";
            if (graphics.Upscaler == "fsr" && graphics.Scale == "1.0")
                hint = "Escala de 100% solicitada. Confira a resolução efetiva em Desempenho.";
            profileHint.Text = runtime.SelectedItem + "  ·  " + hint;
        }

        private void EditGraphics()
        {
            using (var editor = new GraphicsForm(CurrentGraphics, SelectedRuntime,
                VramReference.ReadLatest(Installation.Logs, gamePath.Text.Trim()), hardware != null && !hardware.SmallCard,
                sherexNearTextures: SelectedRuntime == RuntimeVariant.Official &&
                    Installation.FindSherexVersion(runtimePath.Text.Trim()) == Installation.Sherex2528Version))
            {
                if (editor.ShowDialog(this) != DialogResult.OK) return;
                installation.Preferences.CustomGraphics = editor.Value;
                if (presets.Items.Count == Preset.All.Length) presets.Items.Add("Personalizado");
                presets.SelectedIndex = Preset.All.Length;
                UpdateProfileDescription();
                RefreshControls();
                try { SavePreferences(); }
                catch (IOException ex) { SetStatus("Perfil aplicado nesta janela. Falha ao salvar: " + ex.Message, true); }
                catch (UnauthorizedAccessException ex) { SetStatus("Perfil aplicado nesta janela. Falha ao salvar: " + ex.Message, true); }
            }
        }

        private void Choose(TextBox field)
        {
            using (var dialog = new FolderBrowserDialog { ShowNewFolderButton = false, Description = field.AccessibleName })
            {
                if (Directory.Exists(field.Text)) dialog.SelectedPath = field.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK) field.Text = dialog.SelectedPath;
            }
        }

        private void ChangeRuntime()
        {
            string current = runtimePath.Text.Trim();
            runtimeDirectories[(int)runtimeDirectoryVariant] = current;
            runtimeDirectoryVariant = SelectedRuntime;
            string resolved = Installation.ResolveRuntimeDirectory(runtimeDirectories[(int)SelectedRuntime],
                SelectedRuntime, Installation.RuntimePackages);
            if (resolved == null && LaunchPlan.UsablePath(current) &&
                LaunchPlan.ValidateSherex(current, SelectedRuntime, true, null) == null)
                resolved = current;
            runtimePath.Text = resolved ?? "";
            RefreshControls();
            UpdateProfileDescription();
        }

        private void RefreshControls(bool updateStatus = true)
        {
            bool idle = session == null;
            toolsPage.SetAvailable(idle);
            bool radeon = SelectedRuntime == RuntimeVariant.RadeonCity;
            bool dense = radeon && CurrentGraphics.DenseCity;
            chooseRuntime.Enabled = chooseGame.Enabled = runtimePath.Enabled = gamePath.Enabled = idle;
            presets.Enabled = runtime.Enabled = limit.Enabled = rtOff.Enabled = keyboard.Enabled = editGraphics.Enabled = idle;
            fastPipelines.Enabled = idle && radeon;
            pacedCompaction.Enabled = fastPipelines.Enabled && !dense;
            bool rx7600Dense = dense && hardware != null && hardware.Rx7600Class;
            compactBackoff.Enabled = idle && rx7600Dense && !standardAmd.Checked;
            standardAmd.Enabled = idle && rx7600Dense;
            adaptive30.Enabled = fastPipelines.Enabled && limit.Checked && !dense;
            submitAhead.Enabled = idle && radeon && !dense;
            if (installation.IsPortable)
                chooseRuntime.Enabled = runtimePath.Enabled = runtime.Enabled = false;
            profileGpu.Enabled = idle;
            sherexCustomProfile.Enabled = idle && !radeon;
            benchmarkScenario.Enabled = !benchmarkStart.HasValue;
            measure.Enabled = !idle && !benchmarkStart.HasValue && lastView != null &&
                (benchmarkScenario.SelectedIndex == 1 ||
                    lastView.Last != null && (DateTime.UtcNow - lastView.Last.Time).TotalSeconds < 12);
            string runtimeIssue = idle ? LaunchPlan.ValidateRuntime(runtimePath.Text.Trim(),
                CurrentGraphics, SelectedRuntime, verifyBuild: false) : null;
            needsRuntime = idle && runtimeIssue != null && !installation.IsPortable;
            play.Text = needsRuntime ? "&Instalar runtimes" : idle ? "&Jogar" : "Jogo em execução";
            play.AccessibleName = play.Text.Replace("&", "");
            if (idle)
            {
                string issue = runtimeIssue ?? (hardware == null ? "Conecte uma GPU AMD Radeon para iniciar." :
                    LaunchPlan.ValidateGame(gamePath.Text.Trim(), CurrentGraphics));
                play.Enabled = needsRuntime || issue == null;
                if (updateStatus) SetStatus(issue ?? "Tudo pronto para jogar.", issue != null);
            }
            else play.Enabled = false;
        }

        private static bool RuntimeActive()
        {
            foreach (string candidate in new[] { Installation.RuntimeFile, Installation.ExperimentalFile, "vodka-radeoncity-0.6.0.exe", "vodka-radeoncity-0.5.8.exe", "vodka-radeoncity-0.5.6.exe", "vodka-radeoncity-0.5.4.exe", "vodka-radeoncity-0.5.2.exe", "vodka-radeoncity-0.5.1.exe", "vodka-radeoncity-0.5.0.exe", "vodka-radeoncity-0.3.5.exe", "vodka-radeoncity-0.3.3.exe", "vodka-radeoncity-0.3.2.exe", "vodka-radeoncity-0.3.1.exe", "vodka-radeoncity-0.3.0.exe" })
            {
                var clients = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(candidate));
                try { if (clients.Length > 0) return true; }
                finally { foreach (Process client in clients) client.Dispose(); }
            }
            return false;
        }

        private void Play()
        {
            if (session != null || hardware == null || launching) return;
            try
            {
                string directory = runtimePath.Text.Trim();
                string game = gamePath.Text.Trim();
                var graphics = CurrentGraphics;
                string error = LaunchPlan.Validate(directory, game, graphics, SelectedRuntime);
                if (error != null) { SetStatus(error, true); return; }
                if (RuntimeActive()) { SetStatus("Feche a sessão do jogo que já está aberta.", true); return; }

                launching = true;
                play.Text = "Iniciando…";
                play.Enabled = false;
                SetStatus("Preparando a abertura de " + runtime.SelectedItem + ".", false);
                play.Update();
                status.Update();

                LaunchPlan.PrepareRuntime(directory, SelectedRuntime);
                SavePreferences();
                var plan = LaunchPlan.Create(installation, graphics, installation.Preferences, hardware,
                    profileGpu: profileGpu.Checked, compactBackoff: compactBackoff.Checked, standardAmd: standardAmd.Checked);
                Directory.CreateDirectory(plan.EnvironmentVariables["LARP_CACHE_DIR"]);
                Directory.CreateDirectory(plan.EnvironmentVariables["LARP_DATA_DIR"]);
                session = GameSession.Start(plan, ActiveProfile, Installation.Logs,
                    (code, detail) => BeginInvoke((Action)(() => FinishSession(code, detail))));
                lastView = null;
                benchmarkReported = false;
                metrics.Text = "FPS —     Tempo de quadro —     VRAM —";
                renderInfo.Text = "Aguardando resolução efetiva.";
                startup.Text = "Preparando pipelines iniciais.";
                result.Text = "Preparando a sessão. Entre na cidade antes de iniciar a medição.";
                result.ForeColor = LauncherStyle.Text;
                SetStatus("Iniciando " + runtime.SelectedItem + ". F9 exibe o painel do jogo.", false);
            }
            catch (IOException ex) { SetStatus("Falha ao abrir: " + ex.Message, true); }
            catch (UnauthorizedAccessException ex) { SetStatus("Falha ao abrir: " + ex.Message, true); }
            catch (Win32Exception ex) { SetStatus("Falha ao abrir: " + ex.Message, true); }
            catch (ArgumentException ex) { SetStatus("Confira as pastas: " + ex.Message, true); }
            catch (InvalidOperationException ex) { SetStatus("Falha ao iniciar o runtime: " + ex.Message, true); }
            finally
            {
                if (launching)
                {
                    launching = false;
                    RefreshControls(updateStatus: false);
                }
            }
        }

        private void SavePreferences()
        {
            var prefs = installation.Preferences;
            prefs.Sherex = runtimePath.Text.Trim();
            prefs.Game = gamePath.Text.Trim();
            prefs.PresetIndex = presets.SelectedIndex;
            prefs.RuntimeVariant = (int)SelectedRuntime;
            prefs.FastPipelineStartup = fastPipelines.Checked;
            prefs.SubmitAhead = submitAhead.Checked;
            prefs.PacedTextureCompaction = pacedCompaction.Checked;
            prefs.StandardAmd = standardAmd.Checked;
            prefs.AdaptiveDetail30 = adaptive30.Checked;
            prefs.Limit = limit.Checked;
            prefs.Keyboard = keyboard.Checked;
            prefs.RayTracingOff = rtOff.Checked;
            prefs.SherexCustomProfile = sherexCustomProfile.Checked;
            installation.SavePreferences();
        }

        private void FinishSession(int exitCode, string detail)
        {
            if (benchmarkStart.HasValue)
            {
                var now = DateTime.UtcNow;
                if (now >= benchmarkStart.Value)
                {
                    lastView = session.Telemetry.Snapshot();
                    SaveBenchmark(now, exitCode);
                }
                else result.Text = "A sessão terminou durante a contagem regressiva do benchmark.";
            }
            benchmarkStart = null;
            session = null;
            RefreshControls();
            if (exitCode != 0) SetStatus("Runtime encerrou com código " + exitCode + ". Abra os logs para diagnosticar. " + detail, true);
            else SetStatus("Sessão encerrada. Selecione um perfil para abrir novamente.", false);
        }

        private void BeginBenchmark()
        {
            if (session == null || benchmarkStart.HasValue) return;
            benchmarkStart = DateTime.UtcNow.AddSeconds(8);
            benchmarkEnd = benchmarkStart.Value.AddSeconds(60);
            result.Text = "A medição começa em 8 segundos. Volte ao jogo e prepare o trecho.";
            RefreshControls();
            WindowState = FormWindowState.Minimized;
        }

        private void UpdateSession()
        {
            if (session == null) return;
            var now = DateTime.UtcNow;
            if (WindowState == FormWindowState.Minimized)
            {
                if (benchmarkStart.HasValue && now >= benchmarkEnd)
                {
                    lastView = session.Telemetry.Snapshot();
                    SaveBenchmark();
                }
                return;
            }

            lastView = session.Telemetry.Snapshot();
            var sample = lastView.Last;
            if (sample != null)
                metrics.Text = String.Format("{0} {1}     {2:0.0} ms/quadro     VRAM {3} MB",
                    (now - sample.Time).TotalSeconds <= 12 ? sample.Fps.ToString("0.0") : "—",
                    CurrentGraphics.HasGeneration || lastView.GenerationEnabled ? "FPS no log" : "FPS",
                    sample.FrameMs, lastView.Budget == 0 ? "-" : lastView.Vram + " / " + (lastView.SystemBudget ?? lastView.Budget)) +
                    (lastView.SystemBudget.HasValue ? " (DXGI)" : " (runtime)") +
                    (lastView.DrawDistancePercent.HasValue ? "     Distância " + lastView.DrawDistancePercent + "%" : "");
            if (lastView.WriteError) SetStatus("Falha ao gravar o log. Confira o espaço em disco.", true);
            else if (sample != null)
                SetStatus(lastView.GenerationEnabled ? "Geração ativa confirmada pelo runtime: " + lastView.GenerationBackend + "." :
                    CurrentGraphics.HasGeneration ? "Geração solicitada. Aguardando confirmação em jogo." :
                    lastView.ConfirmedNoGeneration ? "Geração de quadros desligada confirmada no log." : "Aguardando confirmação do modo de renderização.", false);

            if (lastView.RenderSummary != null) renderInfo.Text = lastView.RenderSummary;
            if (lastView.StartupSummary != null) startup.Text = lastView.StartupSummary;
            if (!benchmarkReported && !benchmarkStart.HasValue)
            {
                if (lastView.LastTransition != null) result.Text = lastView.LastTransition.Summary;
                else if (lastView.StartupSeconds.HasValue)
                    result.Text = "Inicie o benchmark assim que estiver no ponto de partida.";
            }

            if (benchmarkStart.HasValue)
            {
                if (now >= benchmarkEnd) SaveBenchmark();
                else if (now < benchmarkStart.Value)
                    result.Text = "Começando em " + Math.Ceiling((benchmarkStart.Value - now).TotalSeconds) + " s. Volte ao jogo.";
                else result.Text = "Benchmark em andamento · faltam " + Math.Ceiling((benchmarkEnd - now).TotalSeconds) + " s.";
            }
            RefreshControls();
        }

        private void SaveBenchmark(DateTime? stoppedAt = null, int? exitCode = null)
        {
            var graphics = CurrentGraphics;
            bool radeonRuntime = SelectedRuntime == RuntimeVariant.RadeonCity;
            bool gpuCapture = session.GpuCapture;
            bool dense = radeonRuntime && graphics.DenseCity;
            bool scene = benchmarkScenario.SelectedIndex == 1;
            var begin = benchmarkStart.Value;
            bool interrupted = stoppedAt.HasValue && stoppedAt.Value < benchmarkEnd;
            var end = interrupted ? stoppedAt.Value : benchmarkEnd;
            var bench = session.Telemetry.Evaluate(begin, end, graphics.HasGeneration, limit.Checked, radeonRuntime, scene);
            benchmarkStart = null;
            benchmarkReported = true;
            string p95 = bench.WorstWindowP95.HasValue ? bench.WorstWindowP95.Value.ToString("0.0") + " ms" : "—";
            string p99 = bench.WorstWindowP99.HasValue ? bench.WorstWindowP99.Value.ToString("0.0") + " ms" : "—";
            string numbers = bench.SampleCount == 0 ? "Sem janelas de FPS dentro do trecho." :
                String.Format("Mediana {0:0.0} FPS · pior janela {1:0.0} FPS · {2}/{3} abaixo de 26 FPS",
                    bench.Median, bench.LowestWindowFps, bench.Under26Windows, bench.SampleCount);
            if (bench.NativeConfirmed && !graphics.HasGeneration && bench.Over26Budget.HasValue && bench.FrameCount > 0)
                numbers += String.Format(" · {0:0.0}% dos quadros abaixo de 26 FPS", 100.0 * bench.Over26Budget.Value / bench.FrameCount.Value);
            string verdict = interrupted ? "Benchmark parcial · sessão encerrada" :
                gpuCapture ? "Benchmark com captura de etapas da GPU" : bench.Verdict;
            result.Text = verdict + Environment.NewLine + numbers;
            result.ForeColor = bench.Pass && !gpuCapture && !interrupted ? LauncherStyle.Good : LauncherStyle.Text;
            var location = Path.Combine(Installation.Logs, Path.GetFileNameWithoutExtension(session.LogPath) +
                "-benchmark-" + DateTime.Now.ToString("HHmmssfff", CultureInfo.InvariantCulture) + ".txt");
            try
            {
                File.WriteAllText(location, String.Join(Environment.NewLine, new[] {
                    verdict, numbers,
                    String.Format(CultureInfo.InvariantCulture, "{0} · {1:0.0} s · {2:O} a {3:O} (UTC)",
                        benchmarkScenario.SelectedItem, (end - begin).TotalSeconds, begin, end),
                    exitCode.HasValue ? "Código de saída do runtime: " + exitCode.Value : "",
                    "GPU: " + hardware.Label, "Perfil solicitado: " + ActiveProfile + " · " + graphics.Summary,
                    lastView.RenderSummary ?? "Resolução efetiva indisponível nesta sessão.",
                    "Runtime: " + runtime.SelectedItem,
                    SelectedRuntime == RuntimeVariant.Official ?
                        "Modo do Sherex: " + (session.SherexCustomProfile ? "personalizado pelo Radeon City" : "padrão do runtime") : "",
                    String.Format("Detalhe {0}% · Pedestres {1}% · Tráfego {2}%", graphics.DrawPercent, graphics.CrowdPercent, graphics.TrafficPercent),
                    "Envio antecipado à GPU solicitado: " + (submitAhead.Checked && radeonRuntime && !dense ? "sim" : "não"),
                    "Compactação de texturas: " + (dense ? "controlada pelo streaming da cidade" : pacedCompaction.Checked && radeonRuntime ? "em lotes" : "padrão"),
                    "Carga inicial rápida: " + (fastPipelines.Checked && radeonRuntime ? "ligada" : "desligada"),
                    "Ajuste de distância para 30 FPS: " + (adaptive30.Checked && limit.Checked && radeonRuntime && !dense ? "ligado" : "desligado"),
                    lastView.StartupSummary ?? "Tempo de abertura indisponível nesta sessão.",
                    "Cache na abertura" +
                        (lastView.ManifestEntries.HasValue ? " · entradas no manifesto " + lastView.ManifestEntries : "") +
                        (lastView.StartupQueueHandled.HasValue ? " · itens atendidos na fila " + lastView.StartupQueueHandled : "") +
                        (lastView.PipelinesReused.HasValue ? " · antes da fila " + lastView.PipelinesReused : "") +
                        (lastView.SkippedWithBlob.HasValue ? " · dispensados por blob " + lastView.SkippedWithBlob : "") +
                        (lastView.SpeculativeDeferred.HasValue ? " · variações adiadas " + lastView.SpeculativeDeferred : "") +
                        (lastView.UnseenGraphicsDeferred.HasValue ? " | pipelines gráficos adiados " + lastView.UnseenGraphicsDeferred : "") +
                        (lastView.PipelineReplayMs.HasValue ? " | leitura da lista " + lastView.PipelineReplayMs + " ms" : ""),
                    "Limite: " + (limit.Checked ? "30" : "60") + " FPS",
                    "Ray tracing: " + (rtOff.Checked ? "desligado (experimental)" : "hardware"),
                    "Geração de quadros desligada confirmada: " + (bench.NativeConfirmed ? "sim" : "incerto"),
                    String.Format("Janelas usadas {0} de {1} · menu identificado pelo runtime em {2}", bench.SampleCount, bench.Observed, bench.MenuWindows),
                    "Piores percentis entre as janelas · p95 " + p95 + " · p99 " + p99,
                    "Maior intervalo entre quadros: " + (bench.PeakIntervalUs.HasValue ? (bench.PeakIntervalUs.Value / 1000.0).ToString("0.0") + " ms" : "indisponível"),
                    "Pico de VRAM nas amostras do runtime: " + (bench.PeakVramMiB.HasValue ? bench.PeakVramMiB + " MiB" : "indisponível"),
                    "Menor margem DXGI amostrada: " + (bench.MinDxgiHeadroomMiB.HasValue ? bench.MinDxgiHeadroomMiB + " MiB" : "indisponível"),
                    "Intervalos acima do orçamento de 26 FPS: " + (bench.NativeConfirmed && !graphics.HasGeneration && bench.Over26Budget.HasValue ?
                        String.Format("{0} de {1} intervalos acima de 38,462 ms", bench.Over26Budget, bench.FrameCount) : "sem confirmação"),
                    scene ? "A seleção do trecho é manual. Menus, pausas e carregamentos dentro do intervalo entram nas estatísticas." :
                        "O trajeto requer pelo menos 10 janelas de 1.000 comandos de desenho ou mais, ao longo de pelo menos 45 s.",
                    scene ? "" : limit.Checked ?
                        "Meta a 30 FPS. Mediana ≥29,7 FPS, pior janela ≥26 FPS e ≥90% das janelas com ≥29,5 FPS e p95 ≤38,5 ms. Até 5% dos intervalos podem passar de 38,462 ms quando o log registra essa contagem." :
                        "Meta de folga com limite de 60 FPS. Mediana ≥40 FPS.",
                    "O 1% low exige uma série por quadro. P95 e p99 acima são percentis de janelas individuais.",
                    bench.WorkSummary == null ? "Atribuição por etapa indisponível neste runtime." :
                        "Custos em " + bench.WorkWindows + " janelas" + Environment.NewLine + bench.WorkSummary,
                    bench.WorstWorkSummary ?? "",
                    gpuCapture ? "Os timestamps da captura podem alterar o tempo de quadro." : "",
                    gpuCapture ? bench.GpuPassSummary ?? "Etapas da GPU indisponíveis nas janelas da medição." : "",
                    "Os tempos de CPU, GPU e streaming podem ocorrer em paralelo.",
                    lastView.FirstWorld == null ? "Primeira entrada no mundo sem marcador." : lastView.FirstWorld.Details,
                    lastView.LastTransition == null || lastView.LastTransition.Kind == "first_world" ? "" : lastView.LastTransition.Details,
                    "Log: " + Path.GetFileName(session.LogPath), "", bench.WindowDetails
                }), new UTF8Encoding(false));
            }
            catch (IOException ex) { result.Text += " · Falha ao salvar: " + ex.Message; }
            catch (UnauthorizedAccessException ex) { result.Text += " · Falha ao salvar: " + ex.Message; }
        }

        private void OpenLogs()
        {
            try
            {
                Directory.CreateDirectory(Installation.Logs);
                Process.Start(new ProcessStartInfo { FileName = Installation.Logs, UseShellExecute = true });
            }
            catch (IOException ex) { SetStatus(ex.Message, true); }
            catch (UnauthorizedAccessException ex) { SetStatus(ex.Message, true); }
            catch (Win32Exception ex) { SetStatus(ex.Message, true); }
        }

        private void SetStatus(string text, bool caution)
        {
            status.Text = text;
            status.ForeColor = caution ? LauncherStyle.Caution : LauncherStyle.Muted;
        }
    }
}
