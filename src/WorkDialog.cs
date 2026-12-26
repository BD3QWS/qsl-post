using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
namespace QslPost
{
public sealed class WorkDialog : GlassForm
{
    [ThreadStatic]
    static bool busy;
    private WorkDialog()
    {
    }
    public static bool Run(Form owner, string operation, Action<Action<int>> job)
    {
        if (busy || !owner.Enabled)
            return false;
        busy = true;
        try
        {
            return Execute(owner, operation, job);
        }
        finally
        {
            busy = false;
        }
    }
    static bool Execute(Form owner, string operation, Action<Action<int>> job)
    {
        using (var window = new WorkDialog()) using (var worker =
                                                         new BackgroundWorker { WorkerReportsProgress = true })
        {
            window.Text = operation;
            window.StartPosition = FormStartPosition.CenterParent;
            window.ClientSize = new Size(440, 120);
            window.FormBorderStyle = FormBorderStyle.FixedDialog;
            window.ControlBox = false;
            window.ShowInTaskbar = false;
            window.Padding = new Padding(22);
            var status = Ui.Label(operation + "，请稍候…", 11, true);
            status.Dock = DockStyle.Top;
            status.Height = 40;
            var progress =
                new ProgressBar { Dock = DockStyle.Bottom, Height = 14, Style = ProgressBarStyle.Marquee };
            window.Controls.Add(status);
            window.Controls.Add(progress);
            bool done = false;
            Exception failure = null;
            window.FormClosing += (s, e) =>
            {
                if (!done)
                    e.Cancel = true;
            };
            worker.DoWork += (s, e) =>
            {
                int previous = 0;
                job(n =>
                    {
                        if (n > previous)
                        {
                            previous = n;
                            worker.ReportProgress(n);
                        }
                    });
                worker.ReportProgress(100);
            };
            worker.ProgressChanged += (s, e) =>
            {
                progress.Style = ProgressBarStyle.Continuous;
                progress.Value = e.ProgressPercentage;
                status.Text = operation + "   " + progress.Value + "%";
            };
            worker.RunWorkerCompleted += (s, e) =>
            {
                failure = e.Error;
                done = true;
                window.Close();
            };
            window.Shown += (s, e) => worker.RunWorkerAsync();
            window.ShowDialog(owner);
            if (failure == null)
                return true;
            ErrorLog.Report(failure, operation + "未完成，请检查目录权限及可用空间");
            return false;
        }
    }
}
}