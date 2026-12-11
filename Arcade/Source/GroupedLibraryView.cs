using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class GroupedLibraryView : TreeView
{
    internal event Action<Entry> Pick;
    internal event Action ActivateSelection;

    public GroupedLibraryView()
    {
        Dock = DockStyle.Fill;
        BorderStyle = BorderStyle.None;
        BackColor = Color.FromArgb(22, 21, 28);
        ForeColor = Color.FromArgb(248, 246, 251);
        HideSelection = false;
        AccessibleName = "Biblioteca agrupada";
        BeforeExpand += (_, e) => LoadGames(e.Node);
        AfterSelect += (_, e) =>
        {
            if (e.Node.Tag is Entry game) Pick?.Invoke(game);
        };
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && SelectedNode?.Tag is Entry)
            {
                ActivateSelection?.Invoke();
                e.SuppressKeyPress = true;
            }
        };
    }

    private static void LoadGames(TreeNode node)
    {
        if (!(node.Tag is Entry[] games) || (node.Nodes.Count != 1 || node.Nodes[0].Tag != null)) return;
        node.Nodes.Clear();
        foreach (Entry game in games)
            node.Nodes.Add(new TreeNode(game.title) { Tag = game, Name = game.id });
    }

    public void ShowGroups(IEnumerable<Entry> entries, Func<Entry, string> key, Entry selected)
    {
        var open = new HashSet<string>(Nodes.Cast<TreeNode>().Where(x => x.IsExpanded).Select(x => x.Name));
        BeginUpdate();
        try
        {
            Nodes.Clear();
            foreach (var group in entries.GroupBy(key).OrderBy(g => g.Key))
            {
                Entry[] games = group.ToArray();
                var node = new TreeNode(group.Key + " (" + games.Length + ")") { Tag = games, Name = group.Key };
                node.Nodes.Add(new TreeNode("Cargar juegos"));
                Nodes.Add(node);
                if (open.Contains(group.Key)) node.Expand();
                if (selected != null && games.Contains(selected) && node.IsExpanded)
                    SelectedNode = node.Nodes[selected.id];
            }
        }
        finally { EndUpdate(); }
    }

    public void FocusGame(Entry game)
    {
        if (game == null) return;
        TreeNode parent = Nodes.Cast<TreeNode>().FirstOrDefault(node => node.Tag is Entry[] entries && entries.Contains(game));
        if (parent == null) return;
        parent.Expand();
        SelectedNode = parent.Nodes[game.id];
        SelectedNode?.EnsureVisible();
        Focus();
    }
}
