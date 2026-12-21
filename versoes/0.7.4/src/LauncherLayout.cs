using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RadeonCity
{
    internal sealed partial class LauncherForm
    {
        public LauncherForm(Installation installation, RadeonHardware hardware)
        {
            SuspendLayout();
            this.installation = installation;
            this.hardware = hardware;
            var prefs = installation.Preferences;
            Text = "Radeon City " + Installation.Version;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10F);
            BackColor = LauncherStyle.Background;
            ForeColor = LauncherStyle.Text;
            ClientSize = new Size(1056, 780);
            MinimumSize = new Size(720, 438);

            var root = LauncherStyle.Column(260, 0, 68);
            root.Padding = new Padding(12, 0, 12, 2);
            Controls.Add(root);

            root.Controls.Add(new HeroBanner(hardware), 0, 0);
            root.SizeChanged += delegate { AdjustHeaderHeight(root); };

            var tabs = LauncherStyle.Tabs("Jogar", "Desempenho", "Avançado");
            toolsPage = new LauncherToolsPage(OpenSaveTools, OpenModTools, () => OpenRuntimeDownload(false));
            tabs.TabPages.Add(toolsPage);
            root.Controls.Add(tabs, 0, 1);

            var home = LauncherStyle.Column(205, 12, 178, 0);
            home.MinimumSize = new Size(0, 395);
            LauncherStyle.PlaceScrollable(tabs.TabPages[0], home);
            var setup = LauncherStyle.Card(29, 26, installation.IsPortable ? 0 : 25,
                installation.IsPortable ? 0 : 36, 24, 36);
            home.Controls.Add(setup, 0, 0);
            setup.Controls.Add(LauncherStyle.Label("Instalação", LauncherStyle.Text, 14, true), 0, 0);
            setup.Controls.Add(LauncherStyle.Label(installation.IsPortable ? "Motor incluído. Selecione a pasta do jogo." :
                "Instale os runtimes e selecione a pasta do jogo.", LauncherStyle.Muted), 0, 1);
            runtimePath = FolderField(setup, "Pasta do runtime", prefs.Sherex, 2, out chooseRuntime);
            if (installation.IsPortable)
            {
                foreach (Control control in setup.Controls)
                    if (setup.GetRow(control) == 2 || setup.GetRow(control) == 3) control.Visible = false;
                setup.RowStyles[2].SizeType = setup.RowStyles[3].SizeType = SizeType.Absolute;
            }
            gamePath = FolderField(setup, "Pasta do jogo", prefs.Game, 4, out chooseGame);

            var profile = LauncherStyle.Card(29, 38, 42, 28, 0);
            home.Controls.Add(profile, 0, 2);
            profile.Controls.Add(LauncherStyle.Label("Perfil de jogo", LauncherStyle.Text, 14, true), 0, 0);
            var profileRow = LauncherStyle.Split(168);
            presets = LauncherStyle.Select("Perfil de jogo");
            presets.Items.AddRange(Preset.All);
            if (prefs.CustomGraphics != null) presets.Items.Add("Personalizado");
            presets.SelectedIndex = Math.Max(0, Math.Min(prefs.PresetIndex, presets.Items.Count - 1));
            editGraphics = LauncherStyle.Button("Ajustar gráficos");
            profileRow.Controls.Add(presets, 0, 0);
            profileRow.Controls.Add(editGraphics, 2, 0);
            profile.Controls.Add(profileRow, 0, 1);
            description = LauncherStyle.Label("", LauncherStyle.Muted);
            profile.Controls.Add(description, 0, 2);
            profileHint = LauncherStyle.Label("", LauncherStyle.Muted, 9);
            profile.Controls.Add(profileHint, 0, 3);

            var diagnostics = LauncherStyle.Column(164, 12, 232, 0);
            diagnostics.MinimumSize = new Size(0, 408);
            LauncherStyle.PlaceScrollable(tabs.TabPages[1], diagnostics);
            var live = LauncherStyle.Card(34, 33, 29, 44);
            diagnostics.Controls.Add(live, 0, 0);
            live.Controls.Add(LauncherStyle.Label("Sessão", LauncherStyle.Text, 14, true), 0, 0);
            metrics = LauncherStyle.Label("Aguardando o jogo", LauncherStyle.Good, 13, true);
            live.Controls.Add(metrics, 0, 1);
            renderInfo = LauncherStyle.Label("A resolução renderizada aparece após carregar o jogo.", LauncherStyle.Muted);
            live.Controls.Add(renderInfo, 0, 2);
            startup = LauncherStyle.Label("", LauncherStyle.Muted);
            live.Controls.Add(startup, 0, 3);
            var test = LauncherStyle.Card(33, 34, 32, 65, 40);
            diagnostics.Controls.Add(test, 0, 2);
            test.Controls.Add(LauncherStyle.Label("Benchmark de FPS", LauncherStyle.Text, 14, true), 0, 0);
            test.Controls.Add(LauncherStyle.Label("Após 8 segundos, o launcher mede 60 segundos e salva o resultado com os logs.", LauncherStyle.Muted), 0, 1);
            benchmarkScenario = LauncherStyle.Select("Trecho do benchmark");
            benchmarkScenario.Items.AddRange(new[] { "Trajeto na cidade", "Cutscene ou retorno da pausa" });
            benchmarkScenario.SelectedIndex = 0;
            test.Controls.Add(benchmarkScenario, 0, 2);
            result = LauncherStyle.Label("O resultado aparece aqui e é salvo com os logs da sessão.", LauncherStyle.Text);
            test.Controls.Add(result, 0, 3);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false };
            measure = LauncherStyle.Button("&Iniciar benchmark");
            measure.AccessibleName = "Iniciar benchmark";
            openLogs = LauncherStyle.Button("Abrir logs");
            measure.Dock = openLogs.Dock = DockStyle.None;
            measure.Size = new Size(174, 34);
            openLogs.Size = new Size(119, 34);
            measure.Margin = new Padding(0, 0, 12, 0);
            actions.Controls.Add(measure);
            actions.Controls.Add(openLogs);
            test.Controls.Add(actions, 0, 4);

            var advanced = new TableLayoutPanel { ColumnCount = 3, Dock = DockStyle.Fill,
                Margin = Padding.Empty, MinimumSize = new Size(0, 356) };
            advanced.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            advanced.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 12));
            advanced.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            LauncherStyle.PlaceScrollable(tabs.TabPages[2], advanced);
            var launch = LauncherStyle.Card(35, 40, 34, 38, 38, 38, 38, 38, 0);
            launch.Padding = new Padding(20);
            advanced.Controls.Add(launch, 0, 0);
            launch.Controls.Add(LauncherStyle.Heading("Inicialização", false), 0, 0);
            var engine = LauncherStyle.Split(148, 8);
            engine.Controls.Add(LauncherStyle.Label("Motor do jogo", LauncherStyle.Text), 0, 0);
            runtime = LauncherStyle.Select("Modo do runtime");
            runtime.Items.AddRange(new object[] { "Sherex oficial", "Radeon City" });
            runtime.SelectedIndex = prefs.RuntimeVariant;
            runtimeDirectoryVariant = (RuntimeVariant)prefs.RuntimeVariant;
            engine.Controls.Add(runtime, 2, 0);
            launch.Controls.Add(engine, 0, 1);
            launch.Controls.Add(LauncherStyle.Label("Radeon City usa o Sherex AMD " + Installation.Sherex2428Version + ".", LauncherStyle.Muted, 9), 0, 2);
            limit = Toggle(launch, "Limitar a 30 FPS", 3, prefs.Limit);
            keyboard = Toggle(launch, "Jogar com teclado e mouse", 4, prefs.Keyboard);
            fastPipelines = Toggle(launch, "Priorizar pipelines da abertura", 5, prefs.FastPipelineStartup);
            rtOff = Toggle(launch, "Desligar ray tracing (experimental)", 6, prefs.RayTracingOff);
            sherexCustomProfile = Toggle(launch, "Perfil Radeon City · 2.5.28", 7, prefs.SherexCustomProfile);

            var experiments = LauncherStyle.Card(35, 38, 36, 36, 36, 36, 36, 36, 0);
            experiments.Padding = new Padding(20);
            advanced.Controls.Add(experiments, 2, 0);
            experiments.Controls.Add(LauncherStyle.Heading("Desempenho avançado", true), 0, 0);
            experiments.Controls.Add(LauncherStyle.Label("As opções disponíveis dependem do perfil e do motor selecionados.", LauncherStyle.Muted, 9), 0, 1);
            standardAmd = Toggle(experiments, "Usar caminho AMD padrão", 2, prefs.StandardAmd ?? CurrentGraphics.StandardAmd);
            compactBackoff = Toggle(experiments, "Espaçar tentativas de compactação", 3, true);
            pacedCompaction = Toggle(experiments, "Compactar texturas em lotes", 4, prefs.PacedTextureCompaction.GetValueOrDefault());
            submitAhead = Toggle(experiments, "Antecipar comandos à GPU", 5, prefs.SubmitAhead);
            adaptive30 = Toggle(experiments, "Ajustar distância conforme o FPS", 6, prefs.AdaptiveDetail30);
            profileGpu = Toggle(experiments, "Capturar etapas da GPU", 7, false);

            var footer = LauncherStyle.Card(0);
            footer.Padding = new Padding(16, 7, 16, 8);
            footer.Margin = new Padding(0, 4, 0, 0);
            status = LauncherStyle.Label("", LauncherStyle.Muted, 9.5F);
            status.AccessibleName = "Estado do launcher";
            play = LauncherStyle.Button("&Jogar", true);
            play.Name = "PrimaryAction";
            var action = LauncherStyle.Split(232);
            action.Controls.Add(status, 0, 0);
            action.Controls.Add(play, 2, 0);
            footer.Controls.Add(action, 0, 0);
            root.Controls.Add(footer, 0, 2);
            AcceptButton = play;

            var help = new ToolTip { AutoPopDelay = 10000 };
            status.TextChanged += delegate { help.SetToolTip(status, status.Text); };
            help.SetToolTip(runtimePath, "O Radeon City preenche esta pasta depois da instalação. Você também pode selecionar uma instalação existente.");
            help.SetToolTip(gamePath, "Onde está o arquivo " + Installation.GameFile + ".");
            help.SetToolTip(fastPipelines, "Prioriza os pipelines usados em sessões anteriores quando há histórico.");
            help.SetToolTip(adaptive30, "Permite reduzir a distância de desenho. Perfis de cidade densa mantêm o valor definido.");
            help.SetToolTip(submitAhead, "Prepara e envia comandos em paralelo quando o perfil permite.");
            help.SetToolTip(compactBackoff, "Espaça novas tentativas quando a compactação deixa de liberar VRAM.");
            help.SetToolTip(profileGpu, "Para Radeon City e Sherex 2.5.28. Os timestamps ajudam no diagnóstico e podem alterar o tempo de quadro.");
            help.SetToolTip(sherexCustomProfile, "No Sherex 2.5.28, usa a escala e o upscaler do launcher e segue as opções de sombras da configuração do jogo.");
            help.SetToolTip(pacedCompaction, "Distribui a reorganização da VRAM ao longo dos quadros.");
            help.SetToolTip(rtOff, "Muda a iluminação e pode causar falhas visuais em algumas cenas.");
            help.SetToolTip(standardAmd, "Usa as rotinas AMD padrão em vez das rotinas específicas da RX 7600.");
            help.SetToolTip(measure, "Volte ao jogo na contagem regressiva. Use o mesmo trecho e deixe a geração de quadros desligada para medir FPS renderizados.");

            play.Click += delegate {
                if (needsRuntime) OpenRuntimeDownload(true);
                else Play();
            };
            editGraphics.Click += delegate { EditGraphics(); };
            presets.SelectedIndexChanged += delegate {
                if (ActivePreset != null && CurrentGraphics.DenseCity) limit.Checked = true;
                standardAmd.Checked = CurrentGraphics.StandardAmd;
                UpdateProfileDescription();
                RefreshControls();
            };
            runtime.SelectedIndexChanged += delegate { ChangeRuntime(); };
            limit.CheckedChanged += delegate { RefreshControls(); };
            standardAmd.CheckedChanged += delegate { RefreshControls(); };
            measure.Click += delegate { BeginBenchmark(); };
            benchmarkScenario.SelectedIndexChanged += delegate { RefreshControls(); };
            chooseRuntime.Click += delegate { Choose(runtimePath); };
            chooseGame.Click += delegate { Choose(gamePath); };
            openLogs.Click += delegate { OpenLogs(); };
            runtimePath.TextChanged += delegate { RefreshControls(); };
            gamePath.TextChanged += delegate { RefreshControls(); };
            FormClosing += delegate(object sender, FormClosingEventArgs args) {
                if (session == null) return;
                args.Cancel = true;
                SetStatus("Salve e feche o jogo primeiro para encerrar o registro da sessão.", true);
            };
            FormClosed += delegate { timer.Dispose(); help.Dispose(); };
            timer = new Timer { Interval = 400 };
            timer.Tick += delegate { UpdateSession(); };
            timer.Start();
            UpdateProfileDescription();
            RefreshControls();
            AutoScaleDimensions = new SizeF(96F, 96F);
            ResumeLayout(true);
            AdjustHeaderHeight(root);
        }

        private void AdjustHeaderHeight(TableLayoutPanel root)
        {
            int maximum = (int)Math.Round(266 * DeviceDpi / 96F);
            int minimum = (int)Math.Round(88 * DeviceDpi / 96F);
            int height = Math.Min(maximum, Math.Max(minimum, root.ClientSize.Height / 3));
            if (root.RowStyles[0].Height != height) root.RowStyles[0].Height = height;
        }

        private static TextBox FolderField(TableLayoutPanel parent, string name, string path, int captionRow, out Button choose)
        {
            parent.Controls.Add(LauncherStyle.Label(name, LauncherStyle.Text, 10, true), 0, captionRow);
            var row = LauncherStyle.Split(119);
            var input = new TextBox { Text = path, AccessibleName = name,
                Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 0), BackColor = LauncherStyle.Input,
                ForeColor = LauncherStyle.Text, BorderStyle = BorderStyle.FixedSingle };
            choose = LauncherStyle.Button("Escolher…");
            choose.AccessibleName = "Escolher " + name.ToLowerInvariant();
            row.Controls.Add(LauncherStyle.PathInput(input), 0, 0);
            row.Controls.Add(choose, 2, 0);
            parent.Controls.Add(row, 0, captionRow + 1);
            return input;
        }

        private static CheckBox Toggle(TableLayoutPanel parent, string text, int row, bool enabled)
        {
            var control = new DarkCheckBox { Text = text, Checked = enabled, Dock = DockStyle.Fill,
                Margin = Padding.Empty, BackColor = Color.Transparent, ForeColor = LauncherStyle.Text, AutoEllipsis = true };
            parent.Controls.Add(control, 0, row);
            return control;
        }

        private sealed class DarkCheckBox : CheckBox
        {
            internal DarkCheckBox()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                Cursor = Cursors.Hand;
            }

            protected override void OnPaint(PaintEventArgs e)
            {

                if (Width < 50 || Height < 20) return;
                LauncherStyle.PaintControlSurface(this, e.Graphics);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int trackWidth = LauncherStyle.Pixels(e.Graphics, 40);
                int height = LauncherStyle.Pixels(e.Graphics, 22);
                int inset = LauncherStyle.Pixels(e.Graphics, 3);
                int knobSize = height - 2 * inset;
                var track = new Rectangle(Width - trackWidth - inset, (Height - height) / 2, trackWidth, height);
                bool active = Enabled && Checked;
                using (var path = LauncherStyle.Rounded(track, track.Height / 2))
                using (var fill = new SolidBrush(active ? LauncherStyle.Accent : LauncherStyle.Input))
                using (var rim = new Pen(active ? LauncherStyle.Accent : LauncherStyle.ControlBorder))
                using (var knob = new SolidBrush(Enabled && Checked ? LauncherStyle.Text : LauncherStyle.Muted))
                {
                    e.Graphics.FillPath(fill, path);
                    e.Graphics.DrawPath(rim, path);
                    e.Graphics.FillEllipse(knob, Checked ? track.Right - knobSize - inset : track.X + inset, track.Y + inset, knobSize, knobSize);
                }
                var text = new Rectangle(0, 0, track.X - 10, Height);
                TextRenderer.DrawText(e.Graphics, Text, Font, text, Enabled ? LauncherStyle.Text : LauncherStyle.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -1, -3));
            }
        }

    }
}
