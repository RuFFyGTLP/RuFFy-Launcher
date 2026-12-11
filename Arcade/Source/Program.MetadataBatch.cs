using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal partial class Program
{
    private sealed class MetadataUndo
    {
        public string Before { get; set; }
        public string After { get; set; }
        public MetadataUndo Previous { get; set; }
    }

    private static string MetadataBatchUndoPath => Path.Combine(Home, "Metadatos-lote-undo.json");

    private static void ShowMetadataBatch(Form parent, IEnumerable<Entry> games)
    {
        using (Form dialog = BuildMetadataBatch(games))
            dialog.ShowDialog(parent);
    }

    private static MetadataUndo ReadMetadataUndo()
    {
        string text = LibraryUserState.Read(MetadataBatchUndoPath);
        return String.IsNullOrWhiteSpace(text) ? null : SteamJson().Deserialize<MetadataUndo>(text);
    }

    private static MetadataUndo ApplicableMetadataUndo(MetadataUndo undo, string current)
    {
        return undo?.After == current ? undo : undo?.Previous?.After == current ? undo.Previous : null;
    }

    private static Form BuildMetadataBatch(IEnumerable<Entry> games)
    {
        var dialog = new Form
        {
            Text = "Editar metadatos en lote", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(740, 540), MinimumSize = new Size(590, 445),
            BackColor = GSide, ForeColor = GInk, Font = Typeface(10f, FontStyle.Regular)
        };

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(12) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        dialog.Controls.Add(layout);
        var search = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Buscar fichas para editar" };
        var list = new CheckedListBox { Dock = DockStyle.Fill, FormattingEnabled = true, CheckOnClick = true, AccessibleName = "Fichas seleccionadas" };
        list.Format += (_, e) =>
        {
            if (e.ListItem is Entry entry) e.Value = entry.title + " · " + Source(entry);
        };
        var options = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        var platform = new TextBox { Width = 135, AccessibleName = "Plataforma nueva" };
        var tags = new TextBox { Width = 170, AccessibleName = "Etiquetas separadas por coma" };
        var visibility = new ComboBox { Width = 123, AccessibleName = "Visibilidad", DropDownStyle = ComboBoxStyle.DropDownList };
        visibility.Items.AddRange(new[] { "Como está", "Visible", "Oculta" });
        visibility.SelectedIndex = 0;
        options.Controls.Add(GLabel("Plataforma", 9f, GInk));
        options.Controls.Add(platform);
        options.Controls.Add(GLabel("Sumar etiquetas", 9f, GInk));
        options.Controls.Add(tags);
        options.Controls.Add(visibility);
        var preview = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, AccessibleName = "Vista previa del lote" };
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        layout.Controls.Add(search, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(options, 0, 2);
        layout.Controls.Add(preview, 0, 3);
        layout.Controls.Add(actions, 0, 4);
        var checkedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Entry[] ordered = games.OrderBy(SortTitle).ToArray();
        bool populating = false;
        MetadataUndo pending = null;
        var apply = GButton("Aplicar lote", true);
        apply.Enabled = false;

        void InvalidatePlan()
        {
            pending = null;
            apply.Enabled = false;
        }

        void Render()
        {
            populating = true;
            string term = Searchable(search.Text);
            list.BeginUpdate();
            try
            {
                list.Items.Clear();
                foreach (Entry entry in ordered.Where(entry => Searchable(entry.title).Contains(term)))
                    list.Items.Add(entry, checkedIds.Contains(entry.id));
            }
            finally { list.EndUpdate(); populating = false; }
        }

        void Button(string caption, EventHandler click)
        {
            var button = GButton(caption);
            button.AutoSize = true;
            button.MinimumSize = new Size(130, 32);
            button.Click += click;
            actions.Controls.Add(button);
        }

        Button("Previsualizar", (_, _) =>
        {
            InvalidatePlan();
            try
            {
                string newPlatform = platform.Text.Trim();
                string[] toAppend = tags.Text.Split(',').Select(tag => tag.Trim()).Where(tag => tag.Length > 0).ToArray();
                bool? hidden = visibility.SelectedIndex == 0 ? (bool?)null : visibility.SelectedIndex == 2;
                if (checkedIds.Count == 0 || (newPlatform.Length == 0 && toAppend.Length == 0 && !hidden.HasValue))
                    throw new InvalidOperationException("Marca fichas e indica al menos un cambio.");
                string current = LibraryUserState.Read(ManualMetadataPath);
                var metadata = ReadManualMetadata(current);
                var lines = new List<string>();
                foreach (Entry entry in ordered.Where(entry => checkedIds.Contains(entry.id)))
                {
                    metadata.TryGetValue(entry.id, out ManualMetadata saved);
                    saved ??= new ManualMetadata();
                    var fields = new List<string>();
                    string oldPlatform = saved.Platform ?? entry.system;
                    if (newPlatform.Length != 0 && oldPlatform != newPlatform)
                    {
                        fields.Add("plataforma " + oldPlatform + " → " + newPlatform);
                        saved.Platform = newPlatform;
                    }
                    if (hidden.HasValue && (saved.Hidden ?? entry.hidden) != hidden.Value)
                    {
                        fields.Add(hidden.Value ? "ocultar" : "mostrar");
                        saved.Hidden = hidden;
                    }
                    var existing = saved.Tags ?? entry.tags ?? Array.Empty<string>();
                    string[] combined = existing.Concat(toAppend).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    if (!existing.SequenceEqual(combined))
                    {
                        fields.Add("etiquetas " + String.Join(", ", combined));
                        saved.Tags = combined;
                    }
                    if (fields.Count == 0) continue;
                    lines.Add(entry.title + " · " + String.Join(" · ", fields));
                    metadata[entry.id] = saved;
                }
                if (lines.Count == 0) throw new InvalidOperationException("Las fichas ya tienen esos valores.");
                pending = new MetadataUndo { Before = current, After = SteamJson().Serialize(metadata) };
                preview.Lines = new[] { lines.Count + " fichas cambiarán." }.Concat(lines).ToArray();
                apply.Enabled = true;
            }
            catch (Exception error) { preview.Text = error.Message; }
        });
        apply.AutoSize = true;
        actions.Controls.Add(apply);
        apply.Click += (_, _) =>
        {
            MetadataUndo plan = pending;
            if (plan == null) return;
            try
            {
                LibraryUserState.Update(ManualMetadataPath, current =>
                {
                    if (current != plan.Before) throw new IOException("Los metadatos cambiaron. Repite la previsualización.");
                    MetadataUndo previous = ApplicableMetadataUndo(ReadMetadataUndo(), current);
                    plan.Previous = previous == null ? null : new MetadataUndo { Before = previous.Before, After = previous.After };
                    WriteAtomic(MetadataBatchUndoPath, SteamJson().Serialize(plan));
                    return plan.After;
                });
                preview.Text = "Lote aplicado. La biblioteca se recargará al salir del panel.";
                dialog.DialogResult = DialogResult.OK;
            }
            catch (Exception error) { preview.Text = error.Message; }
            finally { InvalidatePlan(); }
        };
        Button("Deshacer último lote", (_, _) =>
        {
            InvalidatePlan();
            try
            {
                LibraryUserState.Update(ManualMetadataPath, current =>
                {
                    MetadataUndo recorded = ReadMetadataUndo();
                    if (recorded == null) throw new IOException("No hay un lote para restaurar.");
                    MetadataUndo undo = ApplicableMetadataUndo(recorded, current);
                    if (undo == null) throw new IOException("Hubo cambios posteriores. El lote no se puede restaurar sin revisar.");
                    return undo.Before;
                });
                dialog.DialogResult = DialogResult.OK;
            }
            catch (Exception error) { preview.Text = error.Message; }
        });
        list.ItemCheck += (_, e) =>
        {
            if (populating) return;
            string id = ((Entry)list.Items[e.Index]).id;
            if (e.NewValue == CheckState.Checked) checkedIds.Add(id);
            else checkedIds.Remove(id);
            InvalidatePlan();
        };
        search.TextChanged += (_, _) => Render();
        platform.TextChanged += (_, _) => InvalidatePlan();
        tags.TextChanged += (_, _) => InvalidatePlan();
        visibility.SelectedIndexChanged += (_, _) => InvalidatePlan();
        Render();
        return dialog;
    }
}
