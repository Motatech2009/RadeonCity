using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RadeonCity
{
    internal sealed class RuntimeDownloadForm : Form
    {
        private readonly ComboBox target;
        private readonly TextBox url;
        private readonly TextBox hash;
        private readonly Label status;
        private readonly Button lookup;
        private readonly Button download;
        private readonly Button import;
        private readonly Button cancel;
        private CancellationTokenSource active;

        internal string RuntimeDirectory { get; private set; }
        internal RuntimeVariant InstalledVariant { get; private set; }

        internal RuntimeDownloadForm(RuntimeVariant current)
        {
            Text = "Baixar runtime";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(660, 370);
            MinimumSize = new Size(510, 360);
            AutoScaleMode = AutoScaleMode.Font;
            MinimizeBox = false;
            BackColor = LauncherStyle.Background;
            ForeColor = LauncherStyle.Text;
            Font = new Font("Segoe UI", 10F);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 9,
                AutoScroll = true, Padding = new Padding(16) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < layout.RowCount; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);
            layout.Controls.Add(new Label {
                Text = "Escolha o motor. O launcher busca o link e o SHA-256 do ZIP oficial no GitHub.",
                Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 0, 0, 8)
            });
            layout.Controls.Add(BuildLabel("&Motor para instalar"));
            target = LauncherStyle.Select("Motor para instalar");
            target.Dock = DockStyle.Top;
            target.Items.Add("Sherex oficial · " + RuntimeCatalog.VersionFor(RuntimeVariant.Official));
            target.Items.Add("Radeon City · base " + RuntimeCatalog.VersionFor(RuntimeVariant.RadeonCity));
            target.SelectedIndex = (int)current;
            layout.Controls.Add(target);
            layout.Controls.Add(BuildLabel("&URL HTTPS do ZIP"));
            url = new TextBox { Dock = DockStyle.Top, AccessibleName = "URL HTTPS do ZIP", MaxLength = 4096,
                BackColor = LauncherStyle.Input, ForeColor = LauncherStyle.Text };
            layout.Controls.Add(url);
            layout.Controls.Add(BuildLabel("&SHA-256 esperado"));
            hash = new TextBox { Dock = DockStyle.Top, AccessibleName = "SHA-256 esperado", MaxLength = 100,
                BackColor = LauncherStyle.Input, ForeColor = LauncherStyle.Text };
            layout.Controls.Add(hash);
            status = new Label {
                Text = "O pacote será instalado em uma pasta nova.",
                Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 12, 0, 8),
                AccessibleName = "Status do download"
            };
            layout.Controls.Add(status);
            var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, FlowDirection = FlowDirection.RightToLeft };
            cancel = AddButton(actions, "Fechar", 86);
            download = AddButton(actions, "&Baixar e verificar", 160, true);
            import = AddButton(actions, "&Importar ZIP", 112);
            lookup = AddButton(actions, "Buscar &link oficial", 145);
            layout.Controls.Add(actions);
            AcceptButton = download;
            CancelButton = cancel;
            cancel.Click += delegate { if (active == null) Close(); else CancelOperation(); };
            download.Click += BeginDownload;
            import.Click += BeginImport;
            lookup.Click += LoadOfficialLink;
            Shown += LoadOfficialLink;
            target.SelectedIndexChanged += delegate
            {
                url.Clear();
                hash.Clear();
                LoadOfficialLink(target, EventArgs.Empty);
            };
            layout.SizeChanged += delegate
            {
                foreach (Control control in layout.Controls)
                    if (control is Label) control.MaximumSize = new Size(Math.Max(1, layout.ClientSize.Width - layout.Padding.Horizontal - 18), 0);
            };
        }

        private static Label BuildLabel(string text)
        {
            return new Label { Text = text, AutoSize = true, Margin = new Padding(0, 7, 0, 2) };
        }

        private static Button AddButton(FlowLayoutPanel row, string text, int width, bool main = false)
        {
            var button = LauncherStyle.Button(text, main);
            button.Dock = DockStyle.None;
            button.AutoSize = true;
            button.MinimumSize = new Size(width, 36);
            button.Margin = new Padding(4, 1, 4, 5);
            row.Controls.Add(button);
            return button;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (active != null)
            {
                e.Cancel = true;
                CancelOperation();
            }
            base.OnFormClosing(e);
        }

        private CancellationToken BeginOperation(string message)
        {
            active = new CancellationTokenSource();
            target.Enabled = url.Enabled = hash.Enabled = download.Enabled = import.Enabled = lookup.Enabled = false;
            status.Text = message;
            cancel.Text = "Cancelar";
            return active.Token;
        }

        private void EndOperation()
        {
            active.Dispose();
            active = null;
            target.Enabled = url.Enabled = hash.Enabled = lookup.Enabled = import.Enabled = RuntimeDirectory == null;
            download.Enabled = cancel.Enabled = true;
            cancel.Text = "Fechar";
        }

        private void CancelOperation()
        {
            cancel.Enabled = false;
            status.Text = "Cancelando…";
            active.Cancel();
        }

        private async void LoadOfficialLink(object sender, EventArgs e)
        {
            if (active != null || RuntimeDirectory != null) return;
            var variant = (RuntimeVariant)target.SelectedIndex;
            var token = BeginOperation("Consultando a versão compatível no GitHub…");
            try
            {
                RuntimeRelease release = await Task.Run(() => RuntimeCatalog.Resolve(variant, token));
                token.ThrowIfCancellationRequested();
                url.Text = release.Url.AbsoluteUri;
                hash.Text = release.Sha256;
                string source = release.Embedded ? "Link oficial pré-carregado" : "Catálogo atualizado pelo GitHub";
                status.Text = String.Format("{0} · Sherex AMD {1} · {2:0} MiB. Você também pode importar o ZIP já baixado.", source,
                    release.Version, release.Size / (1024.0 * 1024));
            }
            catch (OperationCanceledException) { status.Text = "Consulta cancelada."; }
            catch (WebException) { status.Text = "Catálogo indisponível. Tente consultar de novo ou use um link e SHA-256 publicados."; }
            catch (InvalidDataException ex) { status.Text = ex.Message; }
            catch (IOException) { status.Text = "A resposta do catálogo foi interrompida. Tente de novo."; }
            finally { EndOperation(); }
        }

        private async void BeginDownload(object sender, EventArgs e)
        {
            if (active != null) return;
            if (RuntimeDirectory != null)
            {
                DialogResult = DialogResult.OK;
                return;
            }

            Uri source;
            try
            {
                source = RuntimeDownload.ParseUrl(url.Text);
            }
            catch (InvalidDataException ex)
            {
                status.Text = ex.Message;
                return;
            }
            await InstallPackage(source, null);
        }

        private async void BeginImport(object sender, EventArgs e)
        {
            if (active != null || RuntimeDirectory != null) return;
            using (var chooser = new OpenFileDialog {
                Title = "Selecione o ZIP completo do Sherex AMD", Filter = "Pacote ZIP (*.zip)|*.zip",
                CheckFileExists = true, RestoreDirectory = true
            })
            {
                if (chooser.ShowDialog(this) == DialogResult.OK)
                    await InstallPackage(null, chooser.FileName);
            }
        }

        private async Task InstallPackage(Uri source, string archive)
        {
            string expected;
            try { expected = RuntimeDownload.ParseHash(hash.Text); }
            catch (InvalidDataException ex) { status.Text = ex.Message; return; }
            var variant = (RuntimeVariant)target.SelectedIndex;
            var token = BeginOperation(archive == null ? "Baixando pacote…" : "Importando pacote…");
            var progress = new Progress<string>(message => { if (active != null && !token.IsCancellationRequested) status.Text = message; });
            try
            {
                string storage = Path.Combine(Installation.Home, "RuntimePackages");
                Action<string> report = ((IProgress<string>)progress).Report;
                RuntimeDirectory = await Task.Run(() => archive == null
                    ? RuntimeDownload.Install(source, expected, storage, variant, token, report)
                    : RuntimeDownload.Import(archive, expected, storage, variant, token, report));
                InstalledVariant = variant;
                status.Text = "Instalação concluída. Confirme para usar esta pasta e o motor selecionado.";
                download.Text = "&Usar esta instalação";
            }
            catch (OperationCanceledException) { status.Text = "Download cancelado."; }
            catch (WebException ex)
            {
                status.Text = token.IsCancellationRequested ? "Download cancelado." : "Falha no download. " + ex.Message;
            }
            catch (InvalidDataException ex) { status.Text = ex.Message; }
            catch (IOException ex) { status.Text = ex.Message; }
            catch (UnauthorizedAccessException ex) { status.Text = ex.Message; }
            finally { EndOperation(); }
        }
    }
}
