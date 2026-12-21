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
        private readonly RuntimeVariant variant;
        private readonly TextBox url;
        private readonly TextBox hash;
        private readonly Label status;
        private readonly Button download;
        private readonly Button cancel;
        private CancellationTokenSource active;

        internal string RuntimeDirectory { get; private set; }

        internal RuntimeDownloadForm(RuntimeVariant variant)
        {
            this.variant = variant;
            Text = "Baixar runtime";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(600, 300);
            MinimumSize = new Size(450, 290);
            AutoScaleMode = AutoScaleMode.Font;
            MinimizeBox = false;
            BackColor = LauncherStyle.Background;
            ForeColor = LauncherStyle.Text;
            Font = new Font("Segoe UI", 10F);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Padding = new Padding(16) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < layout.RowCount; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);
            string target = variant == RuntimeVariant.RadeonCity
                ? "Sherex AMD " + Installation.Sherex2428Version + " para Radeon City"
                : "Sherex AMD " + Installation.SherexVersion + " ou " + Installation.Sherex2428Version;
            layout.Controls.Add(new Label {
                Text = target + ". Use o link direto do ZIP e o SHA-256 publicados pela fonte do runtime.",
                Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 0, 0, 12)
            });
            layout.Controls.Add(BuildLabel("&URL HTTPS do ZIP"));
            url = new TextBox { Dock = DockStyle.Top, AccessibleName = "URL HTTPS do ZIP", MaxLength = 4096,
                BackColor = LauncherStyle.Input, ForeColor = LauncherStyle.Text };
            layout.Controls.Add(url);
            layout.Controls.Add(BuildLabel("&SHA-256 esperado"));
            hash = new TextBox { Dock = DockStyle.Top, AccessibleName = "SHA-256 esperado", MaxLength = 100,
                BackColor = LauncherStyle.Input, ForeColor = LauncherStyle.Text };
            layout.Controls.Add(hash);
            status = new Label {
                Text = "A instalação fica em uma pasta nova. O launcher só muda o caminho se você escolher usar o runtime.",
                Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 12, 0, 8),
                AccessibleName = "Status do download"
            };
            layout.Controls.Add(status);
            var actions = new FlowLayoutPanel {
                AutoSize = true, Dock = DockStyle.Top, FlowDirection = FlowDirection.RightToLeft
            };
            cancel = LauncherStyle.Button("Fechar");
            download = LauncherStyle.Button("&Baixar e verificar", true);
            cancel.Dock = download.Dock = DockStyle.None;
            cancel.AutoSize = download.AutoSize = true;
            cancel.MinimumSize = new Size(96, 34);
            download.MinimumSize = new Size(175, 34);
            download.Margin = new Padding(0, 1, 10, 5);
            actions.Controls.Add(cancel);
            actions.Controls.Add(download);
            layout.Controls.Add(actions);
            AcceptButton = download;
            CancelButton = cancel;
            cancel.Click += delegate { if (active == null) Close(); else CancelDownload(); };
            download.Click += BeginDownload;
            Resize += delegate
            {
                foreach (Control control in layout.Controls)
                    if (control is Label) control.MaximumSize = new Size(Math.Max(1, layout.ClientSize.Width - layout.Padding.Horizontal), 0);
            };
        }

        private static Label BuildLabel(string text)
        {
            return new Label { Text = text, AutoSize = true, Margin = new Padding(0, 7, 0, 2) };
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (active != null)
            {
                e.Cancel = true;
                CancelDownload();
            }
            base.OnFormClosing(e);
        }

        private void CancelDownload()
        {
            cancel.Enabled = false;
            status.Text = "Cancelando…";
            active.Cancel();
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
            string expected;
            try
            {
                source = RuntimeDownload.ParseUrl(url.Text);
                expected = RuntimeDownload.ParseHash(hash.Text);
            }
            catch (InvalidDataException ex)
            {
                status.Text = ex.Message;
                return;
            }
            var progress = new Progress<string>(message => { if (active != null && !active.IsCancellationRequested) status.Text = message; });
            active = new CancellationTokenSource();
            url.Enabled = hash.Enabled = download.Enabled = false;
            cancel.Text = "Cancelar";
            try
            {
                CancellationToken token = active.Token;
                RuntimeDirectory = await Task.Run(() => RuntimeDownload.Install(source, expected,
                    Path.Combine(Installation.Home, "RuntimePackages"), variant, token, m => ((IProgress<string>)progress).Report(m)));
                status.Text = "Instalação concluída. Confirme para selecionar esta pasta no launcher.";
                download.Text = "&Usar esta instalação";
            }
            catch (OperationCanceledException) { status.Text = "Download cancelado."; }
            catch (WebException ex)
            {
                status.Text = active.IsCancellationRequested ? "Download cancelado." : "Falha no download. " + ex.Message;
            }
            catch (InvalidDataException ex) { status.Text = ex.Message; }
            catch (IOException ex) { status.Text = ex.Message; }
            catch (UnauthorizedAccessException ex) { status.Text = ex.Message; }
            finally
            {
                active.Dispose();
                active = null;
                url.Enabled = hash.Enabled = RuntimeDirectory == null;
                download.Enabled = cancel.Enabled = true;
                cancel.Text = "Fechar";
            }
        }
    }
}
