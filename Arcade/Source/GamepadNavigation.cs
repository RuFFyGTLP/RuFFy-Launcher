using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[Flags]
internal enum GamepadButton
{
    None = 0,
    A = 1 << 0,
    B = 1 << 1,
    X = 1 << 2,
    Y = 1 << 3,
    LB = 1 << 4,
    RB = 1 << 5,
    LT = 1 << 6,
    RT = 1 << 7,
    Back = 1 << 8,
    Start = 1 << 9,
    LS = 1 << 10,
    RS = 1 << 11
}

internal enum GamepadDirection
{
    None,
    Up,
    Right,
    Down,
    Left
}

internal enum GamepadRepeat { Normal, Lento, Desactivado }

internal sealed class GamepadSettings
{
    public string PreferredDevice { get; set; }
    public GamepadButton Play { get; set; } = GamepadButton.A;
    public GamepadButton Favorite { get; set; } = GamepadButton.X;
    public GamepadButton Previous { get; set; } = GamepadButton.LB;
    public GamepadButton Next { get; set; } = GamepadButton.RB;
    public GamepadButton DialogBack { get; set; }
    public GamepadRepeat Repeat { get; set; }

    internal GamepadButton DialogAcceptButton => Play == GamepadButton.None ? GamepadButton.A : Play;
    internal GamepadButton DialogBackButton => DialogBack != GamepadButton.None ? DialogBack :
        DialogAcceptButton == GamepadButton.B ? GamepadButton.Back : GamepadButton.B;

    internal bool IsValid()
    {
        GamepadButton[] assigned = { Play, Favorite, Previous, Next };
        return Enum.IsDefined(typeof(GamepadRepeat), Repeat) &&
            Enum.IsDefined(typeof(GamepadButton), DialogBack) && DialogBack != DialogAcceptButton &&
            assigned.All(button => Enum.IsDefined(typeof(GamepadButton), button)) &&
            assigned.Where(button => button != GamepadButton.None).Distinct().Count() ==
            assigned.Count(button => button != GamepadButton.None);
    }
}

internal sealed class GamepadSample
{
    internal string Id { get; }
    internal string Name { get; }
    internal GamepadButton Buttons { get; }
    internal GamepadDirection Direction { get; }
    internal byte? LeftTrigger { get; }
    internal byte? RightTrigger { get; }

    internal GamepadSample(string id, string name, GamepadButton buttons, GamepadDirection direction,
        byte? leftTrigger = null, byte? rightTrigger = null)
    {
        Id = id;
        Name = name;
        Buttons = buttons;
        Direction = direction;
        LeftTrigger = leftTrigger;
        RightTrigger = rightTrigger;
    }
}

[Flags]
internal enum GamepadCommand
{
    None = 0,
    Play = 1,
    Favorite = 2,
    Previous = 4,
    Next = 8
}

internal sealed class GamepadInputRouter
{
    private GamepadSettings settings;
    private GamepadButton previous;
    private GamepadDirection previousDirection;
    private int repeatAt;
    private bool armed;
    internal GamepadSample Active { get; private set; }
    internal GamepadButton DialogBackButton => settings.DialogBackButton;
    internal GamepadButton DialogAcceptButton => settings.DialogAcceptButton;

    internal GamepadInputRouter(GamepadSettings settings)
    {
        Configure(settings);
    }

    internal void Configure(GamepadSettings configured)
    {
        settings = configured?.IsValid() == true ? configured : new GamepadSettings();
        Suspend();
    }

    internal void Suspend()
    {
        armed = false;
        previous = GamepadButton.None;
        previousDirection = GamepadDirection.None;
        repeatAt = 0;
    }

    internal (GamepadCommand commands, GamepadDirection move, GamepadButton pressed) Accept(IReadOnlyList<GamepadSample> devices, int now)
    {
        GamepadSample selected = devices.FirstOrDefault(device => device.Id == settings.PreferredDevice) ??
            devices.FirstOrDefault(device => device.Id == Active?.Id) ?? devices.FirstOrDefault();
        if (selected?.Id != Active?.Id)
            Suspend();
        Active = selected;
        if (selected == null)
            return default;

        if (!armed)
        {
            armed = selected.Buttons == GamepadButton.None && selected.Direction == GamepadDirection.None;
            return default;
        }

        GamepadButton buttons = selected.Buttons;
        if (selected.LeftTrigger >= 98 && (previous & GamepadButton.LT) != 0) buttons |= GamepadButton.LT;
        if (selected.RightTrigger >= 98 && (previous & GamepadButton.RT) != 0) buttons |= GamepadButton.RT;
        GamepadButton edges = buttons & ~previous;
        previous = buttons;
        GamepadCommand commands = GamepadCommand.None;
        if ((edges & settings.Play) != 0) commands |= GamepadCommand.Play;
        if ((edges & settings.Favorite) != 0) commands |= GamepadCommand.Favorite;
        if ((edges & settings.Previous) != 0) commands |= GamepadCommand.Previous;
        if ((edges & settings.Next) != 0) commands |= GamepadCommand.Next;

        GamepadDirection move = GamepadDirection.None;
        bool newDirection = selected.Direction != previousDirection;
        previousDirection = selected.Direction;
        if (selected.Direction != GamepadDirection.None && (newDirection ||
            (settings.Repeat != GamepadRepeat.Desactivado && unchecked(now - repeatAt) >= 0)))
        {
            move = selected.Direction;
            int interval = settings.Repeat == GamepadRepeat.Lento ? (newDirection ? 500 : 185) : (newDirection ? 315 : 95);
            repeatAt = unchecked(now + interval);
        }
        return (commands, move, edges);
    }
}

internal interface IGamepadProvider
{
    IReadOnlyList<GamepadSample> Read();
}

internal static class GamepadMapper
{
    internal static GamepadSample XInput(uint slot, ushort buttons, byte leftTrigger, byte rightTrigger, short x, short y)
    {
        var mapped = (GamepadButton)((buttons >> 12) & 15);
        if ((buttons & 0x0100) != 0) mapped |= GamepadButton.LB;
        if ((buttons & 0x0200) != 0) mapped |= GamepadButton.RB;
        if ((buttons & 0x0020) != 0) mapped |= GamepadButton.Back;
        if ((buttons & 0x0010) != 0) mapped |= GamepadButton.Start;
        if ((buttons & 0x0040) != 0) mapped |= GamepadButton.LS;
        if ((buttons & 0x0080) != 0) mapped |= GamepadButton.RS;
        if (leftTrigger >= 128) mapped |= GamepadButton.LT;
        if (rightTrigger >= 128) mapped |= GamepadButton.RT;

        int horizontal = ((buttons & 8) != 0 ? 1 : 0) - ((buttons & 4) != 0 ? 1 : 0);
        int vertical = ((buttons & 2) != 0 ? 1 : 0) - ((buttons & 1) != 0 ? 1 : 0);
        GamepadDirection move = (buttons & 15) != 0 ? AxisDirection(horizontal, vertical) :
            AxisDirection(x / 32768d, -y / 32768d);

        return new GamepadSample("xinput:" + slot, "XInput · Mando " + (slot + 1), mapped, move, leftTrigger, rightTrigger);
    }

    internal static GamepadSample WinMm(uint slot, uint buttons, uint pov, uint x, uint y,
        uint xmin, uint xmax, uint ymin, uint ymax, string product)
    {
        var mapped = (GamepadButton)(buttons & 0x0FFF);
        GamepadDirection move = pov < 36000 ? (GamepadDirection)(((pov + 4500) / 9000) % 4 + 1) :
            AxisDirection(CalibratedAxis(x, xmin, xmax), CalibratedAxis(y, ymin, ymax));
        string name = "Windows · Mando " + (slot + 1);
        if (!String.IsNullOrWhiteSpace(product) && !String.Equals(product, "Joystick", StringComparison.OrdinalIgnoreCase))
            name += " · " + product.Trim();
        return new GamepadSample("winmm:" + slot, name, mapped, move);
    }

    private static double CalibratedAxis(uint value, uint minimum, uint maximum) =>
        maximum <= minimum || value < minimum || value > maximum ? 0 :
            (2 * ((double)value - minimum) / (maximum - minimum)) - 1;

    private static GamepadDirection AxisDirection(double x, double y)
    {
        const double threshold = 0.46;
        if (Math.Abs(x) > Math.Abs(y))
            return x > threshold ? GamepadDirection.Right : x < -threshold ? GamepadDirection.Left : GamepadDirection.None;
        return y > threshold ? GamepadDirection.Down : y < -threshold ? GamepadDirection.Up : GamepadDirection.None;
    }
}

internal sealed class XInputGamepads : IGamepadProvider
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ControllerState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger;
        public byte RightTrigger;
        public short LeftX;
        public short LeftY;
        public short RightX;
        public short RightY;
    }

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputGetState(uint controller, out ControllerState state);

    private bool unavailable;
    public IReadOnlyList<GamepadSample> Read()
    {
        var devices = new List<GamepadSample>(4);
        if (unavailable)
            return devices;
        try
        {
            for (uint slot = 0; slot < 4; slot++)
            {
                if (XInputGetState(slot, out ControllerState state) == 0)
                    devices.Add(GamepadMapper.XInput(slot, state.Buttons, state.LeftTrigger, state.RightTrigger, state.LeftX, state.LeftY));
            }
        }
        catch (DllNotFoundException) { unavailable = true; }
        catch (EntryPointNotFoundException) { unavailable = true; }
        return devices;
    }
}

internal sealed class WinMmGamepads : IGamepadProvider
{
    [StructLayout(LayoutKind.Sequential)]
    private struct JoystickInfo
    {
        public uint Size, Flags, X, Y, Z, R, U, V, Buttons, ButtonNumber, Pov, Reserved1, Reserved2;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct JoystickCaps
    {
        public ushort ManufacturerId, ProductId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Name;
        public uint XMin, XMax, YMin, YMax, ZMin, ZMax, ButtonCount, PeriodMin, PeriodMax,
            RMin, RMax, UMin, UMax, VMin, VMax, Capabilities, MaxAxes, AxesCount, MaxButtons;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string RegistryKey;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string Driver;
    }

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern uint joyGetNumDevs();

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern uint joyGetPosEx(uint joystick, ref JoystickInfo state);

    [DllImport("winmm.dll", EntryPoint = "joyGetDevCapsW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetCaps(UIntPtr joystick, out JoystickCaps capabilities, uint size);

    private readonly Dictionary<uint, JoystickCaps> calibration = new Dictionary<uint, JoystickCaps>();
    private bool unavailable;
    public IReadOnlyList<GamepadSample> Read()
    {
        const uint xyAndButtons = 0x83, discretePov = 0x40, continuousPov = 0x200,
            hasPov = 0x10, hasContinuousPov = 0x40;
        uint PovFlags(JoystickCaps caps) => (caps.Capabilities & hasPov) == 0 ? 0 :
            (caps.Capabilities & hasContinuousPov) != 0 ? continuousPov : discretePov;
        var devices = new List<GamepadSample>();
        if (unavailable)
            return devices;

        try
        {
            uint total = Math.Min(16, joyGetNumDevs());
            for (uint slot = 0; slot < total; slot++)
            {
                bool known = calibration.TryGetValue(slot, out JoystickCaps caps);
                var state = new JoystickInfo
                {
                    Size = (uint)Marshal.SizeOf(typeof(JoystickInfo)),
                    Flags = xyAndButtons | (known ? PovFlags(caps) : 0)
                };
                if (joyGetPosEx(slot, ref state) != 0)
                {
                    calibration.Remove(slot);
                    continue;
                }

                if (!known)
                {
                    if (GetCaps(new UIntPtr(slot), out caps, (uint)Marshal.SizeOf(typeof(JoystickCaps))) != 0)
                        continue;
                    calibration[slot] = caps;
                    state.Flags |= PovFlags(caps);
                    if (PovFlags(caps) != 0 && joyGetPosEx(slot, ref state) != 0)
                        continue;
                }
                devices.Add(GamepadMapper.WinMm(slot, state.Buttons, PovFlags(caps) != 0 ? state.Pov : UInt32.MaxValue,
                    state.X, state.Y, caps.XMin, caps.XMax, caps.YMin, caps.YMax, caps.Name));
            }
        }
        catch (DllNotFoundException) { unavailable = true; }
        catch (EntryPointNotFoundException) { unavailable = true; }
        return devices;
    }
}

internal static class GamepadDialogNavigation
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr window, uint relationship);

    internal static bool IsOwnedModal(Form active, Form root)
    {
        if (active == null || active == root || !active.Modal || active.IsDisposed || !active.Enabled)
            return false;
        for (Form owner = active.Owner; owner != null; owner = owner.Owner)
        {
            if (owner == root)
                return true;
        }
        if (!active.IsHandleCreated || !root.IsHandleCreated) return false;
        const uint ownerRelationship = 4;
        for (IntPtr owner = GetWindow(active.Handle, ownerRelationship); owner != IntPtr.Zero; owner = GetWindow(owner, ownerRelationship))
            if (owner == root.Handle) return true;
        return false;
    }

    internal static void Apply(Form dialog, GamepadDirection move, bool activate, bool back)
    {
        Control active = dialog.ActiveControl;
        while (active is ContainerControl nested && !(active is NumericUpDown) && nested.ActiveControl != null)
            active = nested.ActiveControl;

        if (back)
        {
            if (active is ComboBox open && open.DroppedDown)
                open.DroppedDown = false;
            else if (dialog.CancelButton is Control cancel && cancel.CanSelect)
                dialog.CancelButton.PerformClick();
            else if (dialog.CancelButton == null && dialog.ControlBox && dialog.DialogResult == DialogResult.None)
                dialog.Close();
            return;
        }

        if (activate)
        {
            if (active is IButtonControl button && active.CanSelect)
                button.PerformClick();
            else if (active is CheckedListBox checklist && checklist.SelectedIndex >= 0)
                checklist.SetItemChecked(checklist.SelectedIndex, !checklist.GetItemChecked(checklist.SelectedIndex));
            else if (active is CheckBox check && check.AutoCheck)
                check.CheckState = check.CheckState == CheckState.Unchecked ? CheckState.Checked :
                    check.ThreeState && check.CheckState == CheckState.Checked ? CheckState.Indeterminate : CheckState.Unchecked;
            else if (active is RadioButton radio && radio.AutoCheck)
                radio.Checked = true;
            else if (active is DateTimePicker date && date.ShowCheckBox)
                date.Checked = !date.Checked;
            else if (active is ComboBox combo && combo.Items.Count > 0 && combo.Visible)
                combo.DroppedDown = !combo.DroppedDown;
            else if ((active is ListBox || active is ListView || active is TreeView) &&
                dialog.AcceptButton is Control accept && accept.CanSelect)
                dialog.AcceptButton.PerformClick();
            else
                dialog.SelectNextControl(active, true, true, true, true);
            return;
        }

        if (move == GamepadDirection.None)
            return;
        bool forward = move == GamepadDirection.Right || move == GamepadDirection.Down;
        bool vertical = move == GamepadDirection.Up || move == GamepadDirection.Down;
        if (vertical && MoveSelection(active, forward ? 1 : -1))
            return;
        if (!vertical && active is TreeView tree && tree.SelectedNode is TreeNode node)
        {
            if (forward && node.Nodes.Count > 0)
            {
                if (node.IsExpanded) tree.SelectedNode = node.FirstNode;
                else node.Expand();
                return;
            }
            if (!forward && (node.Parent != null || node.IsExpanded))
            {
                if (node.IsExpanded) node.Collapse();
                else tree.SelectedNode = node.Parent;
                return;
            }
        }
        if (!vertical && active is TabControl tabs && tabs.TabCount > 0)
        {
            tabs.SelectedIndex = MoveWithin(tabs.SelectedIndex, tabs.TabCount, forward ? 1 : -1);
            return;
        }
        dialog.SelectNextControl(active, forward, true, true, true);
    }

    internal static bool MoveSelection(Control control, int direction)
    {
        if (control is ComboBox combo && combo.Items.Count > 0)
        {
            combo.SelectedIndex = MoveWithin(combo.SelectedIndex, combo.Items.Count, direction);
            return true;
        }
        if (control is ListBox list && list.SelectionMode != SelectionMode.None && list.Items.Count > 0)
        {
            list.SelectedIndex = MoveWithin(list.SelectedIndex, list.Items.Count, direction);
            return true;
        }
        if (control is ListView listView && listView.Items.Count > 0)
        {
            int current = listView.SelectedIndices.Count == 0 ? -1 : listView.SelectedIndices[0];
            int next = MoveWithin(current, listView.Items.Count, direction);
            if (current == next && listView.SelectedIndices.Count == 1) return true;
            listView.SelectedIndices.Clear();
            listView.Items[next].Selected = true;
            listView.Items[next].Focused = true;
            listView.EnsureVisible(next);
            return true;
        }
        if (control is NumericUpDown number && !number.ReadOnly)
        {
            if (direction > 0) number.DownButton();
            else number.UpButton();
            return true;
        }
        if (control is DateTimePicker date && date.ShowCheckBox && date.Checked)
        {
            DateTime next = date.Value.AddDays(direction);
            date.Value = next < date.MinDate ? date.MinDate : next > date.MaxDate ? date.MaxDate : next;
            return true;
        }
        if (control is TrackBar slider)
        {
            long value = (long)slider.Value + (long)direction * slider.SmallChange;
            slider.Value = (int)Math.Max(slider.Minimum, Math.Min(slider.Maximum, value));
            return true;
        }
        if (control is TreeView tree && tree.Nodes.Count > 0)
        {
            TreeNode node = tree.SelectedNode;
            tree.SelectedNode = node == null ? tree.Nodes[0] :
                (direction > 0 ? node.NextVisibleNode : node.PrevVisibleNode) ?? node;
            return true;
        }
        return false;
    }

    private static int MoveWithin(int index, int total, int direction) =>
        index < 0 && direction < 0 ? total - 1 : Math.Max(0, Math.Min(index + direction, total - 1));
}

internal sealed class GamepadNavigation : IDisposable
{
    private readonly Timer timer = new Timer { Interval = 65 };
    private readonly GamepadInputRouter router;
    private readonly IGamepadProvider[] providers;
    private readonly Action<int, int> move;
    private readonly Action play;
    private readonly Action favorite;
    private readonly Action nextCollection;
    private readonly Action previousCollection;
    private readonly Form root;
    internal GamepadSample ActiveDevice => router.Active;
    private Form target;
    private bool disposed;

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    public GamepadNavigation(Form window, Action<int, int> move, Action play, Action favorite,
        Action nextCollection, Action previousCollection, GamepadSettings settings = null)
    {
        router = new GamepadInputRouter(settings);
        root = window;
        providers = new IGamepadProvider[] { new XInputGamepads(), new WinMmGamepads() };
        this.move = move;
        this.play = play;
        this.favorite = favorite;
        this.nextCollection = nextCollection;
        this.previousCollection = previousCollection;
        timer.Tick += (_, __) =>
        {
            Form active = Form.ActiveForm;
            bool modal = GamepadDialogNavigation.IsOwnedModal(active, window);
            if (active == null || !active.IsHandleCreated || active.Handle != GetForegroundWindow() ||
                (!modal && (active != window || !window.Enabled)))
            {
                router.Suspend();
                target = null;
                return;
            }

            Route(active, modal, ConnectedDevices(), Environment.TickCount);
        };
        window.Shown += StartPolling;
    }

    internal void Route(Form active, bool modal, IReadOnlyList<GamepadSample> devices, int now)
    {
        if (disposed || active == null || active.IsDisposed) return;
        if (target != active)
        {
            router.Suspend();
            target = active;
        }
        var input = router.Accept(devices, now);
        if (modal)
        {
            GamepadDialogNavigation.Apply(active, input.move,
                (input.pressed & router.DialogAcceptButton) != 0, (input.pressed & router.DialogBackButton) != 0);
            return;
        }

        switch (input.move)
        {
            case GamepadDirection.Up: move(0, -1); break;
            case GamepadDirection.Down: move(0, 1); break;
            case GamepadDirection.Left: move(-1, 0); break;
            case GamepadDirection.Right: move(1, 0); break;
        }
        if ((input.commands & GamepadCommand.Play) != 0)
        {
            // Confirmation may open a modal window before returning.
            router.Suspend();
            play();
            return;
        }
        if ((input.commands & GamepadCommand.Favorite) != 0) favorite();
        GamepadCommand collection = input.commands & (GamepadCommand.Previous | GamepadCommand.Next);
        if (collection == GamepadCommand.Previous) previousCollection();
        if (collection == GamepadCommand.Next) nextCollection();
    }

    internal IReadOnlyList<GamepadSample> ConnectedDevices() => providers.SelectMany(provider => provider.Read()).ToArray();

    internal void Configure(GamepadSettings settings) => router.Configure(settings);

    private void StartPolling(object sender, EventArgs args) => timer.Start();

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        root.Shown -= StartPolling;
        timer.Dispose();
    }
}
