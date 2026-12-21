using System;
using System.IO;
using System.Windows.Forms;

namespace RadeonCity
{
    internal sealed partial class LauncherForm
    {
        private bool CanManageGameFiles()
        {
            if (session == null && !RuntimeActive()) return true;
            SetStatus("Encerre a sessão do jogo para gerenciar saves ou mods.", true);
            return false;
        }

        private void OpenSaveTools()
        {
            if (!CanManageGameFiles()) return;
            using (var dialog = new SaveTransferForm(installation.DataDirectory, gamePath.Text.Trim(), RuntimeActive))
                dialog.ShowDialog(this);
        }

        private void OpenModTools()
        {
            if (!CanManageGameFiles()) return;
            try
            {
                using (var dialog = new ModsForm(installation, gamePath.Text.Trim(), runtimePath.Text.Trim(),
                    presets.SelectedIndex, SelectedRuntime))
                    dialog.ShowDialog(this);
            }
            catch (ArgumentException ex) { SetStatus(ex.Message, true); }
            catch (IOException ex) { SetStatus(ex.Message, true); }
            catch (UnauthorizedAccessException ex) { SetStatus(ex.Message, true); }
        }

        private void OpenRuntimeDownload()
        {
            if (session != null) return;
            using (var dialog = new RuntimeDownloadForm(SelectedRuntime))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                runtimePath.Text = dialog.RuntimeDirectory;
                runtime.SelectedIndex = (int)dialog.InstalledVariant;
                RefreshControls();
            }
        }
    }
}
