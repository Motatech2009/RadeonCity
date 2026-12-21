using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RadeonCity
{
    internal sealed class SaveTransferForm : Form
    {
        private readonly string titleDirectory;
        private readonly Func<bool> isGameRunning;
        private readonly Button export;
        private readonly Button import;
        private readonly Button close;
        private readonly Label status;
        private bool busy;

        internal SaveTransferForm(string dataDirectory, string gameDirectory, Func<bool> isGameRunning)
        {
            Text = "Portar saves · Radeon City";
            ClientSize = new Size(650, 315);
            MinimumSize = new Size(600, 330);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = LauncherStyle.Background;
            ForeColor = LauncherStyle.Text;
            Font = new Font("Segoe UI", 10f);
            this.isGameRunning = isGameRunning;
            titleDirectory = SaveTransfer.FindTitleDirectory(dataDirectory, gameDirectory);

            var root = LauncherStyle.Column(45, 62, 50, 54, 0);
            root.Padding = new Padding(18, 12, 18, 12);
            Controls.Add(root);
            root.Controls.Add(LauncherStyle.Label("Portar saves", LauncherStyle.Text, 19, true), 0, 0);
            root.Controls.Add(LauncherStyle.Label(
                "Feche o jogo antes de copiar. Use saves de uma instalação compatível com este jogo e runtime. A ferramenta copia a pasta inteira.",
                LauncherStyle.Muted), 0, 1);
            var path = new TextBox {
                AccessibleName = "Pasta de saves detectada", ReadOnly = true, TabStop = true,
                Dock = DockStyle.Fill, BackColor = LauncherStyle.Input, ForeColor = LauncherStyle.Text,
                Text = titleDirectory != null ? Path.Combine(titleDirectory, "saves") :
                    "Selecione as pastas manualmente."
            };
            root.Controls.Add(path, 0, 2);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false };
            export = ActionButton("Exportar cópia", true);
            import = ActionButton("Importar cópia", false);
            close = ActionButton("Fechar", false);
            close.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(export);
            buttons.Controls.Add(import);
            buttons.Controls.Add(close);
            root.Controls.Add(buttons, 0, 3);
            status = LauncherStyle.Label("A prévia mostra o destino, o tamanho e o estado da importação.", LauncherStyle.Muted);
            root.Controls.Add(status, 0, 4);
            CancelButton = close;
            export.Click += async delegate { await RunTransfer(false); };
            import.Click += async delegate { await RunTransfer(true); };
            FormClosing += (_, e) => { if (busy) e.Cancel = true; };
        }

        private static Button ActionButton(string text, bool primary)
        {
            var button = LauncherStyle.Button(text, primary);
            button.Dock = DockStyle.None;
            button.Size = new Size(158, 40);
            button.Margin = new Padding(0, 0, 10, 0);
            return button;
        }

        private string SelectFolder(string description, string initialPath, bool create)
        {
            using (var chooser = new FolderBrowserDialog { Description = description, ShowNewFolderButton = create })
            {
                if (Directory.Exists(initialPath)) chooser.SelectedPath = initialPath;
                return chooser.ShowDialog(this) == DialogResult.OK ? chooser.SelectedPath : null;
            }
        }

        private async Task RunTransfer(bool importing)
        {
            string defaultSource = titleDirectory == null ? null : Path.Combine(titleDirectory, "saves");
            string source = SelectFolder(importing ? "Selecione a pasta da cópia exportada ou a pasta saves de origem." :
                "Selecione a pasta saves que deseja exportar.", importing ? null : defaultSource, false);
            if (source == null) return;
            string parent = SelectFolder(importing ? "Selecione a pasta do título no destino. A pasta saves será criada dentro dela." :
                "Selecione a pasta onde deseja guardar a cópia.", importing ? titleDirectory : null, true);
            if (parent == null) return;

            SetBusy(true);
            try
            {
                status.Text = "Verificando os arquivos da origem...";
                var plan = await Task.Run(() => SaveTransfer.Prepare(source, parent, importing));
                string fmt = String.Format("{0:N0} arquivos · {1:N2} MiB", plan.FileCount, plan.Bytes / 1048576.0);
                string result = importing && plan.Conflict
                    ? "Já existe uma pasta saves no destino. A cópia ficará em outra pasta como backup e o jogo não a carregará automaticamente."
                    : importing
                        ? "A pasta saves ficará no destino escolhido. O jogo só carrega essa pasta se ela corresponder ao título da instalação."
                        : "Uma cópia separada será criada no destino escolhido.";
                string preview = fmt + "\n\nOrigem\n" + plan.Source + "\n\nDestino\n" + plan.Destination + "\n\n" + result;
                if (MessageBox.Show(this, preview, importing ? "Revisar importação de saves" : "Revisar exportação de saves",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) != DialogResult.OK)
                {
                    status.Text = "Cópia cancelada.";
                    return;
                }

                EnsureGameClosed();
                status.Text = "Copiando os arquivos...";
                await Task.Run(() => SaveTransfer.Copy(plan));
                status.Text = plan.Conflict ? "Cópia guardada como backup. Saves ativos preservados." : "Cópia concluída.";
                if (plan.Conflict)
                {
                    string message = "O jogo ainda usa os saves anteriores. Quer ativar a cópia importada? " +
                        "Os saves anteriores serão guardados numa pasta de backup ao lado. Feche o jogo e confirme " +
                        "que a cópia é compatível.\n\n" + plan.Destination;
                    if (MessageBox.Show(this, message, "Ativar esta cópia", MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                    {
                        try
                        {
                            EnsureGameClosed();
                            string backup = await Task.Run(() => SaveTransfer.Activate(plan));
                            status.Text = "Cópia ativada. A pasta anterior foi preservada.";
                            MessageBox.Show(this, status.Text + "\n\n" + backup, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                        catch (Exception error)
                        {
                            if (!(error is IOException) && !(error is UnauthorizedAccessException)) throw;
                            status.Text = "Cópia criada. A ativação precisa de revisão.";
                            MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }
                }
                else
                {
                    MessageBox.Show(this, status.Text + "\n\n" + plan.Destination, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

            }
            catch (Exception error)
            {
                if (!(error is IOException) && !(error is UnauthorizedAccessException) &&
                    !(error is ArgumentException) && !(error is NotSupportedException) && !(error is System.Security.SecurityException)) throw;
                status.Text = "A cópia não foi concluída.";
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void EnsureGameClosed()
        {
            if (isGameRunning()) throw new IOException("Feche a sessão do jogo e tente novamente.");
        }

        private void SetBusy(bool value)
        {
            busy = value;
            export.Enabled = import.Enabled = close.Enabled = !value;
            UseWaitCursor = value;
        }
    }
}

