using System;
using System.Drawing;
using System.Windows.Forms;

namespace RadeonCity
{
    internal sealed class GraphicsForm : LauncherWindow
    {
        private readonly ComboBox resolution, upscaler, fsrVersion, scale, textures, nearTextures, generation, display, depth, glass, vram, adaptiveDetail;
        private readonly GraphicsSlider distance, crowd, traffic;
        private readonly Label hint, memoryCaption, memoryTrend;
        private readonly Panel memoryBar;
        private readonly VramReference memory;
        private readonly bool automaticReflections;
        private readonly int initialTextures;
        private readonly bool initialReflections;
        private readonly bool standardAmd, radeonRuntime, nearTexturesSupported;
        private bool keepCityStreaming;
        public GraphicsOptions Value { get; private set; }

        public GraphicsForm(GraphicsOptions initial, RuntimeVariant variant, VramReference memory = null, bool automaticReflections = false, bool sherexNearTextures = false)
        {
            SuspendLayout();
            this.memory = memory;
            this.automaticReflections = automaticReflections;
            initialTextures = initial.TextureLevelsDown;
            initialReflections = initial.CorrectWaterAndGlass ?? automaticReflections;
            keepCityStreaming = initial.DenseCity || initial.KeepCityStreaming;
            standardAmd = initial.StandardAmd;
            radeonRuntime = variant == RuntimeVariant.RadeonCity;
            nearTexturesSupported = radeonRuntime || sherexNearTextures;
            Text = "Ajustar gráficos · Radeon City";
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10F);
            ClientSize = new Size(720, 640);
            MinimumSize = new Size(595, 503);
            BackColor = LauncherStyle.Background;
            ForeColor = LauncherStyle.Text;

            var root = LauncherStyle.Column(42, 0, 72, 42, 40);
            root.Padding = new Padding(12, 7, 12, 4);
            Controls.Add(root);
            root.Controls.Add(LauncherStyle.Label("Ajustar gráficos", LauncherStyle.Text, 21, true), 0, 0);

            var tabs = LauncherStyle.Tabs("Imagem", "Cidade e memória");
            root.Controls.Add(tabs, 0, 1);
            var image = Fields(tabs.TabPages[0]);
            var city = Fields(tabs.TabPages[1]);
            resolution = List(image, "Resolução de saída", GraphicsOptions.Resolutions, Array.IndexOf(GraphicsOptions.Resolutions, initial.Resolution));
            upscaler = List(image, "Reconstrução de imagem", new[] { "Intel XeSS", "AMD FSR", "Padrão do jogo (TAAU)" }, Array.IndexOf(GraphicsOptions.Upscalers, initial.Upscaler));
            scale = List(image, "Escala de renderização", new[] { "Desempenho · 50%", "Equilibrado · 58%", "Qualidade · 67%", "Ultra qualidade · 77%", "100%" }, Array.IndexOf(GraphicsOptions.Scales, initial.Scale));
            fsrVersion = List(image, "Versão do AMD FSR", new[] { "Automática", "FSR 3", "FSR 4" }, Array.IndexOf(GraphicsOptions.FsrVersions, initial.FsrVersion ?? "auto"));
            generation = List(image, "Geração de quadros", GraphicsOptions.GenerationLabels, Array.IndexOf(GraphicsOptions.GenerationModes, initial.Generation));
            display = List(image, "Modo de tela", new[] { "Do jogo", "Janela sem bordas", "Tela cheia exclusiva" }, Array.IndexOf(GraphicsOptions.DisplayModes, initial.Display));
            depth = List(image, "Desfoque de profundidade", new[] { "Do jogo", "Desligado", "Ligado" }, Array.IndexOf(GraphicsOptions.DepthModes, initial.DepthOfField));
            distance = Percentage(city, "Distância de detalhe (%)", initial.DrawPercent, 20);
            crowd = Percentage(city, "Pedestres (%)", initial.CrowdPercent, 0);
            traffic = Percentage(city, "Tráfego (%)", initial.TrafficPercent, 0);
            textures = List(city, "Texturas", new[] { "Completas", "Um nível abaixo", "Dois níveis abaixo" }, initial.TextureLevelsDown);
            nearTextures = List(city, "Texturas perto da câmera", new[] { "Seguir o nível de texturas", "Priorizar quando houver VRAM" },
                initial.PreferNearTextures ? 1 : 0);
            if (!nearTexturesSupported)
                nearTextures.AccessibleDescription = "Disponível no Radeon City ou Sherex oficial 2.5.28.";
            glass = List(city, "Brilhos na água e no vidro", new[] { "Automático por VRAM", "Corrigir (usa mais VRAM)", "Priorizar economia de VRAM" },
                initial.CorrectWaterAndGlass.HasValue ? (initial.CorrectWaterAndGlass.Value ? 1 : 2) : 0);
            vram = List(city, "Proteção de VRAM", new[] { "Automática", "Só nas cenas", "Equilíbrio AMD", "Bloqueio total no jogo", "Desligada" },
                Array.IndexOf(GraphicsOptions.VramModes, initial.VramProtection ?? "auto"));
            adaptiveDetail = List(city, "Ajuste automático de detalhe", new[] { "Automático · até 8 GB", "Ligado", "Desligado" },
                Array.IndexOf(GraphicsOptions.DetailModes, initial.AdaptiveDetail ?? "auto"));

            var memoryCard = LauncherStyle.Card(22, 22, 6);
            memoryCard.Margin = new Padding(0, 5, 0, 0);
            memoryCard.Padding = new Padding(12, 7, 12, 7);
            memoryCaption = LauncherStyle.Label("", LauncherStyle.Text, 9, true);
            memoryTrend = LauncherStyle.Label("", LauncherStyle.Muted, 9);
            memoryBar = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = LauncherStyle.Input };
            memoryBar.Paint += PaintMemory;
            memoryCard.Controls.Add(memoryCaption, 0, 0);
            memoryCard.Controls.Add(memoryTrend, 0, 1);
            memoryCard.Controls.Add(memoryBar, 0, 2);
            root.Controls.Add(memoryCard, 0, 2);
            hint = LauncherStyle.Label("", LauncherStyle.Muted, 9);
            root.Controls.Add(hint, 0, 3);
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill,
                WrapContents = false, Margin = Padding.Empty };
            var accept = LauncherStyle.Button("Salvar perfil", true);
            accept.Size = new Size(135, 35);
            var cancel = LauncherStyle.Button("Cancelar");
            accept.Dock = cancel.Dock = DockStyle.None;
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Size = new Size(110, 35);
            cancel.Margin = new Padding(0, 1, 10, 5);
            var reference = LauncherStyle.Button("Usar referência 75/75/75");
            reference.Dock = DockStyle.None;
            reference.Size = new Size(200, 35);
            reference.Margin = new Padding(0, 1, 10, 5);
            reference.AccessibleDescription = "Preenche 1080p, FSR 4 a 77%, detalhe, pedestres e tráfego a 75% e geração de quadros desligada. " +
                "No motor Radeon City, usa streaming e detalhe de cidade densa.";
            buttons.Controls.Add(accept);
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(reference);
            root.Controls.Add(buttons, 0, 4);
            AcceptButton = accept;
            CancelButton = cancel;
            upscaler.SelectedIndexChanged += delegate { UpdateChoices(); };
            generation.SelectedIndexChanged += delegate { UpdateChoices(); };
            textures.SelectedIndexChanged += delegate { UpdateChoices(); UpdateMemory(); };
            glass.SelectedIndexChanged += delegate { UpdateMemory(); };
            accept.Click += delegate { Apply(); };
            reference.Click += delegate { UseReference(); };
            UpdateChoices();
            UpdateMemory();
            AutoScaleDimensions = new SizeF(96F, 96F);
            ResumeLayout(true);
        }

        private static TableLayoutPanel Fields(TabPage page)
        {
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = LauncherStyle.Surface };
            var frame = LauncherStyle.Card(0);
            frame.Padding = new Padding(9, 7, 9, 9);
            frame.Controls.Add(scroll, 0, 0);
            page.Controls.Add(frame);
            var grid = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = Padding.Empty, Padding = new Padding(13, 8, 13, 8), BackColor = LauncherStyle.Surface };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            scroll.Controls.Add(grid);
            return grid;
        }

        private static void AddField(TableLayoutPanel root, string name, Control field)
        {
            int row = root.RowCount++;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
            root.Controls.Add(LauncherStyle.Label(name, LauncherStyle.Text), 0, row);
            field.AccessibleName = name;
            field.Dock = DockStyle.Fill;
            field.Margin = new Padding(3, 7, 3, 4);
            field.BackColor = LauncherStyle.Input;
            field.ForeColor = LauncherStyle.Text;
            root.Controls.Add(field, 1, row);
        }

        private static ComboBox List(TableLayoutPanel root, string name, object[] values, int selected)
        {
            var list = LauncherStyle.Select(name);
            list.Items.AddRange(values);
            list.SelectedIndex = Math.Max(0, selected);
            AddField(root, name, list);
            return list;
        }

        private static GraphicsSlider Percentage(TableLayoutPanel root, string name, int value, int minimum)
        {
            var input = new GraphicsSlider(minimum, value);
            AddField(root, name, input);
            return input;
        }

        private int TextureTrend { get { return (memory == null ? initialTextures : memory.Textures).CompareTo(textures.SelectedIndex); } }
        private int ReflectionTrend
        {
            get
            {
                bool proposed = glass.SelectedIndex == 0 ? automaticReflections : glass.SelectedIndex == 1;
                return proposed.CompareTo(memory == null ? initialReflections : memory.Reflections);
            }
        }

        private void UpdateMemory()
        {
            memoryCaption.Text = memory == null ? "VRAM · sem leitura DXGI para esta pasta de jogo" :
                String.Format("VRAM no último log · {0:0.0} / {1:0.0} GiB de orçamento DXGI", memory.Used / 1024.0, memory.Budget / 1024.0);
            int texturesChange = TextureTrend, reflectionsChange = ReflectionTrend;
            bool mixed = texturesChange * reflectionsChange < 0;
            int trend = texturesChange + reflectionsChange;
            memoryTrend.Text = mixed ? "Tendência estimada · ajustes com efeitos opostos" :
                trend > 0 ? "Tendência estimada · maior uso de VRAM" :
                trend < 0 ? "Tendência estimada · menor uso de VRAM" :
                "Texturas e reflexos mantidos";
            memoryBar.Invalidate();
        }

        private void PaintMemory(object sender, PaintEventArgs e)
        {
            int texturesChange = TextureTrend, reflectionsChange = ReflectionTrend;
            int trend = texturesChange + reflectionsChange;
            Color color = texturesChange * reflectionsChange < 0 ? LauncherStyle.NeonCoral :
                trend > 0 ? LauncherStyle.Caution : trend < 0 ? LauncherStyle.Good : LauncherStyle.NeonViolet;
            if (memory == null) return;
            ratioBar(e.Graphics, color);
        }

        private void ratioBar(Graphics surface, Color color)
        {
            double ratio = Math.Min(1, (double)memory.Used / memory.Budget);
            if (memory.Used >= memory.Budget) color = LauncherStyle.Accent;
            using (var fill = new SolidBrush(color))
                surface.FillRectangle(fill, 0, 0, (int)Math.Round(memoryBar.Width * ratio), memoryBar.Height);
        }

        private void UpdateChoices()
        {
            bool taa = upscaler.SelectedIndex == 2;
            if (taa && generation.SelectedIndex != 0) generation.SelectedIndex = 0;
            scale.Enabled = generation.Enabled = !taa;
            fsrVersion.Enabled = upscaler.SelectedIndex == 1;
            nearTextures.Enabled = nearTexturesSupported && textures.SelectedIndex == 1;
            if (taa) hint.Text = "O TAAU usa a escala do jogo. XeSS e FSR permitem escolher a escala e a geração de quadros.";
            else if (generation.SelectedIndex == 2 || generation.SelectedIndex == 3)
                hint.Text = "A geração 3× e 4× é experimental. O runtime pode usar 2×.";
            else if (generation.SelectedIndex > 0)
                hint.Text = "A geração intercala quadros. Desligue esta opção para medir o FPS renderizado.";
            else hint.Text = "O perfil Personalizado será aplicado na próxima abertura do jogo.";
        }

        private void UseReference()
        {
            resolution.SelectedItem = "1920x1080";
            upscaler.SelectedIndex = Array.IndexOf(GraphicsOptions.Upscalers, "fsr");
            fsrVersion.SelectedIndex = Array.IndexOf(GraphicsOptions.FsrVersions, "4");
            scale.SelectedIndex = Array.IndexOf(GraphicsOptions.Scales, "0.77");
            generation.SelectedIndex = Array.IndexOf(GraphicsOptions.GenerationModes, "off");
            distance.Value = crowd.Value = traffic.Value = 75;
            keepCityStreaming = true;
            hint.Text = radeonRuntime
                ? "Referência carregada com streaming e detalhe de cidade densa. Salve para aplicar."
                : "Referência carregada. Salve para aplicar.";
        }

        private void Apply()
        {
            var graphics = new GraphicsOptions {
                Resolution = GraphicsOptions.Resolutions[resolution.SelectedIndex],
                Upscaler = GraphicsOptions.Upscalers[upscaler.SelectedIndex], Scale = GraphicsOptions.Scales[scale.SelectedIndex],
                FsrVersion = GraphicsOptions.FsrVersions[fsrVersion.SelectedIndex],
                TextureLevelsDown = textures.SelectedIndex, DrawPercent = distance.Value, CrowdPercent = crowd.Value,
                TrafficPercent = traffic.Value, Generation = GraphicsOptions.GenerationModes[generation.SelectedIndex],
                Display = GraphicsOptions.DisplayModes[display.SelectedIndex], DepthOfField = GraphicsOptions.DepthModes[depth.SelectedIndex],
                CorrectWaterAndGlass = glass.SelectedIndex == 0 ? (bool?)null : glass.SelectedIndex == 1,
                VramProtection = GraphicsOptions.VramModes[vram.SelectedIndex],
                AdaptiveDetail = GraphicsOptions.DetailModes[adaptiveDetail.SelectedIndex],
                KeepCityStreaming = keepCityStreaming, StandardAmd = standardAmd,
                PreferNearTextures = nearTextures.SelectedIndex == 1
            };
            if (!graphics.IsValid()) return;
            Value = graphics;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
