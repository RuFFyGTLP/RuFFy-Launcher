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
        return (code >= Keys.A && code <= Keys.Z) || (code >= Keys.D0 && code <= Keys.D9) || code == Keys.Enter;
    }

    internal static void Validate(Keys[] values)
    {
        if (values?.Length != Defaults.Length)
            throw new InvalidDataException("La lista de atajos está incompleta.");

        var used = new Dictionary<Keys, ArcadeKeyAction>();
        foreach (ArcadeKeyAction action in Actions)
        {
            Keys value = values[(int)action];
            if (!IsSupported(value))
                throw new InvalidDataException("El atajo de «" + Name(action) + "» no está disponible.");
            if (used.TryGetValue(value, out ArcadeKeyAction other))
                throw new InvalidDataException("«" + Name(action) + "» comparte " + Format(value) + " con «" + Name(other) + "».");
            used.Add(value, action);
        }
    }

    internal static string Format(Keys key)
    {
        string localized = new KeysConverter().ConvertToString(null, CultureInfo.GetCultureInfo("es-ES"), key);
        return (localized ?? key.ToString()).Replace("Control+", "Ctrl+");
    }

    public string Describe(ArcadeKeyAction action) => Format(keys[(int)action]);

    internal bool TryDispatch(Keys value, IReadOnlyDictionary<ArcadeKeyAction, Action> handlers)
    {
        int position = Array.IndexOf(keys, Canonical(value));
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

    private static bool ArcadeHighContrast { get; set; }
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
        const uint getClientAreaAnimation = 0x1042;
        bool animationAllowed = ReadAnimationPreference(getClientAreaAnimation, 0, out bool enabled, 0)
            ? enabled : SystemInformation.IsToolTipAnimationEnabled;
        ReduceArcadeMotion = preferences.ReduceMotion || !animationAllowed;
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

    private sealed class ArcadeKeyCapture : TextBox
    {
        public event Action<Keys> Captured;
        public ArcadeKeyCapture() { ReadOnly = true; ShortcutsEnabled = false; }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            Keys key = ArcadeKeyboard.Canonical(keyData);
            if (ArcadeKeyboard.IsSupported(key))
            {
                Captured?.Invoke(key);
                return true;
            }
            return base.ProcessCmdKey(ref message, keyData);
        }
    }

    private static bool ShowArcadeAccessibilitySettings(Form parent, ArcadeKeyboard keyboard)
    {
        ArcadeAccessibilityPreferences stored = ReadArcadeAccessibilityPreferences();
        Keys[] bindings = keyboard.Snapshot();
        using (var dialog = new Form
        {
            Text = "Accesibilidad y teclado", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(520, 460), MinimumSize = new Size(430, 415),
            AutoScaleMode = AutoScaleMode.Dpi, Font = Typeface(10f, FontStyle.Regular),
            ForeColor = GInk, BackColor = GSide
        })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(12), AutoScroll = true };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            for (int i = 0; i < ArcadeKeyboard.Actions.Length + 5; i++)
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dialog.Controls.Add(layout);
            var prompt = GLabel("Selecciona un campo y pulsa una tecla de función o Ctrl con una letra.", 9f, GFog);
            prompt.AutoSize = true;
            layout.Controls.Add(prompt, 0, 0);
            layout.SetColumnSpan(prompt, 2);

            var controls = new List<ArcadeKeyCapture>();
            foreach (ArcadeKeyAction action in ArcadeKeyboard.Actions)
            {
                int index = (int)action;
                string name = ArcadeKeyboard.Name(action);
                var caption = GLabel(name, 10f, GInk);
                caption.AutoSize = true;
                var field = new ArcadeKeyCapture { Dock = DockStyle.Fill, AccessibleName = "Atajo para " + name };
                field.Text = ArcadeKeyboard.Format(bindings[index]);
                field.Captured += value =>
                {
                    bindings[index] = value;
                    field.Text = ArcadeKeyboard.Format(value);
                };
                controls.Add(field);
                layout.Controls.Add(caption, 0, index + 1);
                layout.Controls.Add(field, 1, index + 1);
            }

            var contrast = new CheckBox { Text = "Forzar alto contraste", Checked = stored.ForceHighContrast, AutoSize = true, ForeColor = GInk };
            var motion = new CheckBox { Text = "Reducir movimiento", Checked = stored.ReduceMotion, AutoSize = true, ForeColor = GInk };
            int preferenceRow = ArcadeKeyboard.Actions.Length + 1;
            layout.Controls.Add(contrast, 0, preferenceRow);
            layout.Controls.Add(motion, 1, preferenceRow);
            var status = GLabel("Los cambios de contraste y movimiento se aplican al volver a abrir Arcade.", 9f, GFog);
            status.AutoSize = true;
            layout.Controls.Add(status, 0, preferenceRow + 1);
            layout.SetColumnSpan(status, 2);

            var defaults = GButton("Restaurar atajos");
            var save = GButton("Guardar");
            defaults.AutoSize = true;
            save.AutoSize = true;
            layout.Controls.Add(defaults, 0, preferenceRow + 2);
            layout.Controls.Add(save, 1, preferenceRow + 2);
            defaults.Click += (_, _) =>
            {
                foreach (ArcadeKeyAction action in ArcadeKeyboard.Actions)
                {
                    bindings[(int)action] = ArcadeKeyboard.Default(action);
                    controls[(int)action].Text = ArcadeKeyboard.Format(bindings[(int)action]);
                }
            };
            save.Click += (_, _) =>
            {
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
                    status.Text = error.Message;
                }
            };
            return dialog.ShowDialog(parent) == DialogResult.OK;
        }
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
