using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Windows.Forms;
namespace QslPost
{
internal static class ErrorLog
{
    internal static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QslPost", "logs");
    internal static bool Write(Exception error)
    {
        try
        {
            lock (typeof(ErrorLog))
            {
                Directory.CreateDirectory(Folder);
                var now = DateTime.Now;
                File.AppendAllText(
                    Path.Combine(Folder,
                                 now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) +
                                     ".log"),
                    now.ToString("s") + " " + error + Environment.NewLine, Encoding.UTF8);
            }
            return true;
        }
        catch (Exception failure)
        {
            Trace.WriteLine(failure);
            return false;
        }
    }
    internal static void Report(Exception error, string title)
    {
        bool saved = Write(error);
        string message = title + "。\r\n" + error.Message;
        if (!saved)
        {
            MessageBox.Show(message + "\r\n日志目录无法写入，请检查磁盘空间和权限。", "QSL 邮务台");
            return;
        }
        if (MessageBox.Show(message + "\r\n\r\n是否打开错误日志目录？\r\n" + Folder, "QSL 邮务台",
                            MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
            try
            {
                Process.Start(Folder);
            }
            catch (Exception ex)
            {
                Write(ex);
                MessageBox.Show("请手动打开 " + Folder);
            }
    }
}
}