using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Drawing;
using System.Windows.Forms;

internal partial class Program
{
    private static void WriteAtomic(string path, string content)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, content, new UTF8Encoding(false));
            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    private static IReadOnlyDictionary<string, string> relationshipGroups;

    private static string GameGroupId(Entry entry)
    {
        return relationshipGroups != null && relationshipGroups.TryGetValue(entry.id, out string group)
            ? group : LegacyGameGroupId(entry);
    }

    private static string LegacyGameGroupId(Entry entry)
    {
        string identity = KnownGameGroupId(entry);
        groupAliases ??= ReadGroupAliases(LibraryUserState.Read(GroupAliasesPath));
        return ResolveGroup(identity, groupAliases);
    }

    private static void ReloadRelationshipGroups(IEnumerable<Entry> games)
    {
        relationshipGroups = ApplyRelationshipGroups(games, LegacyGameGroupId);
    }

    private static string KnownGameGroupId(Entry entry)
    {
        if (entry.id == "tp-dolphin" || entry.id == "tp-jarf")
            return "tp-dolphin";

        if ((IsSteamEntry(entry) && entry.args[1] == "242550") ||
            entry.id == "owned-steam-242550" ||
            String.Equals(entry.id, "galaxy-epic_Anchovy", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(entry.id, "galaxy-uplay_29e9dd0e-1921-4e7f-b614-a3b686499d87", StringComparison.OrdinalIgnoreCase))
            return "steam-242550";

        return VerifiedStoreGroupIdentity(entry) ?? entry.id;
    }

    private static Dictionary<string, string> groupAliases;
    private static string GroupAliasesPath => Path.Combine(Home, "Ediciones-equivalentes.json");

    private static Dictionary<string, string> ReadGroupAliases(string json)
    {
        return String.IsNullOrWhiteSpace(json) ? new Dictionary<string, string>() :
            SteamJson().Deserialize<Dictionary<string, string>>(json) ?? new Dictionary<string, string>();
    }

    private static string ResolveGroup(string identity, Dictionary<string, string> aliases)
    {
        if (!aliases.ContainsKey(identity))
            return identity;
        string current = identity;
        var seen = new HashSet<string>();
        while (seen.Add(current) && aliases.TryGetValue(current, out string target) && !String.IsNullOrWhiteSpace(target))
            current = target;
        return aliases.ContainsKey(current) ? identity : current;
    }

    private static void ShowEditionLinks(Form parent, IEnumerable<Entry> games)
    {
        Entry[] ordered = games.OrderBy(SortTitle).ThenBy(Source).ToArray();
        using (var dialog = new Form
        {
            Text = "Vincular ediciones de un juego",
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(740, 410),
            MinimumSize = new Size(580, 360),
            BackColor = GSide,
            ForeColor = GInk,
            Font = Typeface(10f, FontStyle.Regular)
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, Padding = new Padding(12) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dialog.Controls.Add(layout);

            var heading = GLabel("Selecciona dos fichas que correspondan al mismo juego.", 10f, GInk);
            heading.AutoSize = true;
            layout.Controls.Add(heading, 0, 0);
            layout.SetColumnSpan(heading, 2);

            ListBox PickEdition(int column, string name)
            {
                var input = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Buscar " + name };
                var list = new ListBox { Dock = DockStyle.Fill, AccessibleName = name, HorizontalScrollbar = true, FormattingEnabled = true, IntegralHeight = false };
                list.Format += (_, e) =>
                {
                    if (e.ListItem is Entry entry)
                        e.Value = entry.title + " · " + Source(entry) + " · " + entry.engine;
                };
                void Filter()
                {
                    string query = input.Text.Trim();
                    list.BeginUpdate();
                    list.Items.Clear();
                    list.Items.AddRange(ordered.Where(entry => entry.title.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0).ToArray());
                    list.EndUpdate();
                }
                input.TextChanged += (_, _) => Filter();
                Filter();
                layout.Controls.Add(input, column, 1);
                layout.Controls.Add(list, column, 2);
                return list;
            }

            ListBox primary = PickEdition(0, "Ficha principal");
            ListBox variant = PickEdition(1, "Edición adicional");
            Button link = GButton("Vincular ediciones", true);
            Button undo = GButton("Deshacer última vinculación");
            var status = GLabel("", 9f, GFog);
            status.AutoSize = true;
            link.Dock = undo.Dock = DockStyle.Fill;
            layout.Controls.Add(link, 0, 3);
            layout.Controls.Add(undo, 1, 3);
            layout.Controls.Add(status, 0, 4);
            layout.SetColumnSpan(status, 2);
            link.Click += (_, _) =>
            {
                if (!(primary.SelectedItem is Entry main) || !(variant.SelectedItem is Entry other) || main == other)
                {
                    status.Text = "Elige dos fichas diferentes.";
                    return;
                }
                try
                {
                    LibraryUserState.Update(GroupAliasesPath, json =>
                    {
                        Dictionary<string, string> aliases = ReadGroupAliases(json);
                        string a = ResolveGroup(KnownGameGroupId(main), aliases);
                        string b = ResolveGroup(KnownGameGroupId(other), aliases);
                        if (a == b) throw new InvalidOperationException("Estas fichas ya pertenecen al mismo grupo.");
                        aliases[b] = a;
                        return SteamJson().Serialize(aliases);
                    });
                    status.Text = "Ediciones vinculadas. Cierra el panel de plataformas para ver el grupo.";
                }
                catch (Exception error) { status.Text = error.Message; }
            };
            undo.Click += (_, _) =>
            {
                try
                {
                    if (!File.Exists(GroupAliasesPath))
                        throw new IOException("Todavía no hay vínculos manuales.");
                    string backup = GroupAliasesPath + ".bak";
                    LibraryUserState.Update(GroupAliasesPath, _ =>
                    {
                        string previous = File.Exists(backup) ? File.ReadAllText(backup) : "{}";
                        ReadGroupAliases(previous);
                        return previous;
                    });
                    status.Text = "Configuración anterior recuperada. Cierra el panel para recargarla.";
                }
                catch (Exception error) { status.Text = error.Message; }
            };
            dialog.ShowDialog(parent);
        }
    }

    private static Dictionary<string, string> preferredEditions;
    private static string EditionsPath => Path.Combine(Home, "Ediciones.json");

    private static Dictionary<string, string> PreferredEditions()
    {
        if (preferredEditions == null)
        {
            try
            {
                if (File.Exists(EditionsPath))
                    preferredEditions = SteamJson().Deserialize<Dictionary<string, string>>(LibraryUserState.Read(EditionsPath));
            }
            catch (Exception error) when (error is IOException || error is ArgumentException || error is InvalidOperationException || error is UnauthorizedAccessException) { }
            preferredEditions ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
        return preferredEditions;
    }

    private static Entry PreferEdition(IEnumerable<Entry> editions)
    {
        Entry[] choices = editions.ToArray();
        if (choices.Length == 1)
            return choices[0];
        PreferredEditions().TryGetValue(GameGroupId(choices[0]), out string preferred);
        return choices.FirstOrDefault(entry => entry.id == preferred) ??
            choices.FirstOrDefault(entry => !entry.ownedOnly && Reason(entry).Length == 0) ??
            choices.FirstOrDefault(entry => !entry.ownedOnly) ??
            choices.FirstOrDefault(entry => !IsTrialEdition(entry)) ?? choices[0];
    }

    private static void RememberEdition(Entry entry)
    {
        string group = GameGroupId(entry);
        Dictionary<string, string> updated = null;
        LibraryUserState.Update(EditionsPath, current =>
        {
            updated = String.IsNullOrWhiteSpace(current)
                ? new Dictionary<string, string>()
                : SteamJson().Deserialize<Dictionary<string, string>>(current) ?? new Dictionary<string, string>();
            updated[group] = entry.id;
            return SteamJson().Serialize(updated);
        });
        preferredEditions = updated;
    }
}
