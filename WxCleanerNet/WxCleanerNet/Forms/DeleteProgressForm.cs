using System;
using System.Drawing;
using System.Windows.Forms;

namespace WxCleanerNet.Forms
{
    /// <summary>
    /// 删除进度对话框
    /// </summary>
    public class DeleteProgressForm : Form
    {
        private ProgressBar _progressBar = null!;
        private Label _lblStatus = null!;
        private Label _lblCurrentFile = null!;
        private Button _btnStop = null!;

        public event EventHandler? CancelRequested;

        public DeleteProgressForm()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.Text = "正在清理...";
            this.Size = new Size(450, 200);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Font = new Font("Microsoft YaHei UI", 10F);

            var mainPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20)
            };
            this.Controls.Add(mainPanel);

            var lblTitle = new Label
            {
                Text = "正在移动文件到回收站...",
                Location = new Point(20, 15),
                AutoSize = true,
                Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold)
            };
            mainPanel.Controls.Add(lblTitle);

            _progressBar = new ProgressBar
            {
                Location = new Point(20, 55),
                Size = new Size(380, 25),
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Style = ProgressBarStyle.Continuous
            };
            mainPanel.Controls.Add(_progressBar);

            _lblStatus = new Label
            {
                Text = "准备中...",
                Location = new Point(20, 90),
                AutoSize = true,
                ForeColor = Color.Gray
            };
            mainPanel.Controls.Add(_lblStatus);

            _lblCurrentFile = new Label
            {
                Text = "",
                Location = new Point(20, 115),
                AutoSize = true,
                ForeColor = Color.Blue,
                MaximumSize = new Size(380, 40)
            };
            mainPanel.Controls.Add(_lblCurrentFile);

            _btnStop = new Button
            {
                Text = "停止清理",
                Location = new Point(280, 140),
                Size = new Size(120, 35),
                FlatStyle = FlatStyle.Standard
            };
            _btnStop.Click += (s, e) =>
            {
                _btnStop.Enabled = false;
                _lblStatus.Text = "正在停止...";
                CancelRequested?.Invoke(this, EventArgs.Empty);
            };
            mainPanel.Controls.Add(_btnStop);
        }

        public void UpdateProgress(int processed, int total, string currentFile)
        {
            if (_progressBar.InvokeRequired)
            {
                _progressBar.Invoke(() => UpdateProgress(processed, total, currentFile));
                return;
            }

            _progressBar.Value = Math.Min(100, (int)((double)processed / Math.Max(1, total) * 100));
            _lblStatus.Text = $"已处理：{processed} / {total}";
            _lblCurrentFile.Text = $"当前：{currentFile}";
        }
    }
}
