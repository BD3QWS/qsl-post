using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

namespace QslPost
{
public static class Ui
{
    public static Color Ink
    {
        get {
            return Appearance.Pick(0x1e293b, 0xe6edf6);
        }
    }
    public static Color Quiet
    {
        get {
            return Appearance.Muted;
        }
    }
    public static Color Blue
    {
        get {
            return Appearance.Pick(0x1d56b8, 0x8abaff);
        }
    }
    public static Color Tint
    {
        get {
            return Appearance.Pick(0xe1edfa, 0x263f60);
        }
    }
    static readonly string Typeface = ResolveFont();
    static string ResolveFont()
    {
        foreach (var name in new[] { "Microsoft YaHei UI", "Microsoft YaHei", "Tahoma", "SimSun" })
        {
            using (var font = new Font(
                       name, 10)) if (font.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return name;
        }
        return SystemFonts.MessageBoxFont.Name;
    }
    public static Font Font(float size, bool bold)
    {
        return new Font(Typeface, size * 96f / 72f, bold ? FontStyle.Bold : FontStyle.Regular,
                        GraphicsUnit.Pixel);
    }
    public static GraphicsPath Round(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
    public static Label Label(string text, float size, bool bold)
    {
        return new GlassLabel { Text = text, Font = Font(size, bold), ForeColor = Ink,
                                BackColor = Color.Transparent, AutoSize = false };
    }
    public static Button Button(string text, Action action, bool primary)
    {
        var button =
            new GlassButton { Text = text, Primary = primary, Height = 38, Margin = new Padding(0, 0, 9, 0) };
        const TextFormatFlags flags =
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        button.Width = Math.Max(94, TextRenderer.MeasureText(text, button.Font, Size.Empty, flags).Width + 26);
        button.Click += (s, e) => Guard(button.FindForm(), action);
        return button;
    }
    public static void Guard(IWin32Window owner, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            if (!(ex is InvalidOperationException || ex is FormatException || ex is ArgumentException))
            {
                ErrorLog.Report(ex, "当前操作未完成");
                return;
            }
            MessageBox.Show(owner, ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
    public static TextBox Input(string text)
    {
        return new TextBox { Text = text,     Font = Font(9.5f, false), BorderStyle = BorderStyle.FixedSingle,
                             ForeColor = Ink, BackColor = Color.White,  Height = 30 };
    }
    public static ComboBox Combo(IEnumerable<string> values)
    {
        var b = new AppearanceCombo { DropDownStyle = ComboBoxStyle.DropDownList,
                                      DrawMode = DrawMode.OwnerDrawFixed,
                                      ItemHeight = 22,
                                      Font = Font(9.5f, false),
                                      ForeColor = Ink,
                                      BackColor = Color.White,
                                      FlatStyle = FlatStyle.Flat,
                                      Height = 30 };
        b.DrawItem += (s, e) =>
        {
            int index = e.Index >= 0 ? e.Index : b.SelectedIndex;
            if (index < 0)
                return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var brush = new SolidBrush(selected ? Tint : Appearance.Paper))
                e.Graphics.FillRectangle(brush, e.Bounds);
            TextRenderer.DrawText(e.Graphics, Convert.ToString(b.Items[index]), b.Font, e.Bounds, Ink,
                                  TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                                      TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if ((e.State & DrawItemState.Focus) != 0)
                e.DrawFocusRectangle();
        };
        b.Items.AddRange(values.Cast<object>().ToArray());
        if (b.Items.Count > 0)
            b.SelectedIndex = 0;
        b.DropDown += (s, e) =>
        {
            int limit = Math.Max(b.Width, Screen.FromControl(b).WorkingArea.Width - 24);
            int width = b.Width;
            foreach (var item in b.Items)
            {
                width = Math.Max(width, TextRenderer.MeasureText(b.GetItemText(item), b.Font).Width +
                                            SystemInformation.VerticalScrollBarWidth + 8);
                if (width >= limit)
                    break;
            }
            b.DropDownWidth = Math.Min(limit, width);
        };
        return b;
    }
    internal static ComboBox DemoAddressLanguage(Repository repository, Action refresh)
    {
        var choice = Combo(new[] { "中文地址", "English address" });
        choice.Name = "demoAddressLanguage";
        choice.AccessibleName = "演示地址语言";
        choice.Width = 150;
        choice.SelectedIndex = repository.Data.Settings.EnglishDemoAddress ? 1 : 0;
        choice.SelectedIndexChanged += (s, e) =>
            Guard(choice.FindForm(),
                  () =>
                  {
                      repository.Change(db => db.Settings.EnglishDemoAddress = choice.SelectedIndex == 1);
                      refresh();
                  });
        return choice;
    }
    public static FlowLayoutPanel Toolbar()
    {
        return new SurfaceFlowPanel { Dock = DockStyle.Top,
                                      Height = 52,
                                      Padding = new Padding(0, 5, 0, 8),
                                      WrapContents = false,
                                      BackColor = Color.Transparent,
                                      AutoScroll = true };
    }
    public static FlowLayoutPanel WrappingToolbar(int height = 52)
    {
        var bar = Toolbar();
        bar.AutoScroll = false;
        bar.WrapContents = true;
        bar.MinimumSize = new Size(0, height);
        bar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        bar.AutoSize = true;
        return bar;
    }
    public static DataGridView Grid()
    {
        var g = new SurfaceGrid { Dock = DockStyle.Fill,
                                  ReadOnly = true,
                                  AllowUserToAddRows = false,
                                  AllowUserToDeleteRows = false,
                                  AllowUserToResizeRows = false,
                                  RowHeadersVisible = false,
                                  SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                                  MultiSelect = true,
                                  AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                                  BackgroundColor = Color.FromArgb(255, 255, 255),
                                  BorderStyle = BorderStyle.None,
                                  CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                                  GridColor = Color.FromArgb(238, 242, 246),
                                  EnableHeadersVisualStyles = false,
                                  ColumnHeadersHeight = 39,
                                  ColumnHeadersHeightSizeMode =
                                      DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                                  Font = Font(9.5f, false) };
        g.ColumnHeadersDefaultCellStyle =
            new DataGridViewCellStyle { BackColor = Color.FromArgb(248, 250, 252), ForeColor = Quiet,
                                        Font = Font(9, true), Padding = new Padding(8, 0, 0, 0),
                                        SelectionBackColor = Color.FromArgb(248, 250, 252) };
        g.DefaultCellStyle =
            new DataGridViewCellStyle { BackColor = Color.FromArgb(255, 255, 255), ForeColor = Ink,
                                        SelectionBackColor = Color.FromArgb(232, 241, 253),
                                        SelectionForeColor = Color.FromArgb(18, 58, 125),
                                        Padding = new Padding(7, 0, 2, 0) };
        Appearance.Apply(g);
        return g;
    }
    public static void Columns(DataGridView g, params string[] names)
    {
        foreach (string name in names)
        {
            int n = g.Columns.Add(name, name);
            g.Columns[n].SortMode = DataGridViewColumnSortMode.Automatic;
        }
        g.Columns[0].Visible = false;
    }
    public static void FitColumns(DataGridView grid, params string[] samples)
    {
        // Configure proportional weights before Fill starts reallocating adjacent columns.
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        grid.RowsDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        var flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        var header = grid.ColumnHeadersDefaultCellStyle;
        using (var drawing = grid.CreateGraphics())
        {
            for (int i = 0; i < samples.Length; i++)
            {
                var column = grid.Columns[i + 1];
                int textWidth =
                    TextRenderer.MeasureText(drawing, samples[i], grid.Font, Size.Empty, flags).Width +
                    grid.DefaultCellStyle.Padding.Horizontal;
                int headerWidth =
                    TextRenderer.MeasureText(drawing, column.HeaderText, header.Font, Size.Empty, flags).Width +
                    header.Padding.Horizontal;
                // Keep headings visible even when the sample values require more room.
                column.MinimumWidth = headerWidth + 9;
                column.FillWeight = Math.Max(textWidth, headerWidth) + 9;
            }
        }
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        // GDI word wrapping does not split long identifiers. Leave the underlying
        // value untouched so sorting, selection and scanning still use the full ID.
        grid.CellFormatting += (sender, e) =>
        {
            var value = e.Value as string;
            if (e.RowIndex < 0 || e.ColumnIndex < 1 || value == null || value.Length < 13 ||
                value.IndexOfAny(new[] { ' ', '\r', '\n' }) >= 0)
                return;
            int room = grid.Columns[e.ColumnIndex].Width - e.CellStyle.Padding.Horizontal - 6;
            if (room < 1 || TextRenderer.MeasureText(value, e.CellStyle.Font, Size.Empty, flags).Width <= room)
                return;
            int cut = value.LastIndexOf('-') + 1;
            if (cut < 4 || cut >= value.Length - 1)
                cut = value.Length / 2;
            e.Value = value.Insert(cut, Environment.NewLine);
            e.FormattingApplied = true;
        };
    }
    public static string Selected(DataGridView g)
    {
        return g.CurrentRow == null ? "" : Convert.ToString(g.CurrentRow.Cells[0].Value);
    }
    public static string[] SelectedIds(DataGridView g)
    {
        return g.SelectedRows.Cast<DataGridViewRow>().Select(r => Convert.ToString(r.Cells[0].Value)).ToArray();
    }
    public static Panel Stack(params Control[] controls)
    {
        var p = new SurfacePanel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        foreach (Control c in controls.Reverse())
        {
            c.Dock = DockStyle.Top;
            p.Controls.Add(c);
        }
        return p;
    }
    public static Label Note(string text)
    {
        var l = Label(text, 8.5f, false);
        l.ForeColor = Quiet;
        l.Height = 42;
        return l;
    }
    public static void Icon(Graphics g, string kind, RectangleF r, Color color)
    {
        var s = g.Save();
        g.TranslateTransform(r.X, r.Y);
        g.ScaleTransform(r.Width / 24, r.Height / 24);
        using (var p = new Pen(color, 1.7f))
        {
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            if (kind == "cards")
            {
                g.DrawRectangle(p, 3, 5, 17, 14);
                g.DrawLine(p, 3, 8, 20, 8);
                g.DrawLine(p, 7, 12, 16, 12);
                g.DrawLine(p, 7, 16, 12, 16);
            }
            else if (kind == "bags")
            {
                g.DrawLines(p, new[] { new PointF(6, 8), new PointF(18, 8), new PointF(21, 20),
                                       new PointF(3, 20), new PointF(6, 8) });
                g.DrawArc(p, 8, 2, 8, 10, 180, 180);
                g.DrawLine(p, 8, 13, 16, 13);
            }
            else if (kind == "track")
            {
                g.DrawEllipse(p, 3, 3, 13, 13);
                g.DrawLine(p, 14, 14, 21, 21);
                g.DrawLine(p, 7, 10, 9, 12);
                g.DrawLine(p, 9, 12, 13, 7);
            }
            else if (kind == "print")
            {
                g.DrawRectangle(p, 6, 2, 12, 6);
                g.DrawRectangle(p, 3, 8, 18, 10);
                g.DrawRectangle(p, 6, 14, 12, 8);
                g.DrawLine(p, 16, 11, 18, 11);
            }
            else if (kind == "cases")
            {
                g.DrawRectangle(p, 5, 3, 14, 19);
                g.DrawLine(p, 9, 8, 15, 8);
                g.DrawLine(p, 9, 12, 15, 12);
                g.DrawLine(p, 9, 16, 13, 16);
            }
            else if (kind == "contacts")
            {
                g.DrawEllipse(p, 8, 3, 8, 8);
                g.DrawArc(p, 4, 12, 16, 15, 180, 180);
            }
            else if (kind == "settings")
            {
                g.DrawEllipse(p, 4, 4, 16, 16);
                g.DrawEllipse(p, 9, 9, 6, 6);
                g.DrawLine(p, 12, 1, 12, 4);
                g.DrawLine(p, 12, 20, 12, 23);
                g.DrawLine(p, 1, 12, 4, 12);
                g.DrawLine(p, 20, 12, 23, 12);
            }
            else if (kind == "window-menu")
            {
                using (var brush = new SolidBrush(color)) for (int x = 5; x <= 17; x += 6)
                    g.FillEllipse(brush, x, 11, 2.6f, 2.6f);
            }
            else if (kind == "window-minimize")
            {
                g.DrawLine(p, 5, 16, 19, 16);
            }
            else if (kind == "window-maximize")
            {
                g.DrawRectangle(p, 5, 5, 14, 14);
            }
            else if (kind == "window-restore")
            {
                g.DrawRectangle(p, 5, 8, 11, 11);
                g.DrawLines(p, new[] { new Point(8, 5), new Point(19, 5), new Point(19, 16) });
            }
            else if (kind == "window-close")
            {
                g.DrawLine(p, 6, 6, 18, 18);
                g.DrawLine(p, 18, 6, 6, 18);
            }
            else
            {
                g.DrawRectangle(p, 3, 3, 7, 7);
                g.DrawRectangle(p, 14, 3, 7, 7);
                g.DrawRectangle(p, 3, 14, 7, 7);
                g.DrawRectangle(p, 14, 14, 7, 7);
            }
        }
        g.Restore(s);
    }
}
public class GlassForm : Form
{
    static readonly Icon ApplicationIcon = Icon.ExtractAssociatedIcon(typeof(GlassForm).Assembly.Location);
    internal float LayoutScale { get; private set; }
    public GlassForm()
    {
        LayoutScale = 1;
        SetStyle(Surface.BufferedStyles, true);
        DoubleBuffered = true;
        Font = Ui.Font(9.5f, false);
        ForeColor = Ui.Ink;
        BackColor = Color.FromArgb(243, 245, 248);
        AutoScaleMode = AutoScaleMode.None;
        Icon = ApplicationIcon;
    }
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if ((m.Msg == 0x1a || m.Msg == 0x31a) && Appearance.Mode == 0 && IsHandleCreated && !IsDisposed)
            BeginInvoke((Action)Appearance.Refresh);
    }
    float SystemScale()
    {
        using (var graphics = CreateGraphics()) return graphics.DpiX / 96f;
    }
    protected override void OnLoad(EventArgs e)
    {
        LayoutScale = SystemScale();
        InputFrame.Install(this);
        Appearance.Apply(this);
        WindowLayout.ApplyCaption(this);
        if (LayoutScale != 1)
        {
            var original = Size;
            MinimumSize = new Size(WindowLayout.Pixels(MinimumSize.Width, LayoutScale),
                                   WindowLayout.Pixels(MinimumSize.Height, LayoutScale));
            Size = new Size(WindowLayout.Pixels(original.Width, LayoutScale),
                            WindowLayout.Pixels(original.Height, LayoutScale));
            WindowLayout.Scale(this, LayoutScale, true);
            CenterToScreen();
        }
        if (WindowState == FormWindowState.Normal)
            FitWorkingArea();
        base.OnLoad(e);
    }
    void FitWorkingArea()
    {
        var area = Screen.FromControl(Owner ?? this).WorkingArea;
        MinimumSize =
            new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
        var bounds = Bounds;
        bounds.Width = Math.Min(bounds.Width, area.Width);
        bounds.Height = Math.Min(bounds.Height, area.Height);
        bounds.X = Math.Max(area.Left, Math.Min(bounds.X, area.Right - bounds.Width));
        bounds.Y = Math.Max(area.Top, Math.Min(bounds.Y, area.Bottom - bounds.Height));
        if (bounds != Bounds)
            Bounds = bounds;
    }
}
public static class UiSnapshot
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr window);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    public static void Save(Form form, string destination)
    {
        form.Activate();
        SetForegroundWindow(form.Handle);
        form.Refresh();
        Application.DoEvents();
        System.Threading.Thread.Sleep(180);
        Application.DoEvents();
        if (GetForegroundWindow() == form.Handle)
        {
            Point origin = form.PointToScreen(Point.Empty);
            using (var image = new Bitmap(form.ClientSize.Width, form.ClientSize.Height,
                                          System.Drawing.Imaging.PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(image))
                    g.CopyFromScreen(origin.X, origin.Y, 0, 0, image.Size);
                image.Save(destination);
            }
            return;
        }
        using (var image =
                   new Bitmap(form.Width, form.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
        {
            bool native;
            using (var g = Graphics.FromImage(image))
            {
                g.Clear(Color.FromArgb(243, 245, 248));
                IntPtr dc = g.GetHdc();
                try
                {
                    native = PrintWindow(form.Handle, dc, 2);
                }
                finally
                {
                    g.ReleaseHdc(dc);
                }
            }
            if (!native)
                form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size));
            image.Save(destination);
        }
    }
}
internal static class Surface
{
    internal const ControlStyles BufferedStyles = ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                                                  ControlStyles.OptimizedDoubleBuffer |
                                                  ControlStyles.ResizeRedraw;
    internal static void PaintBehind(Control child, PaintEventArgs e)
    {
        Paint(e.Graphics, e.ClipRectangle, child.Parent, child.Location, child.BackColor);
    }
    static void Paint(Graphics g, Rectangle clip, Control parent, Point offset, Color fallback)
    {
        if (parent == null)
        {
            using (var b = new SolidBrush(fallback.A == 255 ? fallback : Appearance.Canvas))
                g.FillRectangle(b, clip);
            return;
        }

        var panel = parent as GlassPanel;
        if (panel != null)
        {
            using (var brush = new SolidBrush(panel.Fill)) g.FillRectangle(brush, clip);
            return;
        }
        if (parent.BackColor.A == 255)
        {
            using (var b = new SolidBrush(parent.BackColor)) g.FillRectangle(b, clip);
            return;
        }
        Paint(g, clip, parent.Parent, new Point(offset.X + parent.Left, offset.Y + parent.Top), fallback);
    }
}
public class SurfacePanel : Panel
{
    public SurfacePanel()
    {
        SetStyle(Surface.BufferedStyles | ControlStyles.SupportsTransparentBackColor, true);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Surface.PaintBehind(this, e);
    }
}
public class SurfaceFlowPanel : FlowLayoutPanel
{
    public SurfaceFlowPanel()
    {
        SetStyle(Surface.BufferedStyles | ControlStyles.SupportsTransparentBackColor, true);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Surface.PaintBehind(this, e);
    }
}
public class SurfaceTablePanel : TableLayoutPanel
{
    public SurfaceTablePanel()
    {
        SetStyle(Surface.BufferedStyles | ControlStyles.SupportsTransparentBackColor, true);
    }
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
    {
        float[] widths = ColumnStyles.Cast<ColumnStyle>().Select(style => style.Width).ToArray();
        float[] heights = RowStyles.Cast<RowStyle>().Select(style => style.Height).ToArray();
        base.ScaleControl(factor, specified);
        for (int i = 0; i < widths.Length; i++)
            if (ColumnStyles[i].SizeType == SizeType.Absolute)
                ColumnStyles[i].Width = widths[i] * factor.Width;
        for (int i = 0; i < heights.Length; i++)
            if (RowStyles[i].SizeType == SizeType.Absolute)
                RowStyles[i].Height = heights[i] * factor.Height;
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Surface.PaintBehind(this, e);
    }
}
public class GlassLabel : Label
{
    internal bool HideWhenClipped { get; set; }
    public GlassLabel()
    {
        SetStyle(Surface.BufferedStyles, true);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (BackColor.A == 255)
        {
            using (var b = new SolidBrush(BackColor)) e.Graphics.FillRectangle(b, e.ClipRectangle);
        }
        else
            Surface.PaintBehind(this, e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (HideWhenClipped)
        {
            var boundsOnScreen = RectangleToScreen(ClientRectangle);
            for (var parent = Parent; parent != null; parent = parent.Parent)
            {
                var viewport = parent as ScrollableControl;
                if (viewport == null || !viewport.AutoScroll)
                    continue;
                var visible = viewport.RectangleToScreen(viewport.ClientRectangle);
                if (boundsOnScreen.Top < visible.Top || boundsOnScreen.Bottom > visible.Bottom)
                    return;
            }
        }
        var bounds =
            new RectangleF(Padding.Left, Padding.Top, Math.Max(1, ClientSize.Width - Padding.Horizontal),
                           Math.Max(1, ClientSize.Height - Padding.Vertical));
        using (var format = new StringFormat {
            Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.LineLimit
        }) using (var brush = new SolidBrush(ForeColor))
        {
            format.Alignment =
                TextAlign == ContentAlignment.TopCenter || TextAlign == ContentAlignment.MiddleCenter ||
                        TextAlign == ContentAlignment.BottomCenter
                    ? StringAlignment.Center
                : TextAlign == ContentAlignment.TopRight || TextAlign == ContentAlignment.MiddleRight ||
                        TextAlign == ContentAlignment.BottomRight
                    ? StringAlignment.Far
                    : StringAlignment.Near;
            format.LineAlignment =
                TextAlign == ContentAlignment.MiddleLeft || TextAlign == ContentAlignment.MiddleCenter ||
                        TextAlign == ContentAlignment.MiddleRight
                    ? StringAlignment.Center
                : TextAlign == ContentAlignment.BottomLeft || TextAlign == ContentAlignment.BottomCenter ||
                        TextAlign == ContentAlignment.BottomRight
                    ? StringAlignment.Far
                    : StringAlignment.Near;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            e.Graphics.DrawString(Text, Font, brush, bounds, format);
        }
    }
}
public class GlassPanel : SurfacePanel
{
    public int Radius = 9;
    public Color Fill = Color.White;
    public GlassPanel()
    {
        Padding = new Padding(18);
        BackColor = Color.Transparent;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 3 || Height < 3)
            return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = Ui.Round(new RectangleF(.5f, .5f, Width - 1, Height - 1), Radius)) using (
            var brush = new SolidBrush(Fill)) using (var pen = new Pen(Appearance.Pick(0xdde3ec, 0x344152)))
        {
            e.Graphics.FillPath(brush, path);
            e.Graphics.DrawPath(pen, path);
        }
        base.OnPaint(e);
    }
}
public class GlassButton : Button
{
    public bool Primary;
    bool selected, pressed;
    public bool Selected
    {
        get {
            return selected;
        }
        set {
            if (selected == value)
                return;
            selected = value;
            if (!selected)
                keyboardFocus = false;
            Invalidate();
        }
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        keyboardFocus = false;
        pressed = e.Button == MouseButtons.Left;
        Invalidate();
        base.OnMouseDown(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        pressed = false;
        Invalidate();
        base.OnMouseCaptureChanged(e);
    }
    public string IconKind = "";
    private bool hover;
    bool keyboardFocus;
    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        keyboardFocus = MouseButtons == MouseButtons.None && ShowFocusCues;
        Invalidate();
    }
    public GlassButton()
    {
        SetStyle(Surface.BufferedStyles | ControlStyles.SupportsTransparentBackColor | ControlStyles.Opaque,
                 true);
        BackColor = Color.Transparent;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Font = Ui.Font(9.5f, false);
        TabStop = true;
    }
    protected override void OnMouseEnter(EventArgs e)
    {
        hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Surface.PaintBehind(this, e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(.5f, .5f, Width - 1, Height - 1);
        if (r.Width <= 0 || r.Height <= 0)
            return;
        float scale = Font.Size / (9.5f * 96 / 72);
        bool primary = Primary && Enabled;
        bool nav = IconKind.Length > 0;
        Color fill = Appearance.Paper;
        if (nav)
            fill = Selected ? Appearance.Pick(0xe0ecff, 0x243e60)
                   : hover  ? Appearance.Pick(0xe2e8f0, 0x2a3546)
                            : Color.Transparent;
        else if (primary)
            fill = pressed ? Color.FromArgb(18, 58, 125)
                   : hover ? Appearance.Pick(0x174799, 0x2455a3)
                           : Appearance.Pick(0x1d56b8, 0x2965be);
        else if (hover)
            fill = Appearance.Pick(0xf1f5f9, 0x2b384b);
        using (var path = Ui.Round(r, 6 * scale)) using (var brush = new SolidBrush(fill))
        {
            e.Graphics.FillPath(brush, path);
            if (!nav && !primary)
                using (var pen = new Pen(Appearance.Border)) e.Graphics.DrawPath(pen, path);
        }
        if (Selected)
            using (var bar = new SolidBrush(Ui.Blue)) e.Graphics.FillRectangle(bar, 0, 7, 3, Height - 14);
        var color = Enabled ? (primary ? Color.White : Selected ? Ui.Blue : Ui.Ink) : Ui.Quiet;
        int inset = WindowLayout.Pixels(9, scale),
            left = IconKind.Length > 0 ? WindowLayout.Pixels(46, scale) : inset;
        float iconSize = 21 * scale;
        if (IconKind.Length > 0)
            Ui.Icon(e.Graphics, IconKind,
                    new RectangleF(Text.Length == 0 ? (Width - iconSize) / 2 : 15 * scale,
                                   (Height - iconSize) / 2, iconSize, iconSize),
                    color);
        using (var labelFont = new Font(Font, Selected ? FontStyle.Bold : FontStyle.Regular))
            TextRenderer.DrawText(
                e.Graphics, Text, labelFont,
                new Rectangle(left, 0, Math.Max(0, Width - left - inset), Height - 3), color,
                (IconKind.Length > 0 ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter) |
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix |
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                    TextFormatFlags.PreserveGraphicsClipping |
                    TextFormatFlags.PreserveGraphicsTranslateTransform);
        if (Focused && ShowFocusCues && (!nav || keyboardFocus))
            using (var pen = new Pen(primary ? Color.White : nav ? Color.FromArgb(152, 181, 218) : Ui.Blue, 1))
            {
                pen.DashStyle = nav ? DashStyle.Solid : DashStyle.Dot;
                using (var p = Ui.Round(new RectangleF(5, 5, Width - 11, Height - 12), 4))
                    e.Graphics.DrawPath(pen, p);
            }
    }
}
public class Field
{
    public string Section;
    public Field Group(string title)
    {
        Section = title;
        return this;
    }
    public string Key, Label, Value;
    public string[] Columns;
    public Field Table(IEnumerable<string> columns)
    {
        Columns = columns.ToArray();
        return Multi();
    }
    public string[] Options;
    public bool Multiline;
    public Field(string key, string label, string value)
    {
        Key = key;
        Label = label;
        Value = value ?? "";
    }
    public Field Choices(params string[] options)
    {
        Options = options;
        return this;
    }
    public Field Multi()
    {
        Multiline = true;
        return this;
    }
}
public class RecordDialog : GlassForm
{
    private Dictionary<string, Control> fields = new Dictionary<string, Control>();
    public string Value(string key)
    {
        var grid = fields[key] as DataGridView;
        if (grid == null)
            return fields[key].Text.Trim();
        if (!grid.EndEdit())
            throw new InvalidOperationException("请先完成当前单元格的编辑。");
        var rows = new List<string>();
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.IsNewRow)
                continue;
            var cells =
                row.Cells.Cast<DataGridViewCell>().Select(c => Convert.ToString(c.Value).Trim()).ToArray();
            if (cells.Any(t => t.IndexOfAny(new[] { '|', '\t', '\r', '\n' }) >= 0))
                throw new InvalidOperationException("明细单元格不能包含竖线、制表符或换行。");
            if (cells.Any(t => t.Length > 0))
                rows.Add(String.Join("|", cells));
        }
        return String.Join("\r\n", rows);
    }
    public RecordDialog(string title, string description, IEnumerable<Field> specifications,
                        Action<RecordDialog> save, IEnumerable<Contact> contacts = null)
    {
        Text = title;
        Width = 780;
        Height = 760;
        MinimumSize = new Size(650, 520);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        var head = new SurfacePanel { Dock = DockStyle.Top, Height = description.Length > 0 ? 94 : 66,
                                      Padding = new Padding(22, 15, 22, 0), BackColor = Color.Transparent };
        var h = Ui.Label(title, 18, true);
        h.Dock = DockStyle.Top;
        h.Height = 40;
        head.Controls.Add(h);
        if (description.Length > 0)
        {
            var d = Ui.Note(description);
            d.Dock = DockStyle.Bottom;
            head.Controls.Add(d);
        }
        Controls.Add(head);
        var footer =
            new SurfaceFlowPanel { Dock = DockStyle.Bottom, Height = 70,
                                   FlowDirection = FlowDirection.RightToLeft,
                                   Padding = new Padding(22, 14, 22, 14), BackColor = Color.Transparent };
        var commit = Ui.Button("保存",
                               () =>
                               {
                                   save(this);
                                   DialogResult = DialogResult.OK;
                                   Close();
                               },
                               true);
        var cancel = Ui.Button("取消",
                               () =>
                               {
                                   DialogResult = DialogResult.Cancel;
                                   Close();
                               },
                               false);
        footer.Controls.Add(commit);
        footer.Controls.Add(cancel);
        Controls.Add(footer);
        AcceptButton = commit;
        CancelButton = cancel;
        var scroll = new SurfacePanel { Dock = DockStyle.Fill, AutoScroll = true,
                                        Padding = new Padding(22, 0, 22, 10), BackColor = Color.Transparent };
        var table = new SurfaceTablePanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2,
                                            BackColor = Color.Transparent, Padding = new Padding(0, 0, 8, 0) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        table.LocationChanged += (s, e) => table.Invalidate(true);
        int row = 0, col = 0;
        foreach (Field spec in specifications)
        {
            if (spec.Section != null)
            {
                if (col != 0)
                {
                    row++;
                    col = 0;
                }
                var heading = Ui.Label(spec.Section, 12, true);
                heading.Height = 38;
                heading.Dock = DockStyle.Top;
                table.Controls.Add(heading, 0, row++);
                table.SetColumnSpan(heading, 2);
            }
            if (spec.Multiline && col != 0)
            {
                row++;
                col = 0;
            }
            var group = new SurfacePanel { Dock = DockStyle.Fill, Height = spec.Multiline ? 112 : 68,
                                           Margin = new Padding(0, 0, 14, 5), BackColor = Color.Transparent };
            var label = (GlassLabel)Ui.Label(spec.Label, 9, true);
            label.Dock = DockStyle.Top;
            label.Height = 25;
            label.HideWhenClipped = true;
            Control input;
            if (spec.Columns != null)
            {
                var grid = Ui.Grid();
                grid.ReadOnly = false;
                grid.AllowUserToAddRows = true;
                grid.AllowUserToDeleteRows = true;
                grid.RowHeadersVisible = true;
                grid.RowHeadersWidth = 34;
                grid.MultiSelect = false;
                grid.SelectionMode = DataGridViewSelectionMode.RowHeaderSelect;
                grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
                foreach (string column in spec.Columns)
                {
                    int index = grid.Columns.Add("col" + grid.Columns.Count, column);
                    grid.Columns[index].MinimumWidth =
                        Math.Max(112, TextRenderer.MeasureText(column, grid.Font).Width + 30);
                    grid.Columns[index].SortMode = DataGridViewColumnSortMode.NotSortable;
                }
                foreach (var values in UpuForms.ParseRows(spec.Value, spec.Columns.Length))
                    grid.Rows.Add(values);
                group.Height = 265;
                grid.Height = 228;
                input = grid;
            }
            else if (spec.Options != null)
            {
                var combo = Ui.Combo(spec.Options);
                if (!spec.Options.Contains(spec.Value) && spec.Value.Length > 0)
                    combo.Items.Add(spec.Value);
                combo.SelectedItem = spec.Value;
                if (combo.SelectedIndex < 0 && combo.Items.Count > 0)
                    combo.SelectedIndex = 0;
                input = combo;
            }
            else
            {
                var text = Ui.Input(spec.Value);
                text.Multiline = spec.Multiline;
                text.Height = spec.Multiline ? 78 : 29;
                if (spec.Multiline)
                    text.ScrollBars = ScrollBars.Vertical;
                input = text;
            }
            input.Name = spec.Key;
            input.AccessibleName = spec.Label;
            input.Dock = DockStyle.Top;
            fields[spec.Key] = input;
            if (contacts != null && (spec.Key == "to" || spec.Key == "from"))
            {
                var editor = input;
                string addressKey = spec.Key == "to" ? "address" : "sender";
                var matches = new List<Contact>();
                var suggest = Ui.Button("带入名址",
                                        () =>
                                        {},
                                        false);
                suggest.Name = spec.Key + "Suggest";
                suggest.Dock = DockStyle.Bottom;
                suggest.Visible = false;
                suggest.Height = 34;
                int normal = group.Height;
                bool choosing = false;
                Action<Contact> fill = contact =>
                {
                    choosing = true;
                    if (fields.ContainsKey(addressKey) && fields[addressKey].Text.Trim().Length > 0 &&
                        fields[addressKey].Text != contact.Address &&
                        MessageBox.Show(this, "使用所选台站的名址替换已填写的内容？", "确认更新名址",
                                        MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                                        MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    {
                        choosing = false;
                        return;
                    }
                    editor.Text = contact.Callsign;
                    if (fields.ContainsKey(addressKey))
                        fields[addressKey].Text = contact.Address;
                    if (fields.ContainsKey("country") && addressKey == "address" && contact.Country.Length > 0)
                        fields["country"].Text = contact.Country;
                    suggest.Visible = false;
                    group.Height = normal;
                    choosing = false;
                };
                editor.TextChanged += (s, e) =>
                {
                    if (choosing)
                        return;
                    string term = editor.Text.Trim();
                    matches = contacts
                                  .Where(c => term.Length > 0 &&
                                              c.Callsign.StartsWith(term, StringComparison.OrdinalIgnoreCase))
                                  .OrderBy(c => c.Callsign.Length)
                                  .ToList();
                    bool show = matches.Count > 0;
                    if (!suggest.Visible)
                        normal = group.Height;
                    group.Height = normal + (show ? suggest.Height + 4 : 0);
                    suggest.Visible = show;
                    if (show)
                        suggest.Text = matches.Count == 1 ? (fields.ContainsKey(addressKey) ? "带入名址  ·  "
                                                                                            : "带入呼号  ·  ") +
                                                                matches[0].Callsign + "  " + matches[0].Name
                                                          : "选择匹配台站（" + matches.Count + "）";
                };
                suggest.Click += (s, e) =>
                {
                    if (matches.Count == 1)
                        fill(matches[0]);
                    else
                    {
                        var menu = new ContextMenuStrip();
                        foreach (var candidate in matches)
                        {
                            var selected = candidate;
                            menu.Items.Add(candidate.Callsign + "  " + candidate.Name + "  " +
                                               candidate.Address,
                                           null, (x, y) => fill(selected));
                        }
                        menu.Closed += (x, y) => menu.Dispose();
                        menu.Show(suggest, 0, suggest.Height);
                    }
                };
                group.Controls.Add(suggest);
            }
            group.Controls.Add(input);
            group.Controls.Add(label);
            table.Controls.Add(group, col, row);
            if (spec.Multiline)
            {
                table.SetColumnSpan(group, 2);
                row++;
                col = 0;
            }
            else
            {
                col++;
                if (col == 2)
                {
                    row++;
                    col = 0;
                }
            }
        }
        scroll.Controls.Add(table);
        Controls.Add(scroll);
        scroll.BringToFront();
        Shown += (s, e) =>
        {
            var first = fields.Values.FirstOrDefault();
            if (first != null)
                first.Focus();
        };
    }
}
public class Timeline : ScrollableControl
{
    List<AuditEntry> events = new List<AuditEntry>();
    public List<AuditEntry> AuditEvents
    {
        get {
            return events;
        }
        set {
            events = value;
            AutoScrollPosition = Point.Empty;
            MeasureHistory();
            Invalidate();
        }
    }
    public Timeline()
    {
        AutoScroll = true;
        SetStyle(Surface.BufferedStyles | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }
    readonly List<int> heights = new List<int>();
    bool measuring;

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        MeasureHistory();
    }

    void MeasureHistory()
    {
        if (measuring || events == null || Width < 1)
            return;
        measuring = true;
        try
        {
            var form = FindForm() as GlassForm;
            float scale = form == null ? 1 : form.LayoutScale;
            int width = Math.Max(20, (int)((Width - SystemInformation.VerticalScrollBarWidth) / scale) - 30);
            heights.Clear();
            int total = 6;
            using (var graphics = CreateGraphics()) using (var font = Ui.Font(8.5f, false))
            {
                foreach (var entry in events)
                {
                    int height =
                        54 + (int)Math.Ceiling(graphics.MeasureString(entry.Details ?? "", font, width).Height);
                    heights.Add(height);
                    total += height;
                }
            }
            AutoScrollMinSize = new Size(0, (int)Math.Ceiling(total * scale));
        }
        finally
        {
            measuring = false;
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Surface.PaintBehind(this, e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var form = FindForm() as GlassForm;
        float scale = form == null ? 1 : form.LayoutScale;
        float width = ClientSize.Width / scale - 30;
        if (width <= 0)
            return;
        var saved = e.Graphics.Save();
        e.Graphics.TranslateTransform(0, AutoScrollPosition.Y);
        e.Graphics.ScaleTransform(scale, scale);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int y = 6;
        using (var line = new Pen(Appearance.Border)) using (var dot = new SolidBrush(Ui.Blue)) using (
            var ink = new SolidBrush(
                Ui.Ink)) using (var muted =
                                    new SolidBrush(
                                        Ui.Quiet)) using (var heading =
                                                              Ui.Font(9.5f, true)) using (var body =
                                                                                              Ui.Font(8.5f,
                                                                                                      false))
        {
            for (int i = 0; i < heights.Count; i++)
            {
                int height = heights[i];
                var entry = events[i];
                if ((y + height) * scale + AutoScrollPosition.Y >= 0 &&
                    y * scale + AutoScrollPosition.Y < ClientSize.Height)
                {
                    e.Graphics.DrawLine(line, 9, y + 5, 9, y + height - 6);
                    e.Graphics.FillEllipse(dot, 5, y + 4, 8, 8);
                    e.Graphics.DrawString(entry.Action, heading, ink, new RectangleF(25, y, width, 22));
                    e.Graphics.DrawString(Clock.Display(entry.TimeUtc), body, muted,
                                          new RectangleF(25, y + 22, width, 19));
                    e.Graphics.DrawString(entry.Details, body, muted,
                                          new RectangleF(25, y + 41, width, height - 44));
                }
                y += height;
            }
        }
        e.Graphics.Restore(saved);
    }
}
}
