using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
namespace QslPost
{
internal sealed class InputFrame : Panel
{
    readonly Control editor;
    readonly bool multiline;
    Rectangle lastClip;
    InputFrame(Control input)
    {
        editor = input;
        SetStyle(Surface.BufferedStyles | ControlStyles.SupportsTransparentBackColor, true);
        DoubleBuffered = true;
        BackColor = Color.Transparent;
        TabStop = false;
        TabIndex = input.TabIndex;
        Anchor = input.Anchor;
        Dock = input.Dock;
        Margin = input.Margin;
        Bounds = input.Bounds;
        var box = input as TextBox;
        if (box != null)
        {
            multiline = box.Multiline;
            box.BorderStyle = BorderStyle.None;
        }
        var number = input as NumericUpDown;
        if (number != null)
            number.BorderStyle = BorderStyle.None;
        Height = multiline ? Math.Max(38, Height) : 36;
        input.Dock = DockStyle.None;
        input.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        input.Margin = Padding.Empty;
        input.BackColor = Color.White;
        input.Enter += (s, e) => Invalidate();
        input.Leave += (s, e) => Invalidate();
        input.FontChanged += (s, e) => PerformLayout();
        Controls.Add(input);
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (editor == null || editor.Parent != this)
            return;
        int pad = Math.Max(6, (int)Math.Round(7 * editor.Font.Size / 12.67));
        int h = multiline ? Math.Max(1, Height - 2 * pad) : editor.Height;
        var combo = editor as ComboBox;
        if (combo != null)
            h = combo.Height;
        editor.SetBounds(pad, (Height - h) / 2, Math.Max(1, Width - 2 * pad), h);
        if (combo != null)
        {
            var clip = new Rectangle(2, 2, Math.Max(1, combo.Width - 4), Math.Max(1, combo.Height - 4));
            if (combo.Region == null || !clip.Equals(lastClip))
            {
                combo.Region = new Region(clip);
                lastClip = clip;
            }
        }
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Surface.PaintBehind(this, e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 3 || Height < 3)
            return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = Ui.Round(new RectangleF(.5f, .5f, Width - 1, Height - 1), 6)) using (
            var pen = new Pen(ContainsFocus ? Ui.Blue : Appearance.Border))
        {
            using (var fill = new SolidBrush(Appearance.Paper)) e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(pen, path);
        }
    }
    internal static void Install(Control parent)
    {
        if (parent is InputFrame || parent is DataGridView)
            return;
        parent.SuspendLayout();
        try
        {
            foreach (Control input in parent.Controls.Cast<Control>().ToArray())
            {
                if (!(input is TextBox || input is ComboBox || input is NumericUpDown))
                {
                    if (input.HasChildren)
                        Install(input);
                    continue;
                }
                if (input.Name == "manualText")
                    continue;
                int index = parent.Controls.GetChildIndex(input);
                var table = parent as TableLayoutPanel;
                var cell = table == null ? new TableLayoutPanelCellPosition() : table.GetCellPosition(input);
                int span = table == null ? 1 : table.GetColumnSpan(input);
                var frame = new InputFrame(input);
                if (table == null)
                    parent.Controls.Add(frame);
                else
                {
                    table.Controls.Add(frame, cell.Column, cell.Row);
                    table.SetColumnSpan(frame, span);
                }
                parent.Controls.SetChildIndex(frame, index);
                if (input.Name == "manualAddressLanguage")
                    frame.Visible = false;
            }
        }
        finally
        {
            parent.ResumeLayout(true);
        }
    }
}
}