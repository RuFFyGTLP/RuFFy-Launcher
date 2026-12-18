using System;
using System.Drawing;
using System.Windows.Forms;

internal partial class Program
{
    private static void AttachAppMenu(Form form, Button owner, Action beforeRun, params (string Title, Action Run)[] entries)
    {
        var menu = ArcadeMenu(owner.AccessibleName);
        foreach (var (labelText, handler) in entries)
        {
            if (handler == null)
            {
                menu.Items.Add(new ToolStripSeparator());
                continue;
            }
            menu.Items.Add(labelText).Click += (_, _) =>
            {
                beforeRun?.Invoke();
                handler();
            };
        }
        owner.ContextMenuStrip = menu;
        owner.Click += (_, _) => menu.Show(owner, new Point(0, owner.Height));
        form.Disposed += (_, _) => menu.Dispose();
    }
}
