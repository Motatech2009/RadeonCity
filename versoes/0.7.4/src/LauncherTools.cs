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

        private void OpenRuntimeDownload(bool firstRun)
        {
            if (session != null || launching) return;
            if (installation.IsPortable)
            {
                SetStatus("O motor já acompanha esta edição portátil.", false);
                return;
            }
            using (var dialog = new RuntimeDownloadForm(SelectedRuntime, firstRun))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                runtimeDirectories[(int)dialog.InstalledVariant] = dialog.RuntimeDirectory;
                runtime.SelectedIndex = (int)dialog.InstalledVariant;
                runtimePath.Text = dialog.RuntimeDirectory;
                RefreshControls();
                try { SavePreferences(); }
                catch (IOException ex) { SetStatus("Runtime pronto. Falha ao salvar a seleção: " + ex.Message, true); }
                catch (UnauthorizedAccessException ex) { SetStatus("Runtime pronto. Falha ao salvar a seleção: " + ex.Message, true); }
            }
        }
    }
}
