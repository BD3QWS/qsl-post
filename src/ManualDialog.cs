using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Serialization;

namespace QslPost
{
public sealed class ManualDialog : GlassForm
{
    readonly List<string> chapters = new List<string>();
    readonly TextBox article;
    readonly ListBox contents;
    readonly ComboBox language;
    readonly Contact example;
    int exampleIndex = -1;

    public ManualDialog()
    {
        Text = "使用手册 · QSL 邮务台 2.0.1";
        Size = new Size(1160, 810);
        MinimumSize = new Size(850, 650);
        Padding = new Padding(22, 22, 22, 22);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;

        var body = new SurfaceTablePanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
                                           BackColor = Color.Transparent };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 324));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(body);
        body.BringToFront();

        var directory = new GlassPanel { Dock = DockStyle.Fill, Padding = new Padding(10, 12, 10, 12),
                                         Margin = new Padding(0) };
        contents =
            new ListBox { Name = "manualChapter",    AccessibleName = "手册目录",        Dock = DockStyle.Fill,
                          Font = Ui.Font(15, false), BorderStyle = BorderStyle.None,     IntegralHeight = false,
                          BackColor = Color.White,   DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 44 };
        contents.DrawItem += DrawChapter;
        directory.Controls.Add(contents);
        body.Controls.Add(directory, 0, 0);
        var reading = new GlassPanel { Dock = DockStyle.Fill, Padding = new Padding(20),
                                       Margin = new Padding(16, 0, 0, 0) };
        body.Controls.Add(reading, 1, 0);

        language = Ui.Combo(new[] { "中文地址", "English address" });
        language.Name = "manualAddressLanguage";
        language.AccessibleName = "示例地址语言";
        language.Dock = DockStyle.Top;
        language.Visible = false;
        reading.Controls.Add(language);
        article = new TextBox { Name = "manualText",
                                AccessibleName = "手册正文",
                                Dock = DockStyle.Fill,
                                ReadOnly = true,
                                BorderStyle = BorderStyle.None,
                                Multiline = true,
                                ScrollBars = ScrollBars.Vertical,
                                WordWrap = true,
                                Font = Ui.Font(13, false),
                                ForeColor = Ui.Ink,
                                BackColor = Color.White };
        reading.Controls.Add(article);
        article.BringToFront();

        var assembly = typeof(ManualDialog).Assembly;
        using (var input = assembly.GetManifestResourceStream("QslPost.UserGuide.txt")) using (
            var reader = new StreamReader(input))
        {
            var text = reader.ReadToEnd();
            var headings = Regex.Matches(text, @"^(?:[一二三四五六七八九十]+、[^\r\n]+|官方参考)\r?$",
                                         RegexOptions.Multiline);
            for (int i = 0; i < headings.Count; i++)
            {
                var start = headings[i];
                int end = i + 1 == headings.Count ? text.Length : headings[i + 1].Index;
                contents.Items.Add(start.Value.Trim());
                chapters.Add(text.Substring(start.Index, end - start.Index).Trim());
            }
        }
        using (var input = assembly.GetManifestResourceStream("QslPost.ManualExample.xml"))
        {
            if (input != null)
            {
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
                                                       XmlResolver = null, MaxCharactersInDocument = 16384 };
                using (var reader = XmlReader.Create(input, settings)) example =
                    (Contact) new XmlSerializer(typeof(Contact)).Deserialize(reader);
                exampleIndex = contents.Items.Count;
                contents.Items.Add("名址填写示例");
            }
        }

        contents.SelectedIndexChanged += (s, e) => ShowChapter();
        language.SelectedIndexChanged += (s, e) => ShowChapter();
        contents.SelectedIndex = 0;
        ActiveControl = contents;
    }

    void DrawChapter(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0)
            return;
        using (var background = new SolidBrush(contents.BackColor))
            e.Graphics.FillRectangle(background, e.Bounds);
        if (e.Bounds.Bottom > contents.ClientSize.Height)
            return;

        bool selected = (e.State & DrawItemState.Selected) != 0;
        var selection = Rectangle.Inflate(e.Bounds, -WindowLayout.Pixels(4, LayoutScale),
                                          -WindowLayout.Pixels(3, LayoutScale));
        if (selected)
        {
            var state = e.Graphics.Save();
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var pill = Ui.Round(selection, 6 * LayoutScale)) using (
                var fill = new SolidBrush(Ui.Tint)) using (var edge = new Pen(Color.FromArgb(115, 151, 194)))
            {
                e.Graphics.FillPath(fill, pill);
                if ((e.State & DrawItemState.Focus) != 0)
                    e.Graphics.DrawPath(edge, pill);
            }
            e.Graphics.Restore(state);
        }
        TextRenderer.DrawText(e.Graphics, Convert.ToString(contents.Items[e.Index]), contents.Font,
                              Rectangle.Inflate(e.Bounds, -WindowLayout.Pixels(14, LayoutScale), 0),
                              selected ? Ui.Blue : Ui.Ink,
                              TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                  TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    void ShowChapter()
    {
        int selected = contents.SelectedIndex;
        if (selected < 0)
            return;
        if (language.Parent is InputFrame)
            language.Parent.Visible = selected == exampleIndex;
        language.Visible = selected == exampleIndex;
        string text;
        if (selected == exampleIndex)
        {
            bool english = language.SelectedIndex == 1;
            text = "名址填写示例 · 收件地址一\r\n\r\n" +
                   "在「台站名址」点「新增台站」，按下方各项填写。实际登记时请使用对方提供的资料。\r\n\r\n" +
                   "呼号  " + example.Callsign + "\r\n" + "收件人  " +
                   (english ? example.EnglishName : example.Name) + "\r\n" + "地址  " +
                   (english ? example.EnglishAddress : example.Address) + "\r\n" + "邮编  " +
                   example.PostalCode + "\r\n" + "电话  " + example.Phone + "\r\n" + "电子邮件  " +
                   example.Email + "\r\n\r\n" +
                   "要把实际资料印在单据上，请在打印工作室选择记录，或单击「填写单据」录入相应栏目。";
        }
        else
            text = Regex.Replace(chapters[selected], @"(?:\r?\n)+", "\r\n\r\n");
        if (article.Text == text)
            return;
        article.Text = text;
        article.Select(0, 0);
        article.ScrollToCaret();
    }
}

internal sealed class StartupGuide : GlassForm
{
    public StartupGuide(Repository repo, StorageLocations locations)
    {
        Text = "首次使用 · QSL 邮务台";
        ClientSize = new Size(620, 526);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        Padding = new Padding(22);
        var title = Ui.Label("1 / 2    登记本台资料", 18, true);
        title.Dock = DockStyle.Top;
        title.Height = 60;
        var footer =
            new SurfaceFlowPanel { Dock = DockStyle.Bottom, Height = 58, Padding = new Padding(0, 16, 0, 0),
                                   FlowDirection = FlowDirection.RightToLeft };
        var first = new GlassPanel { Dock = DockStyle.Fill, AutoScroll = true };
        var second = new GlassPanel { Dock = DockStyle.Fill, Visible = false, AutoScroll = true };
        Controls.Add(first);
        Controls.Add(second);
        Controls.Add(title);
        Controls.Add(footer);
        var profile = Ui.Combo(new[] { "", "个人台站", "协会 / 卡片局" });
        var call = Ui.Input("");
        var name = Ui.Input("");
        var code = Ui.Input("");
        Add(first, "内部节点代码（6 位英文字母）", "origin", code);
        Add(first, "台站或卡片局名称", "org", name);
        Add(first, "本台呼号", "call", call);
        Add(first, "使用方式", "profile", profile);
        var folder = Ui.Input(locations.DataDirectory);
        folder.ReadOnly = !locations.CanPersist;
        folder.Multiline = true;
        folder.Height = 78;
        folder.ScrollBars = ScrollBars.Vertical;
        Shown += (s, e) => profile.Focus();
        var browse = Ui.Button(
            "选择目录",
            () =>
            {
                using (var picker = new FolderBrowserDialog { SelectedPath = folder.Text,
                                                              Description = "选择空文件夹存放台账和备份" })
                {
                    if (picker.ShowDialog(this) == DialogResult.OK)
                        folder.Text = picker.SelectedPath;
                }
            },
            false);
        browse.Enabled = locations.CanPersist;
        browse.Dock = DockStyle.Top;
        var note = Ui.Label("台账、自动备份和打印偏好将保存在此目录。\r\n请使用默认位置或选择空文件夹。以后可" +
                            "在「设置与备份」中更改。",
                            9.5f, false);
        if (!locations.CanPersist)
            note.Text = "当前资料目录由独立启动参数指定。";
        note.Padding = new Padding(0, 20, 0, 0);
        note.Height = 120;
        note.Dock = DockStyle.Top;
        second.Controls.Add(note);
        second.Controls.Add(browse);
        Add(second, "资料目录", "dataDirectory", folder);
        Action<bool> page = next =>
        {
            first.Visible = !next;
            second.Visible = next;
            title.Text = next ? "2 / 2    确认资料目录" : "1 / 2    登记本台资料";
        };
        var back = Ui.Button("上一步", () => page(false), false);
        back.Visible = false;
        var advance = Ui.Button(
            "下一步",
            () =>
            {
                if (first.Visible)
                {
                    if (profile.Text == "" || String.IsNullOrWhiteSpace(name.Text) ||
                        String.IsNullOrWhiteSpace(call.Text) || call.Text.Trim().Length > 40)
                        throw new InvalidOperationException("请选择使用方式，填写台站名称和本台呼号。");
                    Identifiers.Dispatch(code.Text.Trim(), "QSLBBB", "航空", DateTime.Now, 1);
                    page(true);
                    folder.Focus();
                    folder.Select(0, 0);
                    return;
                }
                string destination = folder.Text.Trim();
                if (!Path.IsPathRooted(destination))
                    throw new InvalidOperationException("请选择完整的资料目录路径。");
                if (!String.Equals(destination, locations.DataDirectory, StringComparison.OrdinalIgnoreCase) &&
                    !WorkDialog.Run(this, "正在设置资料目录",
                                    report =>
                                        locations.Change(repo, destination, locations.CacheDirectory, report)))
                    return;
                repo.Change(db =>
                            {
                                var settings = db.Settings;
                                settings.Profile = profile.Text;
                                settings.Organization = name.Text.Trim();
                                settings.Callsign = call.Text.Trim().ToUpperInvariant();
                                settings.OriginCode = code.Text.Trim().ToUpperInvariant();
                                settings.Initialized = true;
                                Repository.Log(db, "保存台站设置", "设置",
                                               settings.Organization + " / " + settings.Profile, null);
                            });
                DialogResult = DialogResult.OK;
            },
            true);
        second.VisibleChanged += (s, e) =>
        {
            back.Visible = second.Visible;
            advance.Text = second.Visible ? "完成" : "下一步";
        };
        var skip = Ui.Button("跳过", () => DialogResult = DialogResult.Cancel, false);
        footer.Controls.Add(advance);
        footer.Controls.Add(back);
        footer.Controls.Add(skip);
        footer.Controls.Add(Ui.Button("查看使用手册",
                                      () =>
                                      { using (var manual = new ManualDialog()) manual.ShowDialog(this); },
                                      false));
        CancelButton = skip;
        AcceptButton = advance;
    }
    static void Add(Control parent, string label, string key, Control input)
    {
        var row = new SurfacePanel { Dock = DockStyle.Top, Height = key == "dataDirectory" ? 128 : 79 };
        var caption = Ui.Label(label, 9.5f, true);
        caption.Height = 29;
        caption.Dock = DockStyle.Top;
        input.Name = key;
        input.AccessibleName = label;
        input.Dock = DockStyle.Top;
        row.Controls.Add(input);
        row.Controls.Add(caption);
        row.TabIndex = 4 - parent.Controls.Count;
        parent.Controls.Add(row);
    }
}
}