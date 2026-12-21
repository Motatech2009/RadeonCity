using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace RadeonCity
{
    internal sealed class ModsProfile
    {
        private readonly string directory;
        internal readonly string Key;

        internal ModsProfile(string home, string game, int preset)
        {
            if (String.IsNullOrWhiteSpace(game) || !Path.IsPathRooted(game) || !Directory.Exists(game) || preset < 0)
                throw new ArgumentException("Selecione a pasta do jogo e um perfil antes de configurar mods.");
            string identity = new DirectoryInfo(game).FullName.TrimEnd(Path.DirectorySeparatorChar)
                .ToUpperInvariant() + "\n" + preset.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Key = Digest(Encoding.UTF8.GetBytes(identity));
            directory = Path.Combine(home, "mods", Key);
        }

        internal bool IsEnabled(Preferences prefs)
        {
            return prefs.EnabledModProfiles != null && prefs.EnabledModProfiles.Contains(Key);
        }

        internal void SetEnabled(Preferences prefs, bool enabled)
        {
            if (prefs.EnabledModProfiles == null) prefs.EnabledModProfiles = new List<string>();
            prefs.EnabledModProfiles.RemoveAll(key => key == Key);
            if (enabled) prefs.EnabledModProfiles.Add(Key);
        }

        internal string[] Files()
        {
            RequireRegularPath(directory);
            return Directory.Exists(directory)
                ? Directory.GetFiles(directory).Where(IsModFile).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).ToArray()
                : new string[0];
        }

        internal void Import(string source)
        {
            if (!IsModFile(source))
                throw new ArgumentException("Selecione um mod no formato .dll ou .asi.");
            RequireRegularPath(source);
            RequireRegularPath(directory);
            Directory.CreateDirectory(directory);
            string target = Path.Combine(directory, Path.GetFileName(source));
            if (File.Exists(target))
                throw new IOException("Já existe um mod com esse nome. Arquive o atual antes de importar outro.");
            string staged = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.Copy(source, staged);
                RequireX64Plugin(staged, Path.GetFileName(source));
                File.Move(staged, target);
            }
            finally
            {
                if (File.Exists(staged)) File.Delete(staged);
            }
        }

        internal string Archive(string name)
        {
            string source = Files().Single(path => String.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase));
            RequireRegularPath(source);
            string archive = Path.Combine(directory, "arquivados");
            RequireRegularPath(archive);
            string version = Path.Combine(archive, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(version);
            string target = Path.Combine(version, Path.GetFileName(source));
            File.Move(source, target);
            return target;
        }

        internal string ArchiveDirectory()
        {
            string archive = Path.Combine(directory, "arquivados");
            RequireRegularPath(archive);
            Directory.CreateDirectory(archive);
            return archive;
        }

        internal string ValidateForLaunch(string runtimeDirectory)
        {
            if (!Directory.Exists(runtimeDirectory))
                throw new ArgumentException("Selecione a pasta do motor Radeon City.");
            string adjacent = Path.Combine(runtimeDirectory, "mods");
            RequireRegularPath(adjacent);
            if (Directory.Exists(adjacent) && Directory.GetFiles(adjacent).Any(IsModFile))
                throw new InvalidOperationException("Há plugins na pasta mods ao lado do motor. Use uma instalação do runtime sem plugins nessa pasta para que só sejam carregados os mods do perfil.");
            var files = Files();
            if (files.Length == 0)
                throw new InvalidOperationException("Importe pelo menos um mod local para ativar o perfil.");
            foreach (string file in files)
            {
                RequireRegularPath(file);
                RequireX64Plugin(file, Path.GetFileName(file));
            }
            return directory;
        }

        internal static void Configure(string home, Preferences prefs, RuntimeVariant variant, string game, string runtimeDirectory,
            System.Collections.Specialized.StringDictionary environment)
        {
            environment["LARP_NO_MODS"] = "1";
            if (variant != RuntimeVariant.RadeonCity || prefs.EnabledModProfiles == null || prefs.EnabledModProfiles.Count == 0)
                return;
            var profile = new ModsProfile(home, game, prefs.PresetIndex);
            if (!profile.IsEnabled(prefs)) return;
            environment["LARP_MODS_DIR"] = profile.ValidateForLaunch(runtimeDirectory);
            environment.Remove("LARP_NO_MODS");
            environment["LARP_CACHE_DIR"] = Path.Combine(environment["LARP_CACHE_DIR"], "mods", profile.Key);
        }

        private static bool IsModFile(string path)
        {
            string extension = Path.GetExtension(path);
            return extension.Equals(".dll", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".asi", StringComparison.OrdinalIgnoreCase);
        }

        private static string Digest(byte[] value)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(value)).Replace("-", "").ToLowerInvariant();
        }

        private static void RequireRegularPath(string path)
        {
            for (var current = new DirectoryInfo(path); current != null; current = current.Parent)
            {
                FileAttributes attributes;
                try { attributes = File.GetAttributes(current.FullName); }
                catch (FileNotFoundException) { continue; }
                catch (DirectoryNotFoundException) { continue; }
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Use uma pasta ou arquivo local sem atalhos, junções ou links simbólicos.");
            }
        }

        private static void RequireX64Plugin(string path, string name)
        {
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                var stream = reader.BaseStream;
                if (stream.Length >= 64 && reader.ReadUInt16() == 0x5a4d)
                {
                    stream.Position = 0x3c;
                    int offset = reader.ReadInt32();
                    if (offset >= 64 && offset <= stream.Length - 26)
                    {
                        stream.Position = offset;
                        if (reader.ReadUInt32() == 0x4550 && reader.ReadUInt16() == 0x8664)
                        {
                            stream.Position = offset + 22;
                            if ((reader.ReadUInt16() & 0x2000) != 0 && reader.ReadUInt16() == 0x20b)
                                return;
                        }
                    }
                }
            }
            throw new InvalidDataException(name + " precisa ser um plugin DLL/ASI nativo de 64 bits.");
        }
    }

    internal sealed class ModsForm : Form
    {
        private readonly Installation installation;
        private readonly ModsProfile profile;
        private readonly string runtimeDirectory;
        private readonly RuntimeVariant variant;
        private readonly ListBox list;
        private readonly CheckBox enabled;
        private readonly Label status;

        internal ModsForm(Installation installation, string game, string runtimeDirectory, int preset, RuntimeVariant variant)
        {
            this.installation = installation;
            this.runtimeDirectory = runtimeDirectory;
            this.variant = variant;
            profile = new ModsProfile(Installation.Home, game, preset);
            Text = "Mods do perfil";
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Font;
            Font = new Font("Segoe UI", 10);
            ClientSize = new Size(625, 375);
            MinimumSize = new Size(545, 375);
            BackColor = LauncherStyle.Background;
            ForeColor = LauncherStyle.Text;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 6 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int row = 0; row < 6; row++)
                layout.RowStyles.Add(new RowStyle(row == 2 ? SizeType.Percent : SizeType.AutoSize, row == 2 ? 100 : 0));
            Controls.Add(layout);
            layout.Controls.Add(LauncherStyle.Label("Mods locais", LauncherStyle.Text, 18, true), 0, 0);
            var description = LauncherStyle.Label(
                "Arquivos .dll e .asi de 64 bits para uso offline. Mods executam código com as permissões do jogo. Ative apenas os que você confia.",
                LauncherStyle.Muted);
            description.AutoSize = true;
            description.Dock = DockStyle.Fill;
            description.MaximumSize = new Size(550, 0);
            layout.Controls.Add(description, 0, 1);
            list = new ListBox { Dock = DockStyle.Fill, BackColor = LauncherStyle.Input, ForeColor = LauncherStyle.Text,
                IntegralHeight = false, AccessibleName = "Mods importados" };
            layout.Controls.Add(list, 0, 2);

            var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            actions.Controls.Add(MakeButton("Importar", Import));
            actions.Controls.Add(MakeButton("Arquivar selecionado", Archive));
            actions.Controls.Add(MakeButton("Abrir arquivados", OpenArchived));
            layout.Controls.Add(actions, 0, 3);
            var settings = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            enabled = new CheckBox { AutoSize = true, Text = "Ativar no próximo início", Margin = new Padding(3, 8, 10, 3),
                Checked = profile.IsEnabled(installation.Preferences), Enabled = variant == RuntimeVariant.RadeonCity,
                ForeColor = LauncherStyle.Text };
            settings.Controls.Add(enabled);
            settings.Controls.Add(MakeButton("Salvar ativação", Save));
            settings.Controls.Add(MakeButton("Fechar", Close));
            layout.Controls.Add(settings, 0, 4);
            status = LauncherStyle.Label(variant == RuntimeVariant.RadeonCity ? "Os mods desta lista pertencem à pasta e ao perfil selecionados." :
                "A ativação está disponível no motor Radeon City 0.6.1.", LauncherStyle.Muted);
            status.Dock = DockStyle.Fill;
            status.AutoSize = true;
            status.MaximumSize = new Size(550, 0);
            layout.Controls.Add(status, 0, 5);
            RefreshList();
        }

        private Button MakeButton(string label, Action action)
        {
            var button = LauncherStyle.Button(label);
            button.Dock = DockStyle.None;
            button.AutoSize = true;
            button.MinimumSize = new Size(110, 33);
            button.Click += delegate { Run(action); };
            return button;
        }

        private void Run(Action action)
        {
            try { action(); }
            catch (IOException ex) { ShowStatus(ex.Message, true); }
            catch (UnauthorizedAccessException ex) { ShowStatus(ex.Message, true); }
            catch (ArgumentException ex) { ShowStatus(ex.Message, true); }
            catch (InvalidOperationException ex) { ShowStatus(ex.Message, true); }
            catch (System.ComponentModel.Win32Exception ex) { ShowStatus(ex.Message, true); }
        }

        private void ShowStatus(string message, bool error)
        {
            status.Text = message;
            status.ForeColor = error ? LauncherStyle.Caution : LauncherStyle.Good;
        }

        private void RefreshList()
        {
            list.Items.Clear();
            list.Items.AddRange(profile.Files().Select(Path.GetFileName).Cast<object>().ToArray());
        }

        private void Import()
        {
            using (var dialog = new OpenFileDialog { Filter = "Plugins locais (*.dll;*.asi)|*.dll;*.asi", CheckFileExists = true })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                TurnOffForChange();
                profile.Import(dialog.FileName);
            }
            RefreshList();
            ShowStatus("Mod importado. Salve a ativação para usá-lo.", false);
        }

        private void Archive()
        {
            string name = list.SelectedItem as string;
            if (name == null) { ShowStatus("Selecione um mod para arquivar.", true); return; }
            TurnOffForChange();
            profile.Archive(name);
            RefreshList();
            ShowStatus("Mod arquivado. Você pode importá-lo novamente pela pasta de arquivados.", false);
        }

        private void OpenArchived()
        {
            using (var process = Process.Start(new ProcessStartInfo { FileName = profile.ArchiveDirectory(), UseShellExecute = true })) { }
        }

        private void TurnOffForChange()
        {
            if (!profile.IsEnabled(installation.Preferences)) return;
            PersistEnabled(false);
            enabled.Checked = false;
        }

        private void PersistEnabled(bool value)
        {
            bool previous = profile.IsEnabled(installation.Preferences);
            profile.SetEnabled(installation.Preferences, value);
            try { installation.SavePreferences(); }
            catch
            {
                profile.SetEnabled(installation.Preferences, previous);
                throw;
            }
        }

        private void Save()
        {
            if (variant != RuntimeVariant.RadeonCity)
                return;
            if (enabled.Checked)
            {
                profile.ValidateForLaunch(runtimeDirectory);
                if (!profile.IsEnabled(installation.Preferences) &&
                    MessageBox.Show(this, "Confirma a ativação dos plugins locais deste perfil para uso offline?",
                        "Ativar mods", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;
            }
            PersistEnabled(enabled.Checked);
            ShowStatus(enabled.Checked ? "Mods ativos no próximo início deste perfil." : "Mods desligados neste perfil.", false);
        }
    }
}
