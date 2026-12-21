using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RadeonCity
{
    internal static class UiLayoutTests
    {
        internal static void Verify(string output)
        {
            var fixture = MakeFixture(output);
            var gpu = new RadeonHardware("AMD Radeon RX 7600", 8UL << 30, 0x7480);
            var screens = new[] { new Size(1280, 720), new Size(1366, 768), new Size(1920, 1080) };
            foreach (Size screen in screens)
                foreach (float scale in new[] { 1F, 1.25F, 1.5F })
                    CheckLayout(fixture, gpu, screen, scale);

            using (var form = new LauncherForm(fixture, gpu))
            {
                form.ShowInTaskbar = false;
                form.Show();
                var tabs = Find<TabControl>(form, "MainTabs");
                var play = Find<Button>(form, "PrimaryAction");
                Require(play.Enabled && play.Text == "&Jogar", "A instalação simulada deve deixar Jogar disponível.");
                tabs.SelectedIndex = 2;
                Application.DoEvents();
                var mode = Descendants(tabs.SelectedTab).OfType<ComboBox>().Single(combo => combo.AccessibleName == "Modo do runtime");
                Require(mode.Focus() && mode.Focused, "Seletor do motor sem foco.");
                mode.DroppedDown = true;
                Application.DoEvents();
                Require(mode.DroppedDown, "A lista nativa do seletor não abriu.");
                mode.DroppedDown = false;
                mode.SelectedIndex = 0;
                Require(mode.SelectedItem.ToString() == "Sherex oficial", "Troca de motor não manteve a seleção nativa.");
                mode.SelectedIndex = 1;
                var runtimePath = FindPath(form, "Pasta do runtime");
                runtimePath.Text = fixture.Preferences.Sherex;

                var keyboard = Descendants(tabs.SelectedTab).OfType<CheckBox>().Single(box => box.Text == "Jogar com teclado e mouse");
                bool before = keyboard.Checked;
                Require(keyboard.Focus() && keyboard.Focused, "Interruptor sem foco.");
                SendMessage(keyboard.Handle, 0x0100, (IntPtr)Keys.Space, IntPtr.Zero);
                SendMessage(keyboard.Handle, 0x0101, (IntPtr)Keys.Space, IntPtr.Zero);
                Require(keyboard.Checked != before, "Espaço não alterou o interruptor.");
                keyboard.Checked = before;
                play.PerformClick();
                var status = Descendants(form).OfType<Label>().Single(label => label.AccessibleName == "Estado do launcher");
                Require(status.Text.StartsWith("Selecione o Sherex AMD ", StringComparison.Ordinal),
                    "Jogar não acionou a validação real no pacote simulado.");
                runtimePath.Text = Path.Combine(output, "inexistente");
                Require(play.Enabled && play.Text == "&Instalar runtimes" && status.Text.Length > 0,
                    "Uma instalação incompleta deve oferecer Instalar runtimes.");
                runtimePath.Text = fixture.Preferences.Sherex;
                Require(play.Enabled && play.Text == "&Jogar" && status.Text == "Tudo pronto para jogar.",
                    "Jogar não voltou ao estado pronto.");
                var gamePath = FindPath(form, "Pasta do jogo");
                gamePath.Text = "";
                Require(!play.Enabled && play.Text == "&Jogar", "A falta do jogo não deve sugerir reinstalar os runtimes.");
                gamePath.Text = fixture.Preferences.Game;

                Point original = form.Location;
                form.Location = new Point(original.X + 3, original.Y + 3);
                Require(form.Location != original, "Janela não se moveu.");
                form.Location = original;
                form.WindowState = FormWindowState.Maximized;
                Require(form.WindowState == FormWindowState.Maximized, "Maximização falhou.");
                form.WindowState = FormWindowState.Minimized;
                Require(form.WindowState == FormWindowState.Minimized, "Minimização falhou.");
                form.WindowState = FormWindowState.Normal;
                Application.DoEvents();
                Capture(form, Path.Combine(output, "RadeonCity_Interface_Windows.png"));
            }

            var graphics = GraphicsOptions.FromPreset(Preset.All[Preset.City30Index]);
            graphics.Scale = "0.77";
            graphics.FsrVersion = "4";
            graphics.DrawPercent = graphics.CrowdPercent = graphics.TrafficPercent = 75;
            using (var editor = new GraphicsForm(graphics, RuntimeVariant.RadeonCity))
            {
                editor.ShowInTaskbar = false;
                editor.Show();
                var tabs = Find<TabControl>(editor, "MainTabs");
                tabs.SelectedIndex = 1;
                Require(Descendants(tabs.SelectedTab).OfType<GraphicsSlider>().Count(slider => slider.Value == 75) == 3,
                    "O editor alterou os valores de entrada.");
                Application.DoEvents();
                Capture(editor, Path.Combine(output, "RadeonCity_Editor_Windows.png"));
            }
        }

        private static Installation MakeFixture(string output)
        {
            string directory = Path.Combine(output, "ui-fixture");
            string sherex = Directory.CreateDirectory(Path.Combine(directory, "sherex")).FullName;
            string game = Directory.CreateDirectory(Path.Combine(directory, "game")).FullName;
            Directory.CreateDirectory(Path.Combine(sherex, "shader-replace-amd-wide"));
            Touch(Path.Combine(sherex, Installation.RuntimeFile));
            Touch(Path.Combine(sherex, Installation.ExperimentalFile));
            Touch(Path.Combine(sherex, "D3D12", "D3D12Core.dll"));
            Touch(Path.Combine(sherex, "fsr", "amd_fidelityfx_loader_dx12.dll"));
            Touch(Path.Combine(sherex, "fsr", "amd_fidelityfx_upscaler_dx12.dll"));
            Touch(Path.Combine(game, Installation.GameFile));

            var installation = new Installation();
            installation.Preferences.Sherex = sherex;
            installation.Preferences.Game = game;
            installation.Preferences.RuntimeVariant = (int)RuntimeVariant.RadeonCity;
            installation.Preferences.PresetIndex = Preset.City30Index;
            installation.Preferences.Limit = true;
            installation.Preferences.StandardAmd = false;
            installation.Preferences.Keyboard = true;
            return installation;
        }

        private static void Touch(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, new byte[0]);
        }

        private static void CheckLayout(Installation installation, RadeonHardware gpu, Size screen, float scale)
        {
            using (var form = new LauncherForm(installation, gpu))
            {
                form.Opacity = 0;
                form.ShowInTaskbar = false;
                form.Show();
                var area = new Size(screen.Width, screen.Height - 44);
                if (scale != 1F) form.Scale(new SizeF(scale, scale));
                form.MinimumSize = new Size(Math.Min(form.MinimumSize.Width, area.Width), Math.Min(form.MinimumSize.Height, area.Height));
                form.Size = new Size(Math.Min(form.Width, area.Width), Math.Min(form.Height, area.Height));

                var tabs = Find<TabControl>(form, "MainTabs");
                var footer = Find<Button>(form, "PrimaryAction");
                foreach (TabPage page in tabs.TabPages)
                {
                    tabs.SelectedTab = page;
                    Application.DoEvents();
                    var view = Find<Panel>(page, "PageViewport");
                    var content = view.Controls[0];
                    Require(view.ClientSize.Height > 80, "A área rolável perdeu espaço em " + page.Text);
                    Require(!view.HorizontalScroll.Visible, "A página requer rolagem horizontal em " + page.Text);
                    if (content.Height > view.ClientSize.Height)
                    {
                        Require(view.VerticalScroll.Visible, "A página corta conteúdo sem barra em " + page.Text);
                        view.AutoScrollPosition = new Point(0, content.Height);
                        Require(view.AutoScrollPosition.Y < 0 && content.Bottom <= view.ClientSize.Height + 1,
                            "Não foi possível alcançar o fim de " + page.Text);
                    }
                    Rectangle client = form.RectangleToScreen(form.ClientRectangle);
                    Rectangle button = footer.RectangleToScreen(footer.ClientRectangle);
                    Rectangle navigation = tabs.RectangleToScreen(tabs.ClientRectangle);
                    Require(client.Contains(button) && navigation.Bottom <= button.Top,
                        String.Format("Rodapé cortado ou sobreposto em {0}. Janela {1}, abas {2}, botão {3}.",
                            page.Text, client, navigation, button));
                }
                Console.WriteLine(String.Format(CultureInfo.InvariantCulture,
                    "UI {0} × {1}, escala simulada {2:0%}: quatro abas, rolagem vertical e rodapé OK.", screen.Width, screen.Height, scale));
            }
        }

        private static T Find<T>(Control root, string name) where T : Control
        {
            return Descendants(root).OfType<T>().Single(control => control.Name == name);
        }

        private static TextBox FindPath(Control root, string name)
        {
            return Descendants(root).OfType<TextBox>().Single(control => control.AccessibleName == name);
        }

        private static System.Collections.Generic.IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control descendant in Descendants(child)) yield return descendant;
            }
        }

        private static void Capture(Form form, string path)
        {
            using (var bitmap = new Bitmap(form.Width, form.Height))
            using (Graphics surface = Graphics.FromImage(bitmap))
            {
                IntPtr target = surface.GetHdc();
                bool captured;
                try { captured = PrintWindow(form.Handle, target, 2); }
                finally { surface.ReleaseHdc(target); }
                if (captured) bitmap.Save(path, ImageFormat.Png);
                else Console.WriteLine("Captura indisponível para " + form.Text + ".");
            }
        }

        private static void Require(bool condition, string reason)
        {
            if (!condition) throw new InvalidOperationException(reason);
        }

        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PrintWindow(IntPtr window, IntPtr target, int flags);

        [DllImport("user32.dll", EntryPoint = "SendMessageW", ExactSpelling = true)]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr key, IntPtr parameter);
    }
}
