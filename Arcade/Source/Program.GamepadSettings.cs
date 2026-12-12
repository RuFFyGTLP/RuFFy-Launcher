using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal partial class Program
{
    private static string GamepadSettingsPath => Path.Combine(Home, "Mandos.json");

    private static GamepadSettings ReadGamepadSettings()
    {
        try
        {
            string text = LibraryUserState.Read(GamepadSettingsPath);
            var settings = String.IsNullOrWhiteSpace(text) ? new GamepadSettings() : SteamJson().Deserialize<GamepadSettings>(text);
            return settings?.IsValid() == true ? settings : new GamepadSettings();
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is InvalidOperationException || error is ArgumentException)
        {
            return new GamepadSettings();
        }
    }

    private static void SaveGamepadSettings(GamepadSettings settings)
    {
        if (settings?.IsValid() != true)
            throw new InvalidOperationException("Asigna cada botón a una sola acción.");
        LibraryUserState.Update(GamepadSettingsPath, _ => SteamJson().Serialize(settings));
    }

    private static Form BuildGamepadEditionPicker(Entry[] editions, int current, Action<int> choose)
    {
        var dialog = new Form
        {
            Text = "Elegir edición",
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(460, 270),
            MinimumSize = new Size(360, 220),
            AutoScaleMode = AutoScaleMode.Dpi,
            BackColor = GSide,
            ForeColor = GInk,
            Font = Typeface(11f, FontStyle.Regular)
        };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var label = GLabel("Selecciona una edición y pulsa Continuar.", 10f, GInk);
        label.AutoSize = true;
        var list = new ListBox { Dock = DockStyle.Fill, AccessibleName = "Ediciones disponibles", IntegralHeight = false, HorizontalScrollbar = true };
        list.Items.AddRange(editions.Select(entry => (object)(entry.title + " · " + Source(entry) +
            (String.IsNullOrWhiteSpace(entry.engine) ? "" : " · " + entry.engine))).ToArray());
        if (list.Items.Count > 0) list.SelectedIndex = Math.Max(0, Math.Min(current, list.Items.Count - 1));
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        var accept = GButton("Continuar", primary: true);
        var cancel = GButton("Cancelar");
        accept.AutoSize = cancel.AutoSize = true;
        accept.Enabled = list.SelectedIndex >= 0;
        list.SelectedIndexChanged += (_, __) => accept.Enabled = list.SelectedIndex >= 0;
        cancel.DialogResult = DialogResult.Cancel;
        accept.Click += (_, __) =>
        {
            if (list.SelectedIndex < 0) return;
            choose(list.SelectedIndex);
            dialog.DialogResult = DialogResult.OK;
        };
        actions.Controls.Add(accept);
        actions.Controls.Add(cancel);
        layout.Controls.Add(label, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(actions, 0, 2);
        dialog.Controls.Add(layout);
        dialog.AcceptButton = accept;
        dialog.CancelButton = cancel;
        dialog.ActiveControl = list;
        return dialog;
    }

    private static bool ShowGamepadSettings(Form parent, GamepadNavigation navigation)
    {
        if (navigation == null)
            return false;

        using Form dialog = BuildGamepadSettings(navigation, ReadGamepadSettings(), SaveGamepadSettings);
        return dialog.ShowDialog(parent) == DialogResult.OK;
    }

    private static Form BuildGamepadSettings(GamepadNavigation navigation, GamepadSettings current,
        Action<GamepadSettings> saveSettings, Func<IReadOnlyList<GamepadSample>> readDevices = null)
    {
        readDevices ??= navigation.ConnectedDevices;
        var dialog = new Form
        {
            Text = "Mandos", ClientSize = new Size(600, 440), MinimumSize = new Size(450, 320),
            StartPosition = FormStartPosition.CenterParent, Font = Typeface(10f, FontStyle.Regular),
            AutoScaleMode = AutoScaleMode.Dpi, BackColor = GSide, ForeColor = GInk
        };
        var timer = new Timer { Interval = 1200 };
        const int rows = 10;
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = rows, Padding = new Padding(12), AutoScroll = true
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 173));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < rows; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        dialog.Controls.Add(layout);
        GamepadButton[] inputs = Enum.GetValues(typeof(GamepadButton)).Cast<GamepadButton>().ToArray();
        string InputLabel(GamepadButton button)
        {
            if (button == GamepadButton.None)
                return "Sin asignar";
            int index = Array.IndexOf(inputs, button);
            return button + " · botón " + index + " en Windows clásico";
        }

        ComboBox Input(string caption, int row, IEnumerable<string> options)
        {
            var label = GLabel(caption, 9f, GInk);
            label.AutoSize = true;
            label.Margin = new Padding(3, 5, 3, 3);
            var combo = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = caption };
            if (options != null) combo.Items.AddRange(options.Cast<object>().ToArray());
            layout.Controls.Add(label, 0, row);
            layout.Controls.Add(combo, 1, row);
            return combo;
        }

        string[] inputLabels = inputs.Select(InputLabel).ToArray();
        ComboBox device = Input("Mando preferido", 0, null);
        ComboBox play = Input("Elegir o jugar", 2, inputLabels);
        ComboBox favorite = Input("Marcar favorito", 3, inputLabels);
        ComboBox previous = Input("Colección anterior", 4, inputLabels);
        ComboBox next = Input("Siguiente colección", 5, inputLabels);
        ComboBox back = Input("Atrás en diálogos", 6, new[] { "Automático" }.Concat(inputLabels.Skip(1)));
        ComboBox repeat = Input("Repetición al mantener", 7, new[] { "Normal", "Lenta", "Desactivada" });
        var active = GLabel("", 9f, GFog);
        active.AutoSize = true;
        active.AccessibleName = "Estado del mando";
        active.MaximumSize = new Size(375, 0);
        layout.Controls.Add(active, 0, 1);
        layout.SetColumnSpan(active, 2);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        layout.Controls.Add(actions, 0, 8);
        layout.SetColumnSpan(actions, 2);
        var status = GLabel("", 9f, GFog);
        status.AutoSize = true;
        status.MaximumSize = new Size(375, 0);
        status.AccessibleName = "Estado de los ajustes del mando";
        layout.Controls.Add(status, 0, 9);
        layout.SetColumnSpan(status, 2);

        List<(string id, string name)> choices = new List<(string id, string name)>();
        string Preference() => device.SelectedIndex >= 0 && device.SelectedIndex < choices.Count
            ? choices[device.SelectedIndex].id : null;
        void RefreshDevices(string preferred)
        {
            IReadOnlyList<GamepadSample> connected = readDevices();
            var latest = new List<(string id, string name)> { (null, "Automático") };
            latest.AddRange(connected.Select(sample => (sample.Id, sample.Name)));
            bool disconnected = preferred != null && !connected.Any(sample => sample.Id == preferred);
            if (disconnected)
                latest.Add((preferred, "Preferido desconectado · " + preferred));
            if (!choices.SequenceEqual(latest))
            {
                choices = latest;
                device.BeginUpdate();
                device.Items.Clear();
                device.Items.AddRange(choices.Select(choice => choice.name).Cast<object>().ToArray());
                device.EndUpdate();
            }
            int selection = Math.Max(0, choices.FindIndex(choice => choice.id == preferred));
            if (device.SelectedIndex != selection)
                device.SelectedIndex = selection;

            GamepadSample activeDevice = connected.FirstOrDefault(sample => sample.Id == navigation.ActiveDevice?.Id);
            string activity = activeDevice != null ? "Mando activo · " + activeDevice.Name :
                connected.Count == 0 ? "Ningún mando conectado" : "Ningún mando activo";
            active.Text = disconnected ? activity + " · El preferido volverá a usarse al reconectarlo." : activity;
        }

        void Fill(GamepadSettings values)
        {
            RefreshDevices(values.PreferredDevice);
            play.SelectedIndex = Array.IndexOf(inputs, values.Play);
            favorite.SelectedIndex = Array.IndexOf(inputs, values.Favorite);
            previous.SelectedIndex = Array.IndexOf(inputs, values.Previous);
            next.SelectedIndex = Array.IndexOf(inputs, values.Next);
            back.SelectedIndex = Array.IndexOf(inputs, values.DialogBack);
            repeat.SelectedIndex = (int)values.Repeat;
        }

        GamepadButton SelectedButton(ComboBox combo) => combo.SelectedIndex >= 0 ? inputs[combo.SelectedIndex] : GamepadButton.None;
        GamepadSettings SelectedSettings() => new GamepadSettings
        {
            PreferredDevice = Preference(), Play = SelectedButton(play), Favorite = SelectedButton(favorite),
            Previous = SelectedButton(previous), Next = SelectedButton(next), DialogBack = SelectedButton(back),
            Repeat = (GamepadRepeat)Math.Max(0, repeat.SelectedIndex)
        };

        Button Add(string caption, Action handler, bool primary = false)
        {
            Button button = GButton(caption, primary);
            button.AutoSize = true;
            button.MinimumSize = new Size(125, 35);
            actions.Controls.Add(button);
            button.Click += (_, __) => handler();
            return button;
        }

        Button save = Add("Guardar", () =>
        {
            try
            {
                GamepadSettings updated = SelectedSettings();
                saveSettings(updated);
                navigation.Configure(updated);
                dialog.DialogResult = DialogResult.OK;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is InvalidOperationException || error is ArgumentException)
            {
                status.Text = error.Message;
            }
        }, true);
        dialog.AcceptButton = save;
        void ShowValidation()
        {
            GamepadSettings values = SelectedSettings();
            save.Enabled = values.IsValid();
            status.Text = !save.Enabled ?
                (values.DialogBack != GamepadButton.None && values.DialogBack == values.DialogAcceptButton
                    ? "Elige un botón distinto para confirmar y volver en los diálogos."
                    : "Asigna cada botón a una sola acción.") :
                "Diálogos · Confirmar: " + values.DialogAcceptButton + " · Atrás: " + values.DialogBackButton;
        }
        Add("Restaurar valores", () =>
        {
            Fill(new GamepadSettings());
            status.Text = "Pulsa Guardar para aplicar los valores originales.";
        });
        Button cancel = Add("Cancelar", () => dialog.DialogResult = DialogResult.Cancel);
        cancel.DialogResult = DialogResult.Cancel;
        dialog.CancelButton = cancel;
        foreach (ComboBox choice in new[] { play, favorite, previous, next, back, repeat })
            choice.SelectedIndexChanged += (_, __) => ShowValidation();
        timer.Tick += (_, __) =>
        {
            if (!device.DroppedDown) RefreshDevices(Preference());
        };
        dialog.Shown += (_, __) => timer.Start();
        dialog.Disposed += (_, __) => timer.Dispose();
        Fill(current);
        ShowValidation();
        return dialog;
    }
}
