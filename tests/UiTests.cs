using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using QslPost;
class UiTests
{
    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    static void CheckAppearancePreferences(string output)
    {
        var type = typeof(MainForm).Assembly.GetType("QslPost.Appearance", true);
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static |
                                                     System.Reflection.BindingFlags.NonPublic;
        var change = type.GetMethod("Change", flags);
        var mode = type.GetProperty("Mode", flags);
        var options = (string[])type.GetField("Options", flags).GetValue(null);
        string root = Path.Combine(output, "preferences-" + Guid.NewGuid().ToString("N"));
        string file = Path.Combine(root, "appearance.txt");
        type.GetMethod("Load", flags).Invoke(null, new object[] { root });
        change.Invoke(null, new object[] { -1 });
        Assert(!Directory.Exists(root) && (int)mode.GetValue(null, null) == 0,
               "negative appearance mode ignored without creating a directory");
        change.Invoke(null, new object[] { 1 });
        Assert(File.ReadAllText(file) == "1" && (int)mode.GetValue(null, null) == 1,
               "appearance change creates missing preferences directory");
        foreach (int invalid in new[] { options.Length, int.MaxValue })
        {
            change.Invoke(null, new object[] { invalid });
            Assert((int)mode.GetValue(null, null) == 1 && File.ReadAllText(file) == "1",
                   "invalid appearance mode preserves memory and file " + invalid);
        }
    }

    static int checks;
    static void Assert(bool condition, string message)
    {
        checks++;
        if (!condition)
            throw new Exception(message);
        Console.WriteLine("PASS " + message);
    }
    static Control Find(Control root, string name)
    {
        return root.Controls.Find(name, true).First();
    }
    static Button Button(Control root, string text)
    {
        foreach (Control child in root.Controls)
        {
            if (child is Button && child.Text == text)
                return (Button)child;
            try
            {
                return Button(child, text);
            }
            catch (InvalidOperationException)
            {
            }
        }
        throw new InvalidOperationException(text);
    }
    static System.Collections.Generic.IEnumerable<DataGridView> Grids(Control root)
    {
        foreach (Control child in root.Controls)
        {
            if (child is DataGridView)
                yield return (DataGridView)child;
            foreach (var g in Grids(child))
                yield return g;
        }
    }
    static void Capture(Form f, string path)
    {
        UiSnapshot.Save(f, path);
    }
    static bool Fits(Control control, Control parent)
    {
        return parent.RectangleToScreen(parent.ClientRectangle)
            .Contains(control.RectangleToScreen(control.ClientRectangle));
    }
    static Exception callbackError;
    static void Modal(Action<Form> action)
    {
        var timer = new Timer { Interval = 250 };
        timer.Tick += (s, e) =>
        {
            timer.Stop();
            try
            {
                var f = Application.OpenForms.Cast<Form>().Last();
                action(f);
            }
            catch (Exception ex)
            {
                callbackError = ex;
                foreach (Form f in Application.OpenForms.Cast<Form>().Reverse().SkipLastCompat(1).ToArray())
                    f.Close();
            }
            finally
            {
                timer.Dispose();
            }
        };
        timer.Start();
    }
    sealed class RedrawProbe : NativeWindow, IDisposable
    {
        internal int Pauses, Resumes, Unprotected, Paints;
        bool frozen;
        readonly Control host;
        internal RedrawProbe(Control area)
        {
            host = area;
            AssignHandle(host.Handle);
            host.ControlAdded += Changed;
            host.ControlRemoved += Changed;
            host.Paint += Painted;
        }
        void Changed(object sender, ControlEventArgs args)
        {
            if (!frozen)
                Unprotected++;
        }
        void Painted(object sender, PaintEventArgs args)
        {
            Paints++;
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 11)
            {
                frozen = m.WParam == IntPtr.Zero;
                if (frozen)
                    Pauses++;
                else
                    Resumes++;
            }
            base.WndProc(ref m);
        }
        public void Dispose()
        {
            host.ControlAdded -= Changed;
            host.ControlRemoved -= Changed;
            host.Paint -= Painted;
            ReleaseHandle();
        }
    }
    static void CheckRedraw(MainForm main)
    {
        var area = Descendants(main).OfType<GlassPanel>().First(x => x.Name != "navigationSurface").Parent;
        using (var probe = new RedrawProbe(area))
        {
            var style = typeof(Control).GetMethod("GetStyle", System.Reflection.BindingFlags.Instance |
                                                                  System.Reflection.BindingFlags.NonPublic);
            var flags = ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                        ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer;
            bool buffered = true;
            bool hoverStable = true;
            for (int i = 0; i < 18; i++)
            {
                string target = new[] { "物流追踪", "总览", "卡片台账" }[i % 3];
                Button(main, target).PerformClick();
                Application.DoEvents();
                foreach (var item in Descendants(main).Where(c => c is SurfacePanel || c is SurfaceFlowPanel ||
                                                                  c is SurfaceTablePanel || c is DataGridView ||
                                                                  c.GetType().Name == "InputFrame"))
                {
                    buffered &= (bool)style.Invoke(item, new object[] { flags });
                }
                int before = probe.Paints;
                var action = Descendants(area).OfType<Button>().First(x => x.Enabled);
                SendMessage(action.Handle, 0x200, IntPtr.Zero, new IntPtr(0x00060006));
                SendMessage(action.Handle, 0x2A3, IntPtr.Zero, IntPtr.Zero);
                Application.DoEvents();
                hoverStable &= probe.Paints == before;
            }
            Assert(probe.Pauses == 18 && probe.Resumes == 18 && probe.Unprotected == 0 && area.Visible,
                   "18 navigation clicks pair WM_SETREDRAW and protect all workspace replacements");
            Assert(buffered,
                   "all workspace panels, input frames and grids enable four buffered painting styles");
            Assert(hoverStable, "mouse move and leave do not repaint the workspace host");
        }
    }
    static void CheckWorkspace(MainForm main, string output, string size)
    {
        foreach (string name in new[] { "物流追踪", "总览", "卡片台账" })
        {
            main.Navigate(name);
            Application.DoEvents();
            var workspace = Descendants(main).OfType<GlassPanel>().First(x => x.Name != "navigationSurface");
            var area = workspace.Parent;
            var grid = Grids(main).First();
            var cols = grid.Columns.Cast<DataGridViewColumn>().Where(x => x.Visible).ToArray();
            using (var g = main.CreateGraphics())
            {
                File.AppendAllText(Path.Combine(output, "metrics.txt"),
                                   size + " " + name + " DPI " + g.DpiX + " " +
                                       String.Join(" ", cols.Select(c => c.HeaderText + "=" + c.Width + "(" +
                                                                         c.FillWeight + ")")) +
                                       Environment.NewLine);
            }
            if (size == "1366" && name == "卡片台账" && grid.Font.Size>=18)
            {
                var first = grid.Rows[0].Cells[1];
                var formatted = Convert.ToString(first.FormattedValue);
                Assert(formatted.Contains(Environment.NewLine) &&
                           formatted.Replace(Environment.NewLine, "") == Convert.ToString(first.Value),
                       "compact ledger wraps the identifier without altering the card number");
            }
            var last = grid.GetColumnDisplayRectangle(cols.Last().Index, false);
            var outside =
                Descendants(workspace)
                    .Where(x => x.Visible &&
                                (x is Button || x is Label || x is DataGridView || x is FlowLayoutPanel) &&
                                (x.Left < 0 || x.Right > x.Parent.ClientSize.Width + 1 ||
                                 x.RectangleToScreen(x.ClientRectangle).Right >
                                     area.RectangleToScreen(area.ClientRectangle).Right + 1))
                    .ToArray();
            string details = size + " " + name + " " + main.Size + " area " + area.ClientSize + " page " +
                             workspace.Bounds + " grid " + grid.ClientSize + " last " + last + " outside " +
                             string.Join(",", outside.Select(x => x.Text + x.Bounds));
            File.AppendAllText(Path.Combine(output, "layout.txt"), details + Environment.NewLine);
            Capture(main, Path.Combine(output, size + "-" + name + ".png"));
            Assert((name != "卡片台账" || Fits(Button(main, "作废留档"), area)) &&
                       workspace.Width == area.ClientSize.Width && outside.Length == 0 && last.Width > 0 &&
                       last.Right <= grid.ClientSize.Width + 1 &&
                       !grid.Controls.OfType<HScrollBar>().Any(h => h.Visible),
                   details);
        }
    }
    static void CheckWindowSize(MainForm main, string output)
    {
        var area = Screen.FromControl(main).WorkingArea;
        if (area.Width < 1720 || area.Height < 1050)
            return;
        main.Size = new Size(1060, 740);
        main.Navigate("卡片台账");
        var ledger = Grids(main).Single();
        var register = Button(main, "登记卡片");
        int rowSize = ledger.Rows[0].Height, buttonSize = register.Height;
        float textSize = ledger.Font.Size, buttonText = register.Font.Size,
              headingSize = ledger.ColumnHeadersDefaultCellStyle.Font.Size;
        main.WindowState = FormWindowState.Maximized;
        Assert(ledger.Font.Size == textSize && ledger.Rows[0].Height == rowSize &&
                   register.Height == buttonSize,
               "maximizing preserves button sizes, table typography and row heights before the next paint");
        float expectedHeader = headingSize * ledger.Font.Size / textSize;
        Assert(Math.Abs(ledger.ColumnHeadersDefaultCellStyle.Font.Size - expectedHeader) < .3f &&
                   Fits(Button(main, "完整溯源"), main),
               "headers scale once and the bottom actions remain on screen");
        Capture(main, Path.Combine(output, "最大化卡片台账.png"));
        main.Navigate("总览");
        main.Navigate("卡片台账");
        Assert(Grids(main).Single().Font.Size == textSize && Fits(Button(main, "完整溯源"), main),
               "pages opened while maximized keep the same typography");
        ledger = Grids(main).Single();
        main.WindowState = FormWindowState.Normal;
        ledger = Grids(main).Single();
        register = Button(main, "登记卡片");
        Assert(Math.Abs(ledger.Font.Size - textSize) < .2f && Math.Abs(register.Font.Size - buttonText) < .2f &&
                   Math.Abs(ledger.Rows[0].Height - rowSize) <= 1 &&
                   Math.Abs(register.Height - buttonSize) <= 1,
               "restoring the window returns to the compact layout");
    }
    static System.Collections.Generic.IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (var nested in Descendants(child))
                yield return nested;
        }
    }

    static void CheckEditors(Form form)
    {
        var inputs = Descendants(form)
                         .Where(control => (control is TextBox && !(control.Parent is NumericUpDown)) ||
                                           control is ComboBox || control is NumericUpDown)
                         .ToList();
        Assert(inputs.Count > 0 && inputs.All(input => input.Parent.GetType().Name == "InputFrame"),
               "editors use a single input frame");
        Assert(inputs.OfType<TextBox>().All(box => box.BorderStyle == BorderStyle.None) &&
                   inputs.OfType<NumericUpDown>().All(number => number.BorderStyle == BorderStyle.None) &&
                   inputs.OfType<ComboBox>().All(combo => combo.Region != null),
               "native borders are removed or clipped");
        Assert(inputs.All(input => Math.Abs(input.Top + input.Bottom - input.Parent.ClientSize.Height) <= 2),
               "native editors are vertically centered");
    }

    static void CheckCompactLedger(MainForm main, string output)
    {
        main.Size = main.MinimumSize;
        main.Navigate("卡片台账");
        var navigation = (ScrollableControl)Find(main, "navigationViewport");
        var settings = Button(main, "设置与备份");
        Assert(Fits(settings, navigation), "the minimum main window shows the full settings navigation button");
        var search = Find(main, "cardSearch");
        var title = Find(main, "cardDetailTitle");
        search.Text = "NO-SUCH-QSL-CARD";
        Assert(Grids(main).Single().Rows.Count == 0 && title.Text == "未选中卡片" &&
                   !Button(main, "完整溯源").Enabled && !Button(main, "打印标签").Enabled,
               "an empty filter clears the previous card details and record actions");
        search.Text = "";
        Assert(Grids(main).Single().Rows.Count == 1 && title.Text.Contains("DEMO/B") &&
                   Button(main, "完整溯源").Enabled,
               "clearing the filter restores the selected card details and actions");
        Capture(main, Path.Combine(output, "最小窗口.png"));
    }
    static void CheckCompactPrintSettings(Form studio)
    {
        studio.Size = studio.MinimumSize;
        studio.PerformLayout();
        var settings = (ScrollableControl)Find(studio, "printSettings");
        var template = Find(studio, "printTemplate");
        Assert(settings.VerticalScroll.Visible && !settings.HorizontalScroll.Visible &&
                   Fits(template, settings),
               "the print settings scrollbar leaves each template dropdown fully visible");
        var update = Button(studio, "更新预览");
        settings.ScrollControlIntoView(update);
        Assert(
            Fits(update, settings) && Fits(Find(studio, "previewPageInfo"), studio),
            "scrolling print settings reveals the complete preview button and keeps page information visible");
        settings.AutoScrollPosition = Point.Empty;
    }
    static void CheckReceiptTemplates(MainForm main, string output)
    {
        main.Navigate("单据中心");
        Assert(Find(main, "templateSearch").Text == "CP85" &&
                   Find(main, "templateFamily").Text == "UPU 包裹 CP",
               "catalog retains search and family");
        ((ComboBox)Find(main, "templateFamily")).SelectedItem = "全部单据";
        Find(main, "templateSearch").Text = "CN 07";
        var grid = Grids(main).Single();
        var qsl = Documents.FindTemplate("upu-cn07");
        var english = Documents.FindTemplate("upu-cn07-original");
        var keys =
            grid.Rows.Cast<DataGridViewRow>().Select(row => Convert.ToString(row.Cells[0].Value)).ToArray();
        Assert(keys.SequenceEqual(new[] { qsl.Key, english.Key }),
               "the catalog distinguishes the two CN 07 layouts and lists the QSL receipt first");
        grid.CurrentCell = grid.Rows[0].Cells[1];
        Modal(studio =>
              {
                  var template = (ComboBox)Find(studio, "printTemplate");
                  var place = Button(studio, "设置填报位置");
                  Assert(template.Text == qsl.Title && !place.Visible &&
                             Find(studio, "previewPageInfo").Text.Contains("210 × 105"),
                         "opening CN 07 from the catalog selects the native-size trilingual layout");
                  Capture(studio, Path.Combine(output, "CN07-QSL三语版.png"));
                  template.SelectedItem = english.Title;
                  Assert(template.Text == english.Title && !place.Visible &&
                             Find(studio, "previewPageInfo").Text.Contains("210 × 105"),
                         "the English QSL receipt remains selectable at its native size");
                  Capture(studio, Path.Combine(output, "CN07-QSL英文版.png"));
                  studio.Close();
              });
        Button(main, "打开打印工作室").PerformClick();
        if (callbackError != null)
            throw callbackError;
    }
    static void CheckGridClipping()
    {
        using (var form =
                   new Form { ClientSize = new Size(360, 96), StartPosition = FormStartPosition.CenterScreen })
        {
            var grid = Ui.Grid();
            grid.Columns.Add("reference", "卡片编号");
            grid.Rows.Add("测试卡片 1");
            grid.Rows.Add("测试卡片 2");
            grid.Rows.Add("测试卡片 3");
            var foreground = new System.Collections.Generic.Dictionary<int, bool>();
            grid.RowPrePaint += (sender, e) => foreground[e.RowIndex] =
                (e.PaintParts & DataGridViewPaintParts.ContentForeground) != 0;
            form.Controls.Add(grid);
            form.Show();
            grid.Refresh();
            int visible = grid.GetRowDisplayRectangle(1, true).Height;
            Assert(visible > 0 && visible < grid.Rows[1].Height && foreground[0] && !foreground[1],
                   "a partially visible grid row does not paint cropped text");
            grid.FirstDisplayedScrollingRowIndex = 1;
            grid.Refresh();
            Assert(foreground[1] && grid.GetRowDisplayRectangle(1, true).Height == grid.Rows[1].Height,
                   "scrolling a grid row fully into view restores its text");

            for (int i = 3; i < 120; i++)
                grid.Rows.Add("测试卡片 " + (i + 1));
            form.ClientSize = new Size(540, 190);
            grid.Scale(new SizeF(1.5f, 1.5f));
            grid.FirstDisplayedScrollingRowIndex = 110;
            grid.Refresh();
            Assert(grid.Rows[110].Height == grid.RowTemplate.Height && foreground[110],
                   "offscreen rows use the new height when scrolled into view after scaling");
        }
    }
    static void CheckStartupGuide(MainForm main, Repository repo, string output)
    {
        Modal(f =>
              {
                  Assert(repo.Data.Cards.Count == 0 && repo.Data.Contacts.Count == 0 &&
                             repo.Data.Bags.Count == 0 && repo.Data.Settings.Organization == "" &&
                             repo.Data.Settings.Callsign == "" && repo.Data.Settings.OriginCode == "",
                         "a fresh profile opens with an empty ledger and empty station information");
                  Capture(f, Path.Combine(output, "首次使用.png"));
                  ((ComboBox)Find(f, "profile")).SelectedItem = "个人台站";
                  Find(f, "call").Text = "DEMO/A";
                  Find(f, "org").Text = "演示台站";
                  Find(f, "origin").Text = "QSLAAA";
                  Button(f, "下一步").PerformClick();
                  Assert(Find(f, "dataDirectory").Text == repo.Folder, "step two shows current data folder");
                  Capture(f, Path.Combine(output, "确认资料目录.png"));
                  Button(f, "上一步").PerformClick();
                  Assert(Find(f, "call").Text == "DEMO/A", "back retains unsaved station information");
                  Modal(manual =>
                        {
                            var contents = (ListBox)Find(manual, "manualChapter");
                            Assert(contents.Items.Count >= 8 &&
                                       Find(manual, "manualText").Text.Contains("首次启动"),
                                   "startup guide opens the integrated manual");
                            int example = contents.Items.IndexOf("名址填写示例");
                            if (example >= 0)
                            {
                                contents.SelectedIndex = example;
                                var language = (ComboBox)Find(manual, "manualAddressLanguage");
                                string chinese = Find(manual, "manualText").Text;
                                language.SelectedIndex = 1;
                                Assert(language.Visible && Find(manual, "manualText").Text != chinese,
                                       "the example switches languages in the manual");
                                contents.SelectedIndex = 0;
                            }
                            Capture(manual, Path.Combine(output, "使用手册.png"));
                            CheckManualLayout(manual, contents, output);
                            manual.Close();
                        });
                  Button(f, "查看使用手册").PerformClick();
                  Button(f, "跳过").PerformClick();
              });
        main.Show();
        Application.DoEvents();
        if (callbackError != null)
            throw callbackError;
        Assert(repo.Data.Settings.HideStartupGuide && !repo.Data.Settings.Initialized &&
                   Grids(main).Single().Rows.Count == 0,
               "dismissing startup help leaves all records blank and saves only the preference");
        main.Navigate("设置与备份");
        Modal(f =>
              {
                  Assert(Find(f, "org").Text == "" && Find(f, "call").Text == "" &&
                             Find(f, "address").Text == "",
                         "opening station settings does not fill in the manual example");
                  ((ComboBox)Find(f, "profile")).SelectedItem = "个人台站";
                  Find(f, "org").Text = "UI 测试台站";
                  Find(f, "call").Text = "DEMO/A";
                  Find(f, "origin").Text = "QSLAAA";
                  Button(f, "保存").PerformClick();
              });
        Button(main, "台站资料").PerformClick();
        if (callbackError != null)
            throw callbackError;
        Assert(repo.Data.Settings.Initialized && repo.Data.Settings.Profile == "个人台站",
               "the user can register a profile from settings");
    }

    static void CheckManualLayout(Form manual, ListBox contents, string output)
    {
        float fontSize = contents.Font.Size;
        int rowHeight = contents.ItemHeight;
        int longest =
            contents.Items.Cast<string>().Max(title => TextRenderer.MeasureText(title, contents.Font).Width);
        Assert(fontSize >= 20 && rowHeight >= 44 && longest + 28 <= contents.ClientSize.Width,
               "the manual directory shows every chapter title with the larger font and row spacing");

        const int lbSetCurSel = 0x0186, reflectedCommand = 0x2111, lbnSelChange = 1;
        SendMessage(contents.Handle, lbSetCurSel, new IntPtr(1), IntPtr.Zero);
        SendMessage(contents.Handle, reflectedCommand, new IntPtr(lbnSelChange << 16), contents.Handle);
        string chapter = Find(manual, "manualText").Text;
        var area = Screen.FromControl(manual).WorkingArea;
        manual.WindowState = FormWindowState.Maximized;
        Assert(manual.FormBorderStyle == FormBorderStyle.Sizable &&
                   manual.WindowState == FormWindowState.Maximized,
               "manual uses native window controls");
        Assert(contents.SelectedIndex == 1 && Find(manual, "manualText").Text == chapter,
               "maximizing retains the chapter selected through the native list box");
        if (area.Width >= 1720 && area.Height >= 1050)
            Assert(contents.Font.Size == fontSize && contents.ItemHeight == rowHeight,
                   "the manual keeps its directory stable during maximize");
        Capture(manual, Path.Combine(output, "使用手册最大化.png"));

        manual.WindowState = FormWindowState.Normal;
        Assert(manual.WindowState == FormWindowState.Normal && Math.Abs(contents.Font.Size - fontSize) < .2f &&
                   Math.Abs(contents.ItemHeight - rowHeight) <= 1 && contents.SelectedIndex == 1 &&
                   Find(manual, "manualText").Text == chapter,
               "restoring the manual returns to the normal scale and retains the selected chapter");
    }

    static void CheckAddressLanguage(string output)
    {
        string data = Path.Combine(output, "address-demo");
        const string primary = "北京市测试信箱", english = "P.O. BOX 100023-00, 100023 BEIJING, P.R. CHINA";
        using (var repo = new Repository(data))
        {
            DemoData.Create(repo,
                            new Contact { Callsign = "DEMO1", Name = "演示收件人",
                                          EnglishName = "Demo Recipient", Address = primary,
                                          EnglishAddress = english, PostalCode = "100023", Country = "中国" });
            using (var main = new MainForm(repo, true))
            {
                main.Show();
                main.Navigate("台站名址");
                var grid = Grids(main).Single();
                var choice = (ComboBox)Find(main, "demoAddressLanguage");
                Assert(choice.SelectedIndex == 0 && Equals(grid.Rows[0].Cells[4].Value, primary),
                       "personal demo initially shows the Chinese address alone");
                choice.SelectedIndex = 1;
                Assert(Equals(grid.Rows[0].Cells[4].Value, english) &&
                           Equals(grid.Rows[0].Cells[2].Value, "Demo Recipient"),
                       "the language picker replaces the example name and address");
                Modal(f =>
                      {
                          Assert(Find(f, "address").Text == english,
                                 "contact details follow the selected language");
                          f.Close();
                      });
                Button(main, "修改名址").PerformClick();
                if (callbackError != null)
                    throw callbackError;
                Capture(main, Path.Combine(output, "演示英文地址.png"));
                var context = new DocumentContext { Db = repo.Data, Case = repo.Data.Cases[0],
                                                    Card = repo.Data.Cards[0] };
                using (var studio = new PrintStudio(repo, context, "domquery", true))
                {
                    Modal(f =>
                          {
                              var language = (ComboBox)Find(f, "demoAddressLanguage");
                              Assert(language.SelectedIndex == 1 && context.RecipientAddress == english,
                                     "print studio starts with the selected English address");
                              language.SelectedIndex = 0;
                              Assert(context.RecipientAddress == primary,
                                     "print studio replaces the address when switching back to Chinese");
                              language.SelectedIndex = 1;
                              Capture(f, Path.Combine(output, "打印英文地址.png"));
                              var area = Screen.FromControl(f).WorkingArea;
                              if (area.Width >= 1720 && area.Height >= 1050)
                              {
                                  var zoom = Find(f, "previewZoom");
                                  float font = zoom.Font.Size;
                                  f.WindowState = FormWindowState.Maximized;
                                  Assert(zoom.Font.Size == font && Fits(zoom, f) &&
                                             Fits(Button(f, "导出 PDF"), f),
                                         "the maximized print window keeps its preview and actions accessible");
                                  Capture(f, Path.Combine(output, "最大化打印工作室.png"));
                              }
                              f.Close();
                          });
                    studio.ShowDialog(main);
                    if (callbackError != null)
                        throw callbackError;
                }
                main.Close();
            }
        }
        using (var reopened = new Repository(data)) Assert(
            reopened.Data.Settings.EnglishDemoAddress &&
                reopened.Data.Bags[0].SealedCards[0].RecipientAddress == primary,
            "the language preference survives reopening while the sealed record keeps its original address");
    }
    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string output = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(output);
        CheckAppearancePreferences(output);
        using (var locations = StorageLocations.Load(Path.Combine(output, "configuration"))) using (
            var repo = new Repository(locations.DataDirectory)) using (var main =
                                                                           new MainForm(repo, false, locations))
        {
            CheckStartupGuide(main, repo, output);
            main.Navigate("设置与备份");
            var appearance = (ComboBox)Find(main, "appearanceMode");
            Assert(appearance.Text == "跟随系统", "appearance defaults to Windows application mode");
            appearance.SelectedIndex = 1;
            var light = main.BackColor;
            Assert(light.GetBrightness() > .9f, "light palette overrides system");
            Capture(main, Path.Combine(output, "浅色设置.png"));
            appearance.SelectedIndex = 2;
            Assert(main.BackColor.GetBrightness() < .25f && appearance.BackColor.GetBrightness() < .3f,
                   "dark palette switches without restarting");
            Capture(main, Path.Combine(output, "深色设置.png"));
            using (var guide = new ManualDialog())
            {
                guide.Show(main);
                Application.DoEvents();
                Assert(Find(guide, "manualText").BackColor.GetBrightness() < .3f, "manual inherits dark mode");
                Capture(guide, Path.Combine(output, "深色手册.png"));
                guide.Close();
            }
            main.Navigate("总览");
            Capture(main, Path.Combine(output, "深色总览.png"));
            repo.Change(
                db => db.Contacts.Add(new Contact { Id = "T000001", Callsign = "DEMO/B", Name = "演示台站",
                                                    Country = "中国", Address = "示例市 通联路 12 号" }));
            var uiThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
            int workerThread = 0;
            var pdf = Path.Combine(output, "后台导出.pdf");
            var pages = Documents.Build(Documents.FindTemplate("cp85"), new DocumentContext { Db = repo.Data });
            bool ticked = false;
            bool blocked = false;
            using (var timer = new Timer { Interval = 10 })
            {
                timer.Tick += (sender, args2) =>
                {
                    ticked = true;
                    timer.Stop();
                    blocked = !WorkDialog.Run(main, "重复操作",
                                              unused =>
                                              {});
                };
                timer.Start();
                Assert(WorkDialog.Run(main, "正在导出 PDF",
                                      report =>
                                      {
                                          workerThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
                                          System.Threading.Thread.Sleep(80);
                                          PdfExport.Write(pdf, pages, report);
                                      }) &&
                           ticked && workerThread != uiThread && File.Exists(pdf) &&
                           PdfExport.Resolution(pages[0]) == 600,
                       "BackgroundWorker PDF at 600 dpi keeps message loop responsive");
            }
            Assert(blocked, "BackgroundWorker prevents repeated submission during export");
            var detail = UpuForms.Catalog.First(t => t.Code == "CN 10");
            var ctx = new DocumentContext { Db = repo.Data };
            Modal(form =>
                  {
                      var grid = Grids(form).Single();
                      grid.Rows.Add("CN09-001", "2026-11-18", "12", "0.12", "已核对");
                      grid.Rows.Add("CN09-002", "2026-11-19", "6", "0.06", "已核对");
                      grid.Focus();
                      ((ScrollableControl)grid.Parent.Parent.Parent).ScrollControlIntoView(grid);
                      Application.DoEvents();
                      Capture(form, Path.Combine(output, "单据明细.png"));
                      Button(form, "保存").PerformClick();
                  });
            UpuForms.Edit(detail, ctx, main,
                          () =>
                          {});
            if (callbackError != null)
                throw callbackError;
            Assert(ctx.Fields["DetailRows"].Contains("CN09-001|2026-11-18|12"),
                   "structured detail grid commits cells in template order");
            main.Navigate("卡片台账");
            Capture(main, Path.Combine(output, "空台账.png"));
            string[] qsoFields = { "utc", "freq", "mode", "rs", "rr" };
            Modal(f =>
                  {
                      CheckEditors(f);
                      var captions = Descendants(f).OfType<Label>().Select(label => label.Text).ToList();
                      Assert(new[] { "基础与通联信息", "邮务与设备", "收寄名址" }.All(captions.Contains),
                             "registration groups have descriptive headings");
                      Assert(qsoFields.All(field => Find(f, field).Text == "") && Find(f, "to").Text == "",
                             "new cards leave contact details blank");
                      Assert(Find(f, "from").Text == "DEMO/A",
                             "the sender uses the configured station call sign");
                      Capture(f, Path.Combine(output, "登记卡片.png"));
                      Find(f, "to").Text = "demo/";
                      Application.DoEvents();
                      Capture(f, Path.Combine(output, "呼号联想.png"));
                      ((Button)Find(f, "toSuggest")).PerformClick();
                      Assert(Find(f, "address").Text == "示例市 通联路 12 号" && Find(f, "to").Text == "DEMO/B",
                             "call prefix fills the selected station address");
                      Button(f, "保存").PerformClick();
                  });
            Button(main, "登记卡片").PerformClick();
            if (callbackError != null)
                throw callbackError;
            var card = repo.Data.Cards.Single();
            Assert(card.ToCall == "DEMO/B" && card.QsoUtc == "" && card.Frequency == "" && card.Mode == "" &&
                       card.RstSent == "" && card.RstReceived == "",
                   "card registration saves omitted contact details as empty values");
            Assert(Button(main, "修改").Enabled && Grids(main).Single().CurrentCell != null,
                   "newly registered card immediately supports editing after redraw");
            Modal(f =>
                  {
                      Assert(qsoFields.All(field => Find(f, field).Text == ""),
                             "editing keeps omitted contact details blank");
                      Find(f, "utc").Text = "2026-11-18 10:30";
                      Find(f, "freq").Text = "7.074";
                      ((ComboBox)Find(f, "mode")).SelectedItem = "FT8";
                      Find(f, "rs").Text = "-10";
                      Find(f, "rr").Text = "-14";
                      Button(f, "保存").PerformClick();
                  });
            Button(main, "修改").PerformClick();
            if (callbackError != null)
                throw callbackError;
            Modal(f =>
                  {
                      Assert(qsoFields.Select(field => Find(f, field).Text)
                                 .SequenceEqual(new[] { "2026-11-18 10:30", "7.074", "FT8", "-10", "-14" }),
                             "editing shows the contact details entered and saved by the operator");
                      f.Close();
                  });
            Button(main, "修改").PerformClick();
            if (callbackError != null)
                throw callbackError;
            main.Navigate("封发作业");
            Modal(f =>
                  {
                      Assert(Find(f, "destination").Text == "" && Find(f, "weight").Text == "",
                             "new bags leave the destination code and weight blank");
                      Find(f, "to").Text = "DEMO Bureau";
                      Find(f, "destination").Text = "QSLBBB";

                      Capture(f, Path.Combine(output, "建立邮袋.png"));
                      Button(f, "保存").PerformClick();
                  });
            Button(main, "建立邮袋").PerformClick();
            if (callbackError != null)
                throw callbackError;
            var enteredBag = repo.Data.Bags.Single();
            Assert(enteredBag.DestinationCode == "QSLBBB" && !enteredBag.HasWeight &&
                       enteredBag.ReceptacleId == "",
                   "draft creation accepts an omitted weight");
            Modal(f =>
                  {
                      var grid = f.Controls.OfType<DataGridView>().First();
                      grid.Rows[0].Cells[0].Value = true;
                      Button(f, "装入所选").PerformClick();
                  });
            Button(main, "装入卡片").PerformClick();
            if (callbackError != null)
                throw callbackError;
            Assert(repo.Data.Bags[0].CardIds.Count == 1, "bag selection dialog commits checked cards");
            Assert(Grids(main).All(g => g.Rows.Count == 1),
                   "initial bag details display each member exactly once");
            main.Navigate("封发作业");
            Assert(Grids(main).All(g => g.Rows.Count == 1), "bag details refresh does not append duplicates");
            string bagId = repo.Data.Bags[0].Id;
            Modal(f =>
                  {
                      Find(f, "weight").Text = "0.6";
                      Button(f, "保存").PerformClick();
                  });
            Button(main, "更新毛重").PerformClick();
            if (callbackError != null)
                throw callbackError;
            Assert(repo.Data.Bags.Single().WeightKg == 0.6m && repo.Data.Bags.Single().ReceptacleId == "",
                   "weight update keeps the bag in draft");
            Modal(f =>
                  {
                      Assert(Find(f, "weight").Text == "0.6",
                             "sealing starts from the current measured weight");
                      Find(f, "weight").Text = "0.71";
                      Button(f, "确认封袋").PerformClick();
                  });
            Button(main, "封袋 / 交接").PerformClick();
            if (callbackError != null)
                throw callbackError;
            Assert(repo.Data.Bags.Single().Id == bagId && repo.Data.Bags.Single().ReceptacleId.EndsWith("0008"),
                   "seal generates S9 using the final weight");
            main.Navigate("封发作业");
            Modal(f =>
                  {
                      Find(f, "note").Text = "演示接收人";
                      Button(f, "保存").PerformClick();
                  });
            Button(main, "封袋 / 交接").PerformClick();
            if (callbackError != null)
                throw callbackError;
            Assert(repo.Data.Bags[0].State == "已交接",
                   "sealed bag opens the handover dialog through the main action");
            Modal(f =>
                  {
                      Find(f, "count").Text = "1";
                      Find(f, "note").Text = "实际核对一张";
                      Button(f, "保存").PerformClick();
                  });
            Button(main, "封袋 / 交接").PerformClick();
            if (callbackError != null)
                throw callbackError;
            Assert(repo.Data.Bags[0].State == "已接收",
                   "handed-over bag opens the physical receipt dialog through the main action");
            main.Navigate("卡片台账");
            Modal(f =>
                  {
                      Capture(f, Path.Combine(output, "标签打印工作室.png"));
                      f.Close();
                  });
            Button(main, "打印标签").PerformClick();
            if (callbackError != null)
                throw callbackError;
            Assert(repo.PrintProfiles.Any(x => x.Template == "cardlabel"),
                   "print studio previews and saves selected-card profile");
            main.Navigate("单据中心");
            Assert(Grids(main).Single().BackgroundColor.GetBrightness() < .3f, "new ledger inherits dark mode");
            var family = (ComboBox)Find(main, "templateFamily");
            Assert(family.Text == "常用单据" && Grids(main).Single().Rows.Count == 12,
                   "frequent forms open first");
            Assert(Grids(main).Single().Rows.Cast<DataGridViewRow>().All(
                       r => r.Cells[1].InheritedStyle.BackColor.GetBrightness() < .3f &&
                            r.Cells[1].InheritedStyle.ForeColor.GetBrightness() > .7f),
                   "odd and even rows keep dark background and readable text");
            Capture(main, Path.Combine(output, "常用单据.png"));
            family.SelectedItem = "UPU 完整目录";
            Assert(Grids(main).Single().Rows.Count == Documents.Templates.OfType<UpuTemplate>().Count(),
                   "complete UPU catalog");
            Capture(main, Path.Combine(output, "完整目录.png"));
            family.SelectedItem = "UPU 包裹 CP";
            Find(main, "templateSearch").Text = "CP85";
            Application.DoEvents();
            Assert(Grids(main).Single().Rows.Count == 1 &&
                       Convert.ToString(Grids(main).Single().Rows[0].Cells[0].Value) == "cp85large",
                   "catalog searches CP85 without spaces and applies the CP family filter");
            Capture(main, Path.Combine(output, "UPU模板搜索.png"));
            Modal(f =>
                  {
                      Assert(((ComboBox)Find(f, "printStock")).SelectedIndex == (int)PrintStock.Original &&
                                 Find(f, "templateSize").Text.Contains("130 × 90"),
                             "official CP85 opens at the original 130 by 90 mm");
                      CheckEditors(f);
                      CheckCompactPrintSettings(f);
                      var artwork = (ComboBox)Find(f, "printArtwork");
                      Assert(artwork.SelectedIndex == 0 && !Button(f, "设置填报位置").Visible,
                             "CP85 starts with the multilingual QSL layout");
                      artwork.SelectedIndex = 1;
                      Assert(artwork.Text == "英文版" && !Button(f, "设置填报位置").Visible,
                             "CP85 switches the language of the QSL layout");
                      Modal(d =>
                            {
                                Find(d, "Bag").Text = "TEST-ENTRY";
                                Button(d, "保存").PerformClick();
                            });
                      Button(f, "填写单据").PerformClick();
                      Capture(f, Path.Combine(output, "原规格CP85.png"));
                      var canvas = (ScrollableControl)Find(f, "pagePreview");
                      ((ComboBox)Find(f, "previewZoom")).SelectedIndex = 1;
                      Application.DoEvents();
                      Assert(canvas.AutoScrollMinSize.Width > canvas.ClientSize.Width,
                             "preview zoom creates a scrollable enlarged page");
                      using (var painted = new Bitmap(canvas.Width, canvas.Height))
                      {
                          canvas.DrawToBitmap(painted, new Rectangle(Point.Empty, canvas.Size));
                          var bottomRight =
                              painted.GetPixel(canvas.ClientSize.Width - 5, canvas.ClientSize.Height - 5);
                          Assert(bottomRight.ToArgb() != canvas.BackColor.ToArgb(),
                                 "zoom draws the enlarged paper into the visible corner");
                      }
                      Capture(f, Path.Combine(output, "CP85放大.png"));
                      var templates = (ComboBox)Find(f, "printTemplate");
                      int original = templates.SelectedIndex;
                      Modal(prompt => Button(prompt, "继续编辑").PerformClick());
                      templates.SelectedIndex = original == 0 ? 1 : 0;
                      Assert(templates.SelectedIndex == original,
                             "cancel restores the previous print template");
                      Modal(prompt => Button(prompt, "继续编辑").PerformClick());
                      f.Close();
                      Assert(f.Visible, "cancel keeps the edited print studio open");
                      Modal(prompt => Button(prompt, "放弃填报").PerformClick());
                      f.Close();
                  });
            Button(main, "打开打印工作室").PerformClick();
            if (callbackError != null)
                throw callbackError;
            Assert(repo.PrintProfiles.Any(p => p.Template == "cp85large" && p.Stock == PrintStock.Original),
                   "official CP85 template-specific editor returns to the native-size preview");
            CheckReceiptTemplates(main, output);
            CheckRedraw(main);
            CheckWorkspace(main, output, "默认");
            var minSize = main.MinimumSize;
            main.MinimumSize = Size.Empty;
            main.Size = new Size(1920, 1020);
            CheckWorkspace(main, output, "1920");
            main.Size = new Size(1366, 728);
            CheckWorkspace(main, output, "1366");
            main.MinimumSize = minSize;
            main.Size = main.MinimumSize;
            CheckWorkspace(main, output, "最小");
            CheckCompactLedger(main, output);
            var timeline = Descendants(main).OfType<Timeline>().Single();
            timeline.AuditEvents = Enumerable.Repeat(repo.History(repo.Data.Cards[0].Id).First(), 32).ToList();
            timeline.AutoScrollPosition = new Point(0, timeline.VerticalScroll.Maximum);
            Assert(timeline.VerticalScroll.Visible && -timeline.AutoScrollPosition.Y > 8 * 78,
                   "history scrolls beyond the original eight-entry limit");
            main.Navigate("设置与备份");
            string data = Path.Combine(output, "新资料"), cache = Path.Combine(output, "新查询缓存");
            Modal(f =>
                  {
                      Find(f, "newDataDirectory").Text = data;
                      Find(f, "newCacheDirectory").Text = cache;
                      Button(f, "保存").PerformClick();
                  });
            Button(main, "更改目录").PerformClick();
            if (callbackError != null)
                throw callbackError;
            Assert(repo.Folder == data && Find(main, "cacheDirectory").Text == cache,
                   "settings moves the database and uses the selected cache folder");
            Capture(main, Path.Combine(output, "目录设置.png"));
            var theme = (ComboBox)Find(main, "appearanceMode");
            Assert(theme.SelectedIndex == 2 &&
                       File.ReadAllText(Path.Combine(output, "configuration", "appearance.txt")) == "2",
                   "theme preference survives relocation");
            theme.SelectedIndex = 1;
            Assert(main.BackColor == light, "restoring light mode resets the palette");
            theme.SelectedIndex = 0;
            Assert(File.ReadAllText(Path.Combine(output, "configuration", "appearance.txt")) == "0",
                   "system mode persists");
            repo.AddShipment(new Shipment { Number = "RR123456789CN", CardId = repo.Data.Cards[0].Id });
            main.Navigate("物流追踪");
            Assert(Button(main, "免费查询").Enabled, "the shipment toolbar offers public tracking");
            Modal(f =>
                  {
                      Find(f, "location").Text = "HK";
                      Find(f, "description").Text = "已发往寄达局";
                      Button(f, "保存").PerformClick();
                  });
            Button(main, "保存进度").PerformClick();
            if (callbackError != null)
                throw callbackError;
            Assert(repo.Data.Shipments.Single().Events.Single().Description == "已发往寄达局",
                   "logistics progress can be saved without an API credential");
            CheckWindowSize(main, output);
            main.Close();
        }
        var config = Path.Combine(output, "first-use");
        var chosen = Path.Combine(output, "chosen-data");
        using (var settings = StorageLocations.Load(config)) using (
            var store = new Repository(settings.DataDirectory)) using (var first =
                                                                           new MainForm(store, false, settings))
        {
            Modal(form =>
                  {
                      ((ComboBox)Find(form, "profile")).SelectedItem = "协会 / 卡片局";
                      Find(form, "call").Text = "DEMO/C";
                      Find(form, "org").Text = "演示卡片局";
                      Find(form, "origin").Text = "QSLCCC";
                      Button(form, "下一步").PerformClick();
                      Find(form, "dataDirectory").Text = chosen;
                      Button(form, "完成").PerformClick();
                  });
            first.Show();
            Application.DoEvents();
            if (callbackError != null)
                throw callbackError;
            Assert(store.Data.Settings.Initialized && store.Folder == chosen,
                   "wizard completes after background relocation");
            first.Navigate("设置与备份");
            ((ComboBox)Find(first, "appearanceMode")).SelectedIndex = 2;
            first.Close();
        }
        using (var settings = StorageLocations.Load(config)) using (
            var store = new Repository(settings.DataDirectory)) using (var second =
                                                                           new MainForm(store, false, settings))
        {
            second.Show();
            Assert(second.BackColor.GetBrightness() < .25f,
                   "dark mode reloaded from the user profile on restart");
            Application.DoEvents();
            Assert(store.Folder == chosen && store.Data.Settings.Callsign == "DEMO/C" &&
                       store.Data.Settings.OriginCode == "QSLCCC",
                   "wizard persists the selected station and directory on restart");
            second.Close();
        }
        CheckAddressLanguage(output);
        CheckGridClipping();
        File.WriteAllText(Path.Combine(output, "ui-results.txt"),
                          checks + " / " + checks + " GUI interaction checks passed.");
    }
}
static class Compatibility
{
    public static System.Collections.Generic.IEnumerable<T> SkipLastCompat<T>(
        this System.Collections.Generic.IEnumerable<T> source, int n)
    {
        var list = source.ToList();
        return list.Take(Math.Max(0, list.Count - n));
    }
}
