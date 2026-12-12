using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

internal sealed class GroupedLibraryView : TreeView
{
    internal event Action<Entry> Pick;
    internal event Action ActivateSelection;
    internal bool HasSelectedGame => SelectedNode?.Tag is Entry;

    private const string Unclassified = "Sin categoría";
    private readonly Dictionary<string, TreeNode> groups = new Dictionary<string, TreeNode>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TreeNode> parents = new Dictionary<string, TreeNode>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> lastGame = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private TreeNode hover;
    private Font headingFont;
    private bool rebuilding;

    public GroupedLibraryView()
    {
        Dock = DockStyle.Fill;
        BorderStyle = BorderStyle.None;
        BackColor = Color.FromArgb(22, 21, 28);
        ForeColor = Color.FromArgb(248, 246, 251);
        HideSelection = false;
        FullRowSelect = true;
        ShowLines = false;
        HotTracking = false;
        ShowNodeToolTips = true;
        DrawMode = TreeViewDrawMode.OwnerDrawText;
        DoubleBuffered = true;
        AccessibleName = "Biblioteca agrupada";
        AccessibleDescription = "Usa las flechas para recorrer secciones y juegos. Entrar abre una sección o activa el juego.";
        UpdateRowStyle();
        BeforeExpand += (_, e) => LoadGames(e.Node);
        AfterExpand += (_, e) => { if (!rebuilding) expanded.Add(e.Node.Name); };
        AfterCollapse += (_, e) => { if (!rebuilding) expanded.Remove(e.Node.Name); };
        AfterSelect += (_, e) =>
        {
            if (e.Node.Tag is Entry game)
            {
                lastGame[e.Node.Parent.Name] = game.id;
                if (!rebuilding) Pick?.Invoke(game);
            }
            Invalidate();
        };
        NodeMouseDoubleClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && e.Node.Tag is Entry)
            {
                SelectedNode = e.Node;
                ActivateSelection?.Invoke();
            }
        };
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        UpdateRowStyle();
    }

    private void UpdateRowStyle()
    {
        headingFont?.Dispose();
        headingFont = new Font(Font, Font.Style | FontStyle.Bold);
        ItemHeight = Math.Max(16, Font.Height + Math.Max(4, Font.Height / 2));
        Indent = Math.Max(16, Font.Height + 4);
    }

    protected override void OnDrawNode(DrawTreeNodeEventArgs e)
    {
        if (SystemInformation.HighContrast || e.Bounds.IsEmpty)
        {
            e.DrawDefault = true;
            return;
        }

        bool heading = e.Node.Tag is Entry[];
        bool selected = e.Node == SelectedNode;
        bool highContrast = Program.ArcadeHighContrast;
        Color surface = highContrast ? BackColor :
            selected ? (Focused ? Color.FromArgb(66, 49, 91) : Color.FromArgb(48, 41, 63)) :
            e.Node == hover ? Color.FromArgb(35, 30, 45) : BackColor;
        Rectangle row = new Rectangle(e.Bounds.X, e.Bounds.Y, Math.Max(0, ClientSize.Width - e.Bounds.X), e.Bounds.Height);
        using (var fill = new SolidBrush(surface))
            e.Graphics.FillRectangle(fill, row);
        Color ink = heading && !highContrast ? Color.FromArgb(219, 194, 248) : ForeColor;
        TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping;
        if (RightToLeft == RightToLeft.Yes)
            flags |= TextFormatFlags.RightToLeft | TextFormatFlags.Right;
        int markerWidth = Math.Max(2, row.Height / 12);
        if (selected)
        {
            using var indicator = new SolidBrush(ink);
            int margin = Math.Min(markerWidth, row.Height / 4);
            int x = RightToLeft == RightToLeft.Yes ? row.Right - 2 * markerWidth : row.Left + markerWidth;
            e.Graphics.FillRectangle(indicator, x, row.Top + margin, markerWidth, row.Height - 2 * margin);
        }
        Rectangle text = Rectangle.Inflate(row, -3 * markerWidth, 0);
        if (text.Width > 0) TextRenderer.DrawText(e.Graphics, e.Node.Text, heading ? headingFont : Font, text, ink, flags);
        if (selected && Focused)
            Program.DrawArcadeFocus(e.Graphics, row, this);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        TreeNode next = GetNodeAt(e.Location);
        if (next != hover)
        {
            hover = next;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hover = null;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        if (SelectedNode == null && Nodes.Count > 0) SelectNode(Nodes[0]);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    private static void LoadGames(TreeNode node)
    {
        if (!(node.Tag is Entry[] games) || node.Nodes.Count != 1 || node.Nodes[0].Tag != null) return;
        node.Nodes.Clear();
        node.Nodes.AddRange(games.Select(game =>
        {
            string title = String.IsNullOrWhiteSpace(game.title) ? game.id : game.title;
            string detail = String.IsNullOrWhiteSpace(game.engine) ? game.system : game.engine;
            return new TreeNode(title)
            {
                Tag = game,
                Name = game.id,
                ToolTipText = String.IsNullOrWhiteSpace(detail) ? title : title + Environment.NewLine + detail
            };
        }).ToArray());
    }

    public void ShowGroups(IEnumerable<Entry> entries, Func<Entry, string> key, Entry selected)
    {
        TreeNode previous = SelectedNode;
        string previousGroup = previous?.Parent?.Name ?? previous?.Name;
        string wantedId = selected?.id ?? (previous?.Tag as Entry)?.id;
        hover = null;
        rebuilding = true;
        BeginUpdate();
        try
        {
            Nodes.Clear();
            groups.Clear();
            parents.Clear();
            foreach (var group in entries.GroupBy(game => Key(key(game)), StringComparer.OrdinalIgnoreCase)
                .OrderBy(item => item.Key == Unclassified).ThenBy(item => item.Key, StringComparer.CurrentCultureIgnoreCase))
            {
                Entry[] games = group.ToArray();
                var node = new TreeNode(group.Key + " (" + games.Length.ToString("N0", CultureInfo.CurrentCulture) + ")")
                {
                    Tag = games,
                    Name = group.Key,
                    ToolTipText = group.Key + " · " + games.Length.ToString("N0", CultureInfo.CurrentCulture) + " juegos"
                };
                node.Nodes.Add(new TreeNode("Cargar juegos"));
                Nodes.Add(node);
                groups.Add(group.Key, node);
                foreach (Entry game in games) parents[game.id] = node;
                if (expanded.Contains(group.Key)) ExpandGroup(node);
            }

            if (wantedId != null && parents.TryGetValue(wantedId, out TreeNode parent))
            {
                // A filter can rebuild entries. The saved ID remains stable across copies.
                if (parent.IsExpanded || (previous?.Tag is Entry && previousGroup != parent.Name))
                {
                    ExpandGroup(parent);
                    SelectNode(parent.Nodes[wantedId]);
                }
                else SelectNode(parent);
            }
            else if (previousGroup != null && groups.TryGetValue(previousGroup, out TreeNode group))
                SelectNode(group);

            if (Nodes.Count == 0)
                Nodes.Add(new TreeNode("No hay juegos con estos filtros.") { ToolTipText = "Cambia los filtros para ver juegos." });
        }
        finally
        {
            EndUpdate();
            rebuilding = false;
        }
    }

    private static string Key(string value) => String.IsNullOrWhiteSpace(value) ? Unclassified : value.Trim();

    public void FocusGame(Entry game)
    {
        if (game?.id == null || !parents.TryGetValue(game.id, out TreeNode parent)) return;
        ExpandGroup(parent);
        SelectNode(parent.Nodes[game.id]);
        Focus();
    }

    private void ExpandGroup(TreeNode group)
    {
        LoadGames(group);
        group.Expand();
    }

    private void SelectNode(TreeNode node)
    {
        if (node == null) return;
        SelectedNode = node;
        node.EnsureVisible();
    }

    internal void MoveSelection(int horizontal, int vertical)
    {
        if (groups.Count == 0) return;
        TreeNode node = SelectedNode;
        if (node == null)
        {
            SelectNode(Nodes[0]);
            return;
        }

        if (horizontal > 0 && node.Tag is Entry[]) OpenGroup(node);
        else if (horizontal < 0 && node.Parent != null) SelectNode(node.Parent);
        else if (horizontal < 0 && node.Tag is Entry[]) node.Collapse();
        else if (vertical > 0) SelectNode(node.NextVisibleNode);
        else if (vertical < 0) SelectNode(node.PrevVisibleNode);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Enter:
                ActivateGamepadSelection();
                return true;
            case Keys.Left: MoveSelection(RightToLeft == RightToLeft.Yes ? 1 : -1, 0); return true;
            case Keys.Right: MoveSelection(RightToLeft == RightToLeft.Yes ? -1 : 1, 0); return true;
            case Keys.Up: MoveSelection(0, -1); return true;
            case Keys.Down: MoveSelection(0, 1); return true;
            case Keys.Home:
                if (groups.Count != 0) SelectNode(Nodes[0]);
                return true;
            case Keys.End:
                if (groups.Count != 0)
                {
                    TreeNode node = Nodes[Nodes.Count - 1];
                    SelectNode(node.IsExpanded && node.Nodes.Count > 0 ? node.LastNode : node);
                }
                return true;
            case Keys.PageUp: MovePage(-1); return true;
            case Keys.PageDown: MovePage(1); return true;
            case Keys.Escape:
                if (SelectedNode?.Parent != null) { SelectNode(SelectedNode.Parent); return true; }
                break;
            case Keys.Add:
                if (SelectedNode?.Tag is Entry[]) ExpandGroup(SelectedNode);
                return true;
            case Keys.Subtract:
                if (SelectedNode?.Tag is Entry[]) SelectedNode.Collapse();
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void MovePage(int direction)
    {
        if (groups.Count == 0) return;
        TreeNode node = SelectedNode ?? Nodes[0];
        int distance = Math.Max(1, ClientSize.Height / Math.Max(1, ItemHeight) - 1);
        for (int step = 0; step < distance; step++)
        {
            TreeNode next = direction > 0 ? node.NextVisibleNode : node.PrevVisibleNode;
            if (next == null) break;
            node = next;
        }
        SelectNode(node);
    }

    internal void ActivateGamepadSelection()
    {
        if (HasSelectedGame)
            ActivateSelection?.Invoke();
        else if (SelectedNode?.Tag is Entry[])
            OpenGroup(SelectedNode);
    }

    private void OpenGroup(TreeNode group)
    {
        ExpandGroup(group);
        TreeNode target = lastGame.TryGetValue(group.Name, out string id) ? group.Nodes[id] : null;
        SelectNode(target ?? group.FirstNode);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) headingFont?.Dispose();
        base.Dispose(disposing);
    }
}
