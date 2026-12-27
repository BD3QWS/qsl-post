using Microsoft.Win32;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace QslPost
{
internal sealed class AppearanceCombo : ComboBox
{
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (!Appearance.Dark || !IsHandleCreated || IsDisposed || (m.Msg != 15 && m.Msg != 792))
            return;
        using (var g =
                   m.Msg == 792 && m.WParam != IntPtr.Zero
                       ? Graphics.FromHdc(m.WParam)
                       : CreateGraphics()) using (var brush =
                                                      new SolidBrush(
                                                          Appearance.Paper)) using (var pen =
                                                                                        new Pen(Ui.Quiet, 1.6f))
        {
            int width = SystemInformation.VerticalScrollBarWidth + 2;
            int x = Width - width / 2 - 1, y = Height / 2;
            g.FillRectangle(brush, Width - width - 1, 1, width, Height - 2);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.DrawLines(pen, new[] { new Point(x - 4, y - 2), new Point(x, y + 2), new Point(x + 4, y - 2) });
        }
    }
}
internal static class Appearance
{
    internal static readonly string[] Options = { "跟随系统", "浅色", "深色" };
    static string file;
    internal static int Mode { get; private set; }
    internal static bool Dark { get; private set; }
    internal static Color Pick(int light, int dark)
    {
        return Color.FromArgb(unchecked((int)0xff000000) | (Dark ? dark : light));
    }
    internal static Color Paper
    {
        get {
            return Pick(0xffffff, 0x1e2632);
        }
    }
    internal static Color Canvas
    {
        get {
            return Pick(0xf3f5f8, 0x121821);
        }
    }
    internal static Color Border
    {
        get {
            return Pick(0xcbd5e1, 0x47576d);
        }
    }
    internal static Color Sidebar
    {
        get {
            return Pick(0xedf1f6, 0x18202c);
        }
    }
    internal static Color Muted
    {
        get {
            return Pick(0x4a5f75, 0xb3c2d5);
        }
    }
    static bool SystemDark()
    {
        if (Environment.OSVersion.Version.Major < 10)
            return false;
        try
        {
            return Convert.ToInt32(Registry.GetValue(
                       @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                       "AppsUseLightTheme", 1)) == 0;
        }
        catch (Exception e)
        {
            ErrorLog.Write(e);
            return false;
        }
    }
    internal static void Load(string root)
    {
        file = Path.Combine(root, "appearance.txt");
        Mode = 0;
        try
        {
            if (File.Exists(file))
            {
                int value;
                if (int.TryParse(File.ReadAllText(file), out value) && value >= 0 && value < Options.Length)
                    Mode = value;
            }
        }
        catch (Exception e)
        {
            ErrorLog.Write(e);
        }
        Dark = Mode == 2 || Mode == 0 && SystemDark();
    }
    internal static void Change(int mode)
    {
        if (mode == Mode || mode < 0 || mode >= Options.Length)
            return;
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        string temp = file + ".new";
        try
        {
            File.WriteAllText(temp, mode.ToString());
            if (File.Exists(file))
                File.Replace(temp, file, null);
            else
                File.Move(temp, file);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
        Mode = mode;
        Refresh();
    }
    internal static void Refresh()
    {
        bool dark = Mode == 2 || Mode == 0 && SystemDark();
        if (Dark == dark)
            return;
        Dark = dark;
        foreach (var form in Application.OpenForms.OfType<GlassForm>().ToArray())
        {
            if (form.IsDisposed)
                continue;
            Apply(form);
            WindowLayout.ApplyCaption(form);
            form.Invalidate(true);
        }
    }
    internal static void Apply(Control c)
    {
        if (c is GlassForm)
            c.BackColor = Canvas;
        var card = c as GlassPanel;
        if (card != null)
            card.Fill = card.Name == "navigationSurface" ? Sidebar : Paper;
        if (c is TextBoxBase || c is ListBox || c is ComboBox || c is NumericUpDown)
            c.BackColor = Paper;
        if (c is PagePreview)
            c.BackColor = Pick(0xd6e3f1, 0x10151d);
        if (c.ForeColor.ToArgb() == PickMuted(false) || c.ForeColor.ToArgb() == PickMuted(true))
            c.ForeColor = Muted;
        else
            c.ForeColor = Ui.Ink;
        var grid = c as DataGridView;
        if (grid != null)
        {
            grid.BackgroundColor = Paper;
            grid.GridColor = Pick(0xeef2f6, 0x303c4c);
            var header = grid.ColumnHeadersDefaultCellStyle;
            header.BackColor = header.SelectionBackColor = Pick(0xf8fafc, 0x273343);
            header.ForeColor = header.SelectionForeColor = Muted;
            grid.RowHeadersDefaultCellStyle.BackColor = header.BackColor;
            grid.RowHeadersDefaultCellStyle.ForeColor = Ui.Ink;
            grid.DefaultCellStyle.BackColor = Paper;
            grid.RowsDefaultCellStyle.BackColor = Paper;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Paper;
            grid.RowsDefaultCellStyle.ForeColor = Ui.Ink;
            grid.AlternatingRowsDefaultCellStyle.ForeColor = Ui.Ink;
            grid.DefaultCellStyle.ForeColor = Ui.Ink;
            grid.DefaultCellStyle.SelectionBackColor = Pick(0xe8f1fd, 0x2a4668);
            grid.DefaultCellStyle.SelectionForeColor = Pick(0x123a7d, 0xe3efff);
            return;
        }
        if (c is NumericUpDown || c.GetType().Namespace == "QslPost.TrackingView")
            return;
        foreach (Control child in c.Controls)
            Apply(child);
    }
    static int PickMuted(bool dark)
    {
        return (dark ? Color.FromArgb(179, 194, 213) : Color.FromArgb(74, 95, 117)).ToArgb();
    }
}
}