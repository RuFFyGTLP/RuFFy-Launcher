using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal partial class Program
{
    private const int RailWidth = 246;

    private sealed class GalaxyLayoutHost
    {
        public Form Form { get; set; }
        public LibraryShelf Shelf { get; set; }
        public TableLayoutPanel RootPanel { get; set; }
        public TableLayoutPanel LibraryWorkspace { get; set; }
        public TableLayoutPanel MainPanel { get; set; }
        public TableLayoutPanel SearchBarPanel { get; set; }
        public TableLayoutPanel DetailsPanel { get; set; }
        public Label VersionBadge { get; set; }
        public FlowLayoutPanel AppToolbar { get; set; }
        public InterfaceButton[] AppActions { get; set; }
        public Label Title { get; set; }
        public Font NormalTitleFont { get; set; }
        public Font NarrowTitleFont { get; set; }
        public Control[] WideRailControls { get; set; }
        public InterfaceButton NavigationShortcut { get; set; }
        public InterfaceButton NarrowSofaExit { get; set; }
        public ComboBox Filter { get; set; }
        public ComboBox Order { get; set; }
        public ComboBox LaunchChoice { get; set; }
        public Control SearchBox { get; set; }
        public InterfaceButton DensityButton { get; set; }
        public Label CountLabel { get; set; }
        public InterfaceButton ScanInstalledButton { get; set; }
        public InterfaceButton GroupingShortcut { get; set; }
        public InterfaceButton ActionsShortcut { get; set; }
        public InterfaceButton StarButton { get; set; }
        public InterfaceButton DiagnosisButton { get; set; }
        public Func<bool> GetSofaMode { get; set; }
        public Func<bool> GetCompactHome { get; set; }
        public Func<bool> GetCompactByWindow { get; set; }
        public Action<bool> SetCompactByWindow { get; set; }
        public Action<bool> SetNarrowLayout { get; set; }
        public Action Render { get; set; }
    }

    private static void ApplyGalaxyWindowLayout(GalaxyLayoutHost host)
    {
        Form f = host.Form;
        int dpi = Dpi(f);
        host.Shelf.SetLayoutDpi(dpi);
        Func<int, int> px = units => Px(units, dpi);
        bool narrow = f.ClientSize.Width < px(760);
        bool compactByWindow = f.ClientSize.Height < px(395);
        host.SetCompactByWindow(compactByWindow);
        bool sofaMode = host.GetSofaMode();

        host.RootPanel.SuspendLayout();
        host.SearchBarPanel.SuspendLayout();
        try
        {
            host.SetNarrowLayout(narrow);
            host.LibraryWorkspace.ColumnStyles[0].Width = px(narrow ? 47 : RailWidth);
            host.VersionBadge.Width = px(narrow ? 60 : 81);
            host.AppToolbar.Padding = new Padding(px(narrow ? 4 : 8), px(6), px(narrow ? 2 : 8), 0);
            foreach (InterfaceButton action in host.AppActions)
            {
                int labelWidth = TextRenderer.MeasureText(action.Text, action.Font, Size.Empty,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
                int width = Math.Max(px(52), labelWidth + px((String.IsNullOrEmpty(action.IconKey) ? 27 : 52) - (narrow ? 4 : 0)));
                action.Size = new Size(width, px(34));
                action.Margin = new Padding(0, 0, px(narrow ? 2 : 4), 0);
            }
            int barNeed = host.VersionBadge.Width + host.AppToolbar.Padding.Horizontal +
                host.AppActions.Sum(action => action.Width + action.Margin.Horizontal);
            host.RootPanel.RowStyles[0].Height = px(46) +
                (f.ClientSize.Width < barNeed ? SystemInformation.HorizontalScrollBarHeight : 0);
            host.MainPanel.Padding = narrow ? new Padding(px(7), px(6), px(7), px(5))
                : new Padding(px(24), px(16), px(24), px(12));
            host.MainPanel.RowStyles[0].Height = px(narrow ? 33 : 66);
            host.MainPanel.RowStyles[1].Height = px(narrow ? 53 : 48);
            host.MainPanel.RowStyles[3].Height = px(narrow ? 87 : sofaMode ? 150 : 120);
            host.Title.Font = narrow ? host.NarrowTitleFont : host.NormalTitleFont;
            foreach (Control control in host.WideRailControls)
                control.Visible = !narrow;
            host.NavigationShortcut.Visible = narrow;
            host.NavigationShortcut.SetBounds(px(3), px(5), px(41), px(34));
            ConfigureNarrowSofaExit(host.NarrowSofaExit, narrow, sofaMode, dpi);
            int toolbarHeight = px(narrow ? 27 : 36);
            if (!SystemInformation.HighContrast)
            {
                host.Filter.ItemHeight = host.Order.ItemHeight = px(narrow ? 19 : 29);
                host.LaunchChoice.ItemHeight = px(narrow ? 16 : 20);
            }
            host.SearchBox.Height = toolbarHeight;
            host.DensityButton.Height = toolbarHeight;
            host.CountLabel.Height = px(narrow ? 23 : 36);
            int scanWidth = TextRenderer.MeasureText(host.ScanInstalledButton.Text, host.ScanInstalledButton.Font, Size.Empty,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + px(56);
            host.ScanInstalledButton.Size = new Size(narrow ? px(32) : Math.Max(px(172), scanWidth), px(narrow ? 27 : 36));
            host.GroupingShortcut.Size = new Size(px(narrow ? 32 : 119), px(narrow ? 27 : 36));
            host.ActionsShortcut.Size = new Size(px(narrow ? 32 : 119), px(narrow ? 27 : 36));
            host.StarButton.IconOnly = narrow;
            host.DiagnosisButton.IconOnly = narrow;
            host.ScanInstalledButton.IconOnly = narrow;
            host.GroupingShortcut.IconOnly = narrow;
            host.ActionsShortcut.IconOnly = narrow;
            host.ScanInstalledButton.Margin = new Padding(0, px(2), 0, 0);
            host.GroupingShortcut.Margin = host.ActionsShortcut.Margin = new Padding(px(4), px(2), 0, 0);
            host.DetailsPanel.ColumnStyles[1].Width = px(narrow ? 74 : 123);
            host.DetailsPanel.ColumnStyles[2].Width = px(narrow ? 130 : 170);
            host.DetailsPanel.RowStyles[0].Height = px(narrow ? 23 : sofaMode ? 36 : 28);
            host.DetailsPanel.RowStyles[1].Height = px(narrow ? 20 : sofaMode ? 36 : 27);
            host.SearchBarPanel.RowCount = narrow ? 2 : 1;
            if (host.SearchBarPanel.RowStyles.Count == 1)
                host.SearchBarPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            host.SearchBarPanel.RowStyles[0].Height = narrow ? 50 : 100;
            host.SearchBarPanel.RowStyles[1].Height = narrow ? 50 : 0;
            for (int col = 0; col < 5; col++)
            {
                ColumnStyle style = host.SearchBarPanel.ColumnStyles[col];
                style.SizeType = narrow && col < 4 || col == 0 ? SizeType.Percent : SizeType.Absolute;
                style.Width = col == 0 ? (narrow ? 25 : 100) : narrow && col < 4 ? 25
                    : px(narrow ? 84 : new[] { 0, 193, 168, 98, 114 }[col]);
            }
            host.SearchBarPanel.SetColumnSpan(host.SearchBox, narrow ? 4 : 1);
            host.SearchBarPanel.SetCellPosition(host.Filter, new TableLayoutPanelCellPosition(narrow ? 0 : 1, narrow ? 1 : 0));
            host.SearchBarPanel.SetColumnSpan(host.Filter, narrow ? 2 : 1);
            host.SearchBarPanel.SetCellPosition(host.Order, new TableLayoutPanelCellPosition(2, narrow ? 1 : 0));
            host.SearchBarPanel.SetColumnSpan(host.Order, narrow ? 2 : 1);
            host.SearchBarPanel.SetCellPosition(host.CountLabel, new TableLayoutPanelCellPosition(narrow ? 4 : 3, narrow ? 1 : 0));
            host.Filter.Margin = narrow ? new Padding(0, 0, px(3), 0) : new Padding(px(10), 0, 0, 0);
            host.DensityButton.Margin = narrow ? Padding.Empty : new Padding(px(3), 0, 0, 0);
            host.DensityButton.Enabled = !compactByWindow;
        }
        finally
        {
            host.SearchBarPanel.ResumeLayout();
            host.RootPanel.ResumeLayout();
        }
        bool compact = host.GetCompactHome() || compactByWindow;
        if (host.Shelf.Compact != compact)
        {
            host.Shelf.Compact = compact;
            host.DensityButton.Text = compact ? "Portadas" : "Lista";
            host.DensityButton.IconKey = compact ? "grid" : "list";
            host.Render();
        }
    }
}
