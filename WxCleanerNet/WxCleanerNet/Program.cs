using System;
using System.Windows.Forms;
using WxCleanerNet.Forms;

namespace WxCleanerNet
{
    /// <summary>
    /// 程序入口点
    /// </summary>
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            
#if NET6_0_OR_GREATER
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
#endif

            Application.Run(new MainForm());
        }
    }
}
