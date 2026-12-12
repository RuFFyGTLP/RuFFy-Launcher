using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal enum ArcadeKeyAction
{
    Search, Favorite, View, Play, Filters, Actions, Group, Sofa
}

internal sealed class ArcadeKeyboard
{
    private static readonly Keys[] Defaults =
    {
        Keys.Control | Keys.F, Keys.Control | Keys.D, Keys.Control | Keys.L, Keys.Control | Keys.Enter,
        Keys.F2, Keys.F3, Keys.F4, Keys.F11
    };

    internal static readonly ArcadeKeyAction[] Actions = Enum.GetValues(typeof(ArcadeKeyAction)).Cast<ArcadeKeyAction>().ToArray();
    private static readonly string[] Names =
    {
        "Buscar", "Alternar favorito", "Cambiar vista", "Jugar", "Filtros", "Acciones de búsqueda", "Agrupar", "Modo sofá"
    };

    private Keys[] keys;

    public ArcadeKeyboard() : this(Defaults) { }

    internal ArcadeKeyboard(IEnumerable<Keys> bindings)
    {
        keys = bindings.ToArray();
        Validate(keys);
    }

    internal Keys[] Snapshot() => (Keys[])keys.Clone();
    internal static string Name(ArcadeKeyAction action) => Names[(int)action];
    internal static Keys Default(ArcadeKeyAction action) => Defaults[(int)action];

    internal void Update(Keys[] bindings)
    {
        Validate(bindings);
        keys = (Keys[])bindings.Clone();
    }

    internal static Keys Canonical(Keys value) => (value & Keys.KeyCode) | (value & (Keys.Control | Keys.Shift | Keys.Alt));

    internal static bool IsSupported(Keys value)
    {
        if (value != Canonical(value)) return false;
        Keys code = value & Keys.KeyCode;
        Keys modifiers = value & Keys.Modifiers;
        if ((modifiers & Keys.Alt) != 0) return false;

        if (code >= Keys.F1 && code <= Keys.F12)
            return code != Keys.F10 && value != (Keys.Control | Keys.F4);

        if ((modifiers & Keys.Control) == 0) return false;
        if (code == Keys.A || code == Keys.C || code == Keys.V || code == Keys.X ||
            code == Keys.Y || code == Keys.Z || code == Keys.Insert) return false;
        return (code >= Keys.A && code <= Keys.Z) || (code >= Keys.D0 && code <= Keys.D9) ||
            (code >= Keys.NumPad0 && code <= Keys.NumPad9) || code == Keys.Enter;
    }

    internal static void Validate(Keys[] values)
    {
        if (values?.Length != Defaults.Length)
            throw new InvalidDataException("La lista de atajos está incompleta.");

        if (TryFindIssue(values, out _, out _, out string message))
            throw new InvalidDataException(message);
    }

    internal static bool TryFindIssue(Keys[] values, out int index, out int conflict, out string message)
    {
        var used = new Dictionary<Keys, ArcadeKeyAction>();
        foreach (ArcadeKeyAction action in Actions)
        {
            Keys value = values[(int)action];
            if (value == Keys.None) continue;
            if (!IsSupported(value))
            {
                index = (int)action;
                conflict = -1;
                message = "El atajo de «" + Name(action) + "» no está disponible.";
                return true;
            }
            if (used.TryGetValue(value, out ArcadeKeyAction other))
            {
                index = (int)action;
                conflict = (int)other;
                message = "«" + Name(action) + "» comparte " + Format(value) + " con «" + Name(other) + "».";
                return true;
            }
            used.Add(value, action);
        }
        index = conflict = -1;
        message = null;
        return false;
    }

    internal static string Format(Keys key)
    {
        if (key == Keys.None) return "Sin asignar";
        if ((key & Keys.KeyCode) == Keys.Enter)
            return ((key & Keys.Control) != 0 ? "Ctrl+" : "") + ((key & Keys.Shift) != 0 ? "Mayús+" : "") + "Entrar";
        if ((key & Keys.KeyCode) >= Keys.NumPad0 && (key & Keys.KeyCode) <= Keys.NumPad9)
            return ((key & Keys.Control) != 0 ? "Ctrl+" : "") + ((key & Keys.Shift) != 0 ? "Mayús+" : "") +
                "Num " + ((key & Keys.KeyCode) - Keys.NumPad0);
        string localized = new KeysConverter().ConvertToString(null, CultureInfo.GetCultureInfo("es-ES"), key);
        return (localized ?? key.ToString()).Replace("Control+", "Ctrl+").Replace("Shift+", "Mayús+");
    }

    public string Describe(ArcadeKeyAction action) => Format(keys[(int)action]);

    internal bool TryDispatch(Keys value, IReadOnlyDictionary<ArcadeKeyAction, Action> handlers)
    {
        if (!IsSupported(value)) return false;
        int position = Array.IndexOf(keys, value);
        if (position < 0 || !handlers.TryGetValue(Actions[position], out Action handler))
            return false;
        handler();
        return true;
    }

    public void Bind(Form form, IReadOnlyDictionary<ArcadeKeyAction, Action> handlers)
    {
        form.KeyPreview = true;
        form.KeyDown += (_, e) =>
        {
            if (e.Handled || e.SuppressKeyPress) return;
            if (TryDispatch(e.KeyData, handlers))
                e.SuppressKeyPress = e.Handled = true;
        };
    }
}

internal sealed class ArcadeAccessibilityPreferences
{
    public bool ForceHighContrast { get; set; }
    public bool ReduceMotion { get; set; }
    public int[] Bindings { get; set; }
}

internal partial class Program
{
    private static string ArcadeAccessibilityPath => Path.Combine(Home, "Accesibilidad.json");
    internal static void DrawArcadeFocus(Graphics graphics, Rectangle bounds, Control control) =>
        DrawArcadeFocus(graphics, bounds, Dpi(control));

    private static void DrawArcadeFocus(Graphics graphics, Rectangle bounds, int dpi)
    {
        int inset = Px(4, dpi);
        bounds.Inflate(-inset, -inset);
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        GraphicsState drawingState = graphics.Save();
        try
        {
            graphics.SmoothingMode = SmoothingMode.None;
            graphics.PixelOffsetMode = PixelOffsetMode.None;
            using var background = new Pen(GBack, Px(3, dpi));
            using var foreground = new Pen(GInk, Px(1, dpi)) { DashStyle = DashStyle.Dash };
            graphics.DrawRectangle(background, bounds);
            graphics.DrawRectangle(foreground, bounds);
        }
        finally { graphics.Restore(drawingState); }
    }

    internal static bool ArcadeHighContrast { get; private set; }
    private static bool ReduceArcadeMotion { get; set; }
    private static Color[] normalArcadePalette;

    private static void ConfigureNarrowSofaExit(Button exit, bool narrow, bool sofa, int dpi)
    {
        exit.Visible = narrow && sofa;
        exit.SetBounds(Px(3, dpi), Px(43, dpi), Px(41, dpi), Px(34, dpi));
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", ExactSpelling = true)]
    private static extern bool ReadAnimationPreference(uint action, uint parameter, [MarshalAs(UnmanagedType.Bool)] out bool enabled, uint flags);

    private static ArcadeAccessibilityPreferences ReadArcadeAccessibilityPreferences()
    {
        try
        {
            string json = LibraryUserState.Read(ArcadeAccessibilityPath);
            return String.IsNullOrWhiteSpace(json) ? new ArcadeAccessibilityPreferences() :
                SteamJson().Deserialize<ArcadeAccessibilityPreferences>(json) ?? new ArcadeAccessibilityPreferences();
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is InvalidOperationException || error is ArgumentException)
        {
            return new ArcadeAccessibilityPreferences();
        }
    }

    private static ArcadeKeyboard ReadArcadeKeyboard()
    {
        ArcadeAccessibilityPreferences settings = ReadArcadeAccessibilityPreferences();
        try { return settings.Bindings == null ? new ArcadeKeyboard() : new ArcadeKeyboard(settings.Bindings.Select(value => (Keys)value)); }
        catch (InvalidDataException) { return new ArcadeKeyboard(); }
    }

    private static void ApplyArcadeAccessibilityPreferences()
    {
        ArcadeAccessibilityPreferences preferences = ReadArcadeAccessibilityPreferences();
        ArcadeHighContrast = preferences.ForceHighContrast || SystemInformation.HighContrast;
        ReduceArcadeMotion = preferences.ReduceMotion || !ArcadeAnimationsAllowedByWindows();
        normalArcadePalette ??= new[] { GBack, GSide, GPanel, GEdge, GInk, GFog, GAccent, GGreen, GGold };
        if (!ArcadeHighContrast)
        {
            GBack = normalArcadePalette[0];
            GSide = normalArcadePalette[1];
            GPanel = normalArcadePalette[2];
            GEdge = normalArcadePalette[3];
            GInk = normalArcadePalette[4];
            GFog = normalArcadePalette[5];
            GAccent = normalArcadePalette[6];
            GGreen = normalArcadePalette[7];
            GGold = normalArcadePalette[8];
            return;
        }

        if (SystemInformation.HighContrast)
        {
            GBack = GSide = GPanel = SystemColors.Window;
            GInk = GFog = GEdge = SystemColors.WindowText;
            GAccent = SystemColors.Highlight;
            GGreen = GGold = SystemColors.WindowText;
        }
        else
        {
            GBack = GSide = GPanel = Color.Black;
            GInk = GFog = GEdge = Color.White;
            GAccent = Color.FromArgb(110, 229, 255);
            GGreen = GGold = Color.White;
        }
    }

    private static bool ArcadeAnimationsAllowedByWindows()
    {
        const uint getClientAreaAnimation = 0x1042;
        return ReadAnimationPreference(getClientAreaAnimation, 0, out bool enabled, 0) ?
            enabled : SystemInformation.IsToolTipAnimationEnabled;
    }

    private sealed class ArcadeKeyCapture : TextBox
    {
        public event Action<Keys> Captured;
        public event Action Rejected;
        public ArcadeKeyCapture()
        {
            ReadOnly = true;
            ShortcutsEnabled = false;
            BorderStyle = BorderStyle.FixedSingle;
            ForeColor = GInk;
            BackColor = GPanel;
        }

        protected override void OnEnter(EventArgs e)
        {
            base.OnEnter(e);
            SelectAll();
        }

        protected override void OnLeave(EventArgs e)
        {
            base.OnLeave(e);
            SelectionLength = 0;
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (keyData == Keys.Delete || ArcadeKeyboard.IsSupported(keyData))
            {
                Captured?.Invoke(keyData == Keys.Delete ? Keys.None : keyData);
                return true;
            }
            Keys code = keyData & Keys.KeyCode;
            if (code != Keys.Tab && code != Keys.Enter && code != Keys.Escape &&
                code != Keys.Menu && code != Keys.ControlKey && code != Keys.ShiftKey &&
                (keyData & Keys.Alt) == 0)
                Rejected?.Invoke();
            return base.ProcessCmdKey(ref message, keyData);
        }
    }

    private sealed class ArcadeAccessibilityStatus : Label
    {
        internal ArcadeAccessibilityStatus()
        {
            Name = "EstadoAccesibilidad";
            AccessibleRole = AccessibleRole.StatusBar;
            ForeColor = GInk;
            BackColor = GPanel;
            AutoSize = true;
            Dock = DockStyle.Fill;
            UseMnemonic = false;
        }

        internal void Announce(string message)
        {
            if (Text == message) return;
            Text = AccessibleName = message;
            if (IsHandleCreated)
                AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
        }
    }

    private static bool ShowArcadeAccessibilitySettings(Form parent, ArcadeKeyboard keyboard)
    {
        using Form dialog = BuildArcadeAccessibilitySettings(keyboard);
        return dialog.ShowDialog(parent) == DialogResult.OK;
    }

    private static Form BuildArcadeAccessibilitySettings(ArcadeKeyboard keyboard)
    {
        ArcadeAccessibilityPreferences stored = ReadArcadeAccessibilityPreferences();
        Keys[] bindings = keyboard.Snapshot();
        var dialog = new Form
        {
            Text = "Accesibilidad y teclado", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(575, 490), MinimumSize = new Size(430, 400),
            AutoScaleMode = AutoScaleMode.Dpi, Font = Typeface(10f, FontStyle.Regular),
            ForeColor = GInk, BackColor = GSide, ShowInTaskbar = false
        };
        var container = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
        container.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        container.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        container.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        dialog.Controls.Add(container);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true, TabIndex = 0 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        for (int i = 0; i < ArcadeKeyboard.Actions.Length + 1; i++)
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        container.Controls.Add(layout, 0, 1);
        var prompt = GLabel("Usa Tab para recorrer los campos. Pulsa una tecla de función o Ctrl con una letra, número o Entrar. Supr quita un atajo.", 9f, GInk);
        prompt.AutoSize = true;
        container.Controls.Add(prompt, 0, 0);

        var controls = new List<ArcadeKeyCapture>();
        var contrast = new CheckBox { Text = "Forzar alto contraste", Checked = stored.ForceHighContrast, AutoSize = true, ForeColor = GInk, TabIndex = ArcadeKeyboard.Actions.Length };
        var motion = new CheckBox { Text = "Reducir movimiento", Checked = stored.ReduceMotion, AutoSize = true, ForeColor = GInk, TabIndex = ArcadeKeyboard.Actions.Length + 1 };
        contrast.AccessibleDescription = "Se aplica al volver a abrir Arcade. La preferencia de Windows tiene prioridad.";
        motion.AccessibleDescription = "Se aplica al volver a abrir Arcade. Se respeta siempre la preferencia de Windows.";
        var status = new ArcadeAccessibilityStatus();
        bool windowsContrast = SystemInformation.HighContrast;
        bool windowsReducedMotion = !ArcadeAnimationsAllowedByWindows();
        string PreferenceStatus() => "Al reabrir Arcade: contraste " + (contrast.Checked || windowsContrast ? "alto" : "normal") +
            ". Movimiento " + (motion.Checked || windowsReducedMotion ? "reducido" : "normal") + ".";
        string FieldHelp(ArcadeKeyAction action) => "Atajo predeterminado: " + ArcadeKeyboard.Format(ArcadeKeyboard.Default(action)) + ". Supr quita este atajo.";

        void RefreshFeedback(string success = null)
        {
            for (int i = 0; i < controls.Count; i++)
            {
                string name = ArcadeKeyboard.Name(ArcadeKeyboard.Actions[i]);
                controls[i].AccessibleName = "Atajo para " + name;
                controls[i].AccessibleDescription = FieldHelp(ArcadeKeyboard.Actions[i]);
                controls[i].Text = ArcadeKeyboard.Format(bindings[i]);
                if (controls[i].Focused) controls[i].SelectAll();
            }
            if (ArcadeKeyboard.TryFindIssue(bindings, out int index, out int conflict, out string message))
            {
                controls[index].AccessibleName += ". Conflicto de atajos";
                controls[index].AccessibleDescription = message + " " + controls[index].AccessibleDescription;
                if (conflict >= 0)
                {
                    controls[conflict].AccessibleName += ". Conflicto de atajos";
                    controls[conflict].AccessibleDescription = message + " " + controls[conflict].AccessibleDescription;
                }
                status.Announce(message);
                return;
            }
            status.Announce(success ?? "Atajos válidos. " + PreferenceStatus());
        }

        foreach (ArcadeKeyAction action in ArcadeKeyboard.Actions)
        {
            int index = (int)action;
            string name = ArcadeKeyboard.Name(action);
            var caption = GLabel(name, 10f, GInk);
            caption.AutoSize = true;
            var field = new ArcadeKeyCapture { Dock = DockStyle.Fill, TabIndex = index };
            field.Captured += value =>
            {
                bindings[index] = value;
                RefreshFeedback(name + " · " + ArcadeKeyboard.Format(value) + ".");
            };
            field.Rejected += () => status.Announce("Esa combinación está reservada o no está disponible. Conserva " + ArcadeKeyboard.Format(bindings[index]) + ".");
            field.Enter += (_, _) => layout.ScrollControlIntoView(field);
            controls.Add(field);
            layout.Controls.Add(caption, 0, index);
            layout.Controls.Add(field, 1, index);
        }

        int preferenceRow = ArcadeKeyboard.Actions.Length;
        layout.Controls.Add(contrast, 0, preferenceRow);
        layout.Controls.Add(motion, 1, preferenceRow);
        contrast.CheckedChanged += (_, _) => RefreshFeedback();
        motion.CheckedChanged += (_, _) => RefreshFeedback();
        contrast.Enter += (_, _) => layout.ScrollControlIntoView(contrast);
        motion.Enter += (_, _) => layout.ScrollControlIntoView(motion);

        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, RowCount = 3, TabIndex = 1 };
        var windows = GLabel("Windows · contraste " + (windowsContrast ? "alto" : "normal") +
            " · movimiento " + (windowsReducedMotion ? "reducido" : "normal"), 9f, GFog);
        windows.AutoSize = true;
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        var defaults = GButton("Restaurar atajos");
        var save = GButton("Guardar", primary: true);
        var cancel = GButton("Cancelar");
        defaults.AutoSize = save.AutoSize = cancel.AutoSize = true;
        defaults.TabIndex = 0;
        save.TabIndex = 1;
        cancel.TabIndex = 2;
        cancel.DialogResult = DialogResult.Cancel;
        defaults.AccessibleDescription = "Repone los atajos predeterminados en el formulario. Pulsa Guardar para aplicarlos.";
        buttons.Controls.Add(defaults);
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        footer.Controls.Add(windows, 0, 0);
        footer.Controls.Add(status, 0, 1);
        footer.Controls.Add(buttons, 0, 2);
        container.Controls.Add(footer, 0, 2);
        container.SizeChanged += (_, _) =>
        {
            int textWidth = Math.Max(1, container.ClientSize.Width - container.Padding.Horizontal - prompt.Margin.Horizontal);
            prompt.MaximumSize = status.MaximumSize = windows.MaximumSize = buttons.MaximumSize = new Size(textWidth, 0);
        };
        dialog.Shown += (_, _) =>
        {
            int dpi = Dpi(dialog);
            Rectangle work = Screen.FromControl(dialog).WorkingArea;
            Size chrome = dialog.Size - dialog.ClientSize;
            dialog.MinimumSize = new Size(Math.Min(Px(430, dpi), work.Width), Math.Min(Px(400, dpi), work.Height));
            dialog.ClientSize = new Size(Math.Max(1, Math.Min(Px(575, dpi), work.Width - chrome.Width)),
                Math.Max(1, Math.Min(Px(490, dpi), work.Height - chrome.Height)));
            Rectangle center = dialog.Owner?.Bounds ?? work;
            dialog.Location = new Point(
                Math.Max(work.Left, Math.Min(center.Left + (center.Width - dialog.Width) / 2, work.Right - dialog.Width)),
                Math.Max(work.Top, Math.Min(center.Top + (center.Height - dialog.Height) / 2, work.Bottom - dialog.Height)));
        };
        dialog.AcceptButton = save;
        dialog.CancelButton = cancel;
        dialog.ActiveControl = controls[0];
        defaults.Click += (_, _) =>
        {
            foreach (ArcadeKeyAction action in ArcadeKeyboard.Actions)
                bindings[(int)action] = ArcadeKeyboard.Default(action);
            RefreshFeedback("Atajos restaurados en el formulario. Pulsa Guardar para aplicarlos.");
        };
        save.Click += (_, _) =>
        {
            if (ArcadeKeyboard.TryFindIssue(bindings, out int index, out _, out _))
            {
                layout.ScrollControlIntoView(controls[index]);
                controls[index].Focus();
                RefreshFeedback();
                return;
            }
            try
            {
                ArcadeKeyboard.Validate(bindings);
                var settings = new ArcadeAccessibilityPreferences
                {
                    ForceHighContrast = contrast.Checked, ReduceMotion = motion.Checked,
                    Bindings = bindings.Select(key => (int)key).ToArray()
                };
                LibraryUserState.Update(ArcadeAccessibilityPath, _ => SteamJson().Serialize(settings));
                keyboard.Update(bindings);
                dialog.DialogResult = DialogResult.OK;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is ArgumentException || error is InvalidOperationException || error is InvalidDataException)
            {
                status.Announce("No se pudieron guardar los cambios. " + error.Message);
            }
        };
        RefreshFeedback();
        return dialog;
    }

    private static string PosterAccessibilityText(string title, string platform, string state, bool chosen, bool favorite)
    {
        return String.Join(". ", new[]
        {
            title, String.IsNullOrWhiteSpace(platform) ? "Plataforma sin indicar" : platform,
            String.IsNullOrWhiteSpace(state) ? "Estado sin indicar" : state,
            chosen ? "Seleccionado" : null, favorite ? "Favorito" : null
        }.Where(value => !String.IsNullOrWhiteSpace(value)));
    }

    private static void VerifyArcadeAccessibility()
    {
        var keyboard = new ArcadeKeyboard();
        var profile = keyboard.Snapshot();
        Keys oldSearch = profile[(int)ArcadeKeyAction.Search];
        Keys newSearch = Keys.Control | Keys.Shift | Keys.K;
        profile[(int)ArcadeKeyAction.Search] = newSearch;
        keyboard.Update(profile);
        int hit = 0;
        var handlers = new Dictionary<ArcadeKeyAction, Action> { [ArcadeKeyAction.Search] = () => hit++ };
        if (keyboard.TryDispatch(oldSearch, handlers) || !keyboard.TryDispatch(newSearch, handlers) || hit != 1)
            throw new InvalidOperationException("El teclado no reasignó la búsqueda.");
        profile[(int)ArcadeKeyAction.Play] = newSearch;
        bool duplicateRejected = false;
        try { keyboard.Update(profile); }
        catch (InvalidDataException) { duplicateRejected = true; }
        if (!duplicateRejected || !keyboard.TryDispatch(newSearch, handlers) || hit != 2)
            throw new InvalidOperationException("El teclado aceptó un conflicto o alteró la configuración anterior.");
        if (ArcadeKeyboard.IsSupported(Keys.Control | Keys.C) || ArcadeKeyboard.IsSupported(Keys.Alt | Keys.F4) ||
            !ArcadeKeyboard.IsSupported(Keys.Control | Keys.Enter))
            throw new InvalidOperationException("El teclado no respeta los atajos reservados.");

        using var card = new Poster(new Entry { id = "prueba", title = "Planeta de prueba", system = "PC" });
        card.Bind(card.Game, "Instalado", true);
        card.SetPresentation(true, true);
        if (!card.AccessibilityObject.Name.Contains("Planeta de prueba. PC. Instalado. Seleccionado. Favorito") ||
            card.AccessibilityObject.Role != AccessibleRole.PushButton ||
            card.AccessibilityObject.DefaultAction != "Seleccionar ficha" ||
            (card.AccessibilityObject.State & AccessibleStates.Selected) == 0)
            throw new InvalidOperationException("La ficha no anuncia su título, plataforma, estado y acción.");
        card.Bind(new Entry { id = "segunda", title = "Segunda ficha", system = "Switch" }, "No instalado", false);
        if (!card.AccessibilityObject.Name.StartsWith("Segunda ficha. Switch. No instalado", StringComparison.Ordinal) ||
            card.AccessibilityObject.Name.Contains("Planeta de prueba") ||
            (card.AccessibilityObject.State & AccessibleStates.Selected) != 0)
            throw new InvalidOperationException("Una ficha reciclada conservó el nombre o la selección anterior.");
    }
}
