using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class GamepadNavigation : IDisposable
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

    private readonly Timer timer = new Timer { Interval = 65 };
    private ushort previous;
    private int repeatAt;
    private bool armed;

    public GamepadNavigation(Form window, Action<int, int> move, Action play, Action favorite,
        Action nextCollection, Action previousCollection)
    {
        timer.Tick += (_, __) =>
        {
            if (Form.ActiveForm != window || !window.Enabled) { previous = 0; armed = false; return; }
            ControllerState state = default;
            bool connected = false;
            try
            {
                for (uint controller = 0; controller < 4; controller++)
                {
                    if (XInputGetState(controller, out state) != 0) continue;
                    connected = true;
                    break;
                }
            }
            catch (DllNotFoundException) { timer.Stop(); }
            catch (EntryPointNotFoundException) { timer.Stop(); }
            if (!connected) { previous = 0; armed = false; return; }

            ushort buttons = state.Buttons;
            if (Math.Abs((int)state.LeftX) > Math.Abs((int)state.LeftY))
            {
                if (state.LeftX > 15000) buttons |= 8;
                if (state.LeftX < -15000) buttons |= 4;
            }
            else
            {
                if (state.LeftY > 15000) buttons |= 1;
                if (state.LeftY < -15000) buttons |= 2;
            }
            if (!armed)
            {
                if (buttons == 0) armed = true;
                return;
            }
            ushort edges = (ushort)(buttons & ~previous);
            int now = Environment.TickCount;
            if ((buttons & 15) != 0 && ((edges & 15) != 0 || unchecked(now - repeatAt) >= 0))
            {
                if ((buttons & 1) != 0) move(0, -1);
                else if ((buttons & 2) != 0) move(0, 1);
                else if ((buttons & 4) != 0) move(-1, 0);
                else move(1, 0);
                repeatAt = unchecked(now + ((edges & 15) != 0 ? 315 : 95));
            }
            if ((edges & 0x1000) != 0) play();
            if ((edges & 0x4000) != 0) favorite();
            if ((edges & 0x0100) != 0) previousCollection();
            if ((edges & 0x0200) != 0) nextCollection();
            previous = buttons;
        };
        window.Shown += (_, __) => timer.Start();
    }

    public void Dispose() => timer.Dispose();
}
