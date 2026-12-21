using System;
using System.Drawing;
using System.Windows.Forms;

namespace RadeonCity
{
    internal sealed class LauncherToolsPage : TabPage
    {
        private readonly Button saves;
        private readonly Button mods;
        private readonly Button runtime;

        internal LauncherToolsPage(Action openSaves, Action openMods, Action downloadRuntime)
        {
            Text = "Ferramentas";
            Name = "ToolsPage";
            AccessibleName = "Ferramentas";
            BackColor = LauncherStyle.Background;
            ForeColor = LauncherStyle.Text;
            AutoScroll = false;
            Padding = new Padding(5, 12, 5, 0);

            var grid = LauncherStyle.Column(150, 12, 150, 12, 150, 0);
            grid.MinimumSize = new Size(0, 474);
            LauncherStyle.PlaceScrollable(this, grid);

            saves = AddTool(grid, 0, "Saves", "Importar ou exportar seus arquivos de progresso.", "Gerenciar saves", openSaves);
            mods = AddTool(grid, 2, "Mods", "Escolher e organizar modificações para o jogo.", "Gerenciar mods", openMods);
            runtime = AddTool(grid, 4, "Runtime", "Instalar um pacote compatível com o link HTTPS e o SHA-256 da fonte.", "Baixar runtime", downloadRuntime);
        }

        private static Button AddTool(TableLayoutPanel parent, int row, string title, string description, string action, Action handler)
        {
            var card = LauncherStyle.Card(31, 30, 0);
            card.AccessibleName = title;
            parent.Controls.Add(card, 0, row);
            card.Controls.Add(LauncherStyle.Label(title, LauncherStyle.Text, 14, true), 0, 0);
            card.Controls.Add(LauncherStyle.Label(description, LauncherStyle.Muted, 10), 0, 1);

            var buttonRow = LauncherStyle.Split(210);
            card.Controls.Add(buttonRow, 0, 2);
            var button = LauncherStyle.Button(action);
            button.AccessibleName = action;
            button.Click += delegate { if (handler != null) handler(); };
            buttonRow.Controls.Add(button, 2, 0);
            return button;
        }

        internal void SetAvailable(bool idle)
        {
            saves.Enabled = idle;
            mods.Enabled = idle;
            runtime.Enabled = idle;
        }
    }
}
