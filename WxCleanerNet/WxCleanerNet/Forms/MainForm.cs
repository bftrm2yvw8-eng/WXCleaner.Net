using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using WxCleanerNet.Core;

namespace WxCleanerNet.Forms
{
    /// <summary>
    /// 主窗体 - 微信重复文件清理工具
    /// </summary>
    public partial class MainForm : Form
    {
        private readonly FileScanner _scanner = new();
        private readonly FileDeleter _deleter = new();
        private CancellationTokenSource? _scanCts;
        private CancellationTokenSource? _deleteCts;
        
        private List<DuplicateGroup> _duplicateGroups = new();
        private List<Core.FileInfo> _allFiles = new();

        // UI 控件
        private TextBox _txtPath = null!;
        private Button _btnBrowse = null!;
        private Button _btnScan = null!;
        private ListView _lvFiles = null!;
        private ProgressBar _progressBar = null!;
        private Label _lblStatus = null!;
        private Label _lblSelection = null!;
        private Button _btnSelectAll = null!;
        private Button _btnDelete = null!;
        private Button _btnStop = null!;
        private ContextMenuStrip _contextMenu = null!;

        public MainForm()
        {
            InitializeComponent();
            InitializeScannerEvents();
            InitializeDeleterEvents();
            
            // 自动探测默认微信路径
            var defaultPath = GetDefaultWeChatPath();
            if (!string.IsNullOrEmpty(defaultPath) && Directory.Exists(defaultPath))
            {
                _txtPath.Text = defaultPath;
            }
        }

        private void InitializeComponent()
        {
            this.Text = "WxCleaner - 微信重复文件清理工具 (.NET WinForm)";
            this.Size = new Size(1200, 800);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Font = new Font("Microsoft YaHei UI", 10F);

            // 主面板
            var mainPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(15)
            };
            this.Controls.Add(mainPanel);

            // 顶部工具栏
            var topFrame = new GroupBox
            {
                Text = "扫描设置",
                Dock = DockStyle.Top,
                Height = 70,
                Padding = new Padding(10)
            };
            mainPanel.Controls.Add(topFrame);

            var lblPath = new Label
            {
                Text = "扫描路径:",
                Location = new Point(10, 25),
                AutoSize = true,
                Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold)
            };
            topFrame.Controls.Add(lblPath);

            _txtPath = new TextBox
            {
                Location = new Point(90, 22),
                Size = new Size(650, 30),
                Font = new Font("Microsoft YaHei UI", 10F)
            };
            topFrame.Controls.Add(_txtPath);

            _btnBrowse = new Button
            {
                Text = "浏览",
                Location = new Point(750, 20),
                Size = new Size(80, 32),
                FlatStyle = FlatStyle.Standard
            };
            _btnBrowse.Click += BtnBrowse_Click;
            topFrame.Controls.Add(_btnBrowse);

            _btnScan = new Button
            {
                Text = "开始扫描",
                Location = new Point(840, 20),
                Size = new Size(100, 32),
                BackColor = Color.FromArgb(0, 120, 215),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnScan.Click += BtnScan_Click;
            topFrame.Controls.Add(_btnScan);

            _btnStop = new Button
            {
                Text = "停止",
                Location = new Point(950, 20),
                Size = new Size(80, 32),
                Enabled = false,
                FlatStyle = FlatStyle.Standard
            };
            _btnStop.Click += BtnStop_Click;
            topFrame.Controls.Add(_btnStop);

            // 中间列表区域
            var listFrame = new GroupBox
            {
                Text = "重复文件列表 (红色标记为建议清理项)",
                Dock = DockStyle.Fill,
                Padding = new Padding(10)
            };
            mainPanel.Controls.Add(listFrame);

            _lvFiles = new ListView
            {
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = true,
                CheckBoxes = true,
                Dock = DockStyle.Fill,
                Font = new Font("Microsoft YaHei UI", 9.5F)
            };
            _lvFiles.Columns.Add("序号", 70, HorizontalAlignment.Center);
            _lvFiles.Columns.Add("状态", 80, HorizontalAlignment.Center);
            _lvFiles.Columns.Add("文件路径", 500, HorizontalAlignment.Left);
            _lvFiles.Columns.Add("大小", 120, HorizontalAlignment.Right);
            _lvFiles.Columns.Add("修改时间", 180, HorizontalAlignment.Center);
            _lvFiles.ColumnClick += LvFiles_ColumnClick;
            _lvFiles.SelectedIndexChanged += LvFiles_SelectedIndexChanged;
            _lvFiles.MouseClick += LvFiles_MouseClick;
            listFrame.Controls.Add(_lvFiles);

            // 右键菜单
            _contextMenu = new ContextMenuStrip();
            _contextMenu.Items.Add("打开文件位置", null, OpenFileLocation_Click);
            _contextMenu.Items.Add(new ToolStripSeparator());
            _contextMenu.Items.Add("保留此文件 (设为绿色)", null, MarkAsOriginal_Click);
            _contextMenu.Items.Add("标记为删除 (设为红色)", null, MarkAsDuplicate_Click);

            // 底部操作栏
            var bottomPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 120,
                Padding = new Padding(10)
            };
            mainPanel.Controls.Add(bottomPanel);

            _progressBar = new ProgressBar
            {
                Dock = DockStyle.Top,
                Height = 25,
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };
            bottomPanel.Controls.Add(_progressBar);

            var infoPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 10, 0, 0)
            };
            bottomPanel.Controls.Add(infoPanel);

            _lblStatus = new Label
            {
                Text = "准备就绪",
                Location = new Point(0, 5),
                AutoSize = true,
                ForeColor = Color.Gray
            };
            infoPanel.Controls.Add(_lblStatus);

            _lblSelection = new Label
            {
                Location = new Point(200, 5),
                AutoSize = true,
                ForeColor = Color.FromArgb(231, 76, 60),
                Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold)
            };
            infoPanel.Controls.Add(_lblSelection);

            var btnPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true
            };
            infoPanel.Controls.Add(btnPanel);

            _btnDelete = new Button
            {
                Text = "移至回收站",
                Size = new Size(120, 35),
                BackColor = Color.FromArgb(231, 76, 60),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(5, 0, 5, 0)
            };
            _btnDelete.Click += BtnDelete_Click;
            btnPanel.Controls.Add(_btnDelete);

            _btnSelectAll = new Button
            {
                Text = "全选重复项",
                Size = new Size(110, 35),
                FlatStyle = FlatStyle.Standard,
                Margin = new Padding(5, 0, 5, 0)
            };
            _btnSelectAll.Click += BtnSelectAll_Click;
            btnPanel.Controls.Add(_btnSelectAll);
        }

        private void InitializeScannerEvents()
        {
            _scanner.ProgressChanged += (s, e) =>
            {
                if (_progressBar.InvokeRequired)
                {
                    _progressBar.Invoke(() => UpdateScanProgress(e));
                }
                else
                {
                    UpdateScanProgress(e);
                }
            };

            _scanner.ScanCompleted += (s, groups) =>
            {
                if (_lvFiles.InvokeRequired)
                {
                    _lvFiles.Invoke(() => DisplayResults(groups));
                }
                else
                {
                    DisplayResults(groups);
                }
            };

            _scanner.ScanError += (s, error) =>
            {
                if (_lblStatus.InvokeRequired)
                {
                    _lblStatus.Invoke(() =>
                    {
                        MessageBox.Show($"扫描出错：{error}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        _lblStatus.Text = "扫描失败";
                        _lblStatus.ForeColor = Color.Red;
                    });
                }
            };
        }

        private void InitializeDeleterEvents()
        {
            _deleter.ProgressChanged += (s, e) =>
            {
                // 删除进度处理（在进度对话框中显示）
            };

            _deleter.DeleteCompleted += (s, result) =>
            {
                if (this.InvokeRequired)
                {
                    this.Invoke(() => ShowDeleteReport(result.success, result.failed, result.errors));
                }
                else
                {
                    ShowDeleteReport(result.success, result.failed, result.errors);
                }
            };
        }

        private void UpdateScanProgress(ScanProgressEventArgs e)
        {
            _lblStatus.Text = e.StatusText;
            if (e.StatusText.Contains("统计"))
            {
                _progressBar.Style = ProgressBarStyle.Marquee;
            }
            else
            {
                _progressBar.Style = ProgressBarStyle.Continuous;
                _progressBar.Value = Math.Min(100, Math.Max(0, e.ProgressPercent));
            }
        }

        private void DisplayResults(List<DuplicateGroup> groups)
        {
            _duplicateGroups = groups;
            _allFiles = groups.SelectMany(g => g.Files).ToList();

            _lvFiles.BeginUpdate();
            _lvFiles.Items.Clear();

            int count = 1;
            foreach (var file in _allFiles)
            {
                var item = new ListViewItem(count.ToString());
                item.SubItems.Add(file.Status);
                item.SubItems.Add(file.Path);
                item.SubItems.Add(FormatFileSize(file.Size));
                item.SubItems.Add(file.ModifiedTime.ToString("yyyy-MM-dd HH:mm:ss"));

                // 设置颜色
                if (file.Status == "保留")
                {
                    item.ForeColor = Color.FromArgb(39, 174, 96); // 绿色
                    item.Checked = false;
                }
                else if (file.Status == "重复")
                {
                    item.ForeColor = Color.FromArgb(231, 76, 60); // 红色
                    item.Checked = true; // 默认勾选重复项
                }

                item.Tag = file;
                _lvFiles.Items.Add(item);
                count++;
            }

            _lvFiles.EndUpdate();

            int totalGroups = groups.Count;
            int totalFiles = groups.Sum(g => g.Files.Count);
            _lblStatus.Text = $"完成！找到 {totalGroups} 组重复，共 {totalFiles} 个文件";
            _lblStatus.ForeColor = Color.Green;
            _btnStop.Enabled = false;
            _btnScan.Enabled = true;
        }

        private async void BtnScan_Click(object? sender, EventArgs e)
        {
            var path = _txtPath.Text.Trim();
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
            {
                MessageBox.Show("请选择有效的文件夹", "警告", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 重置 UI
            _progressBar.Value = 0;
            _progressBar.Style = ProgressBarStyle.Continuous;
            _lvFiles.Items.Clear();
            _lblSelection.Text = "";
            _lblStatus.Text = "正在初始化...";
            _lblStatus.ForeColor = Color.Blue;
            _btnScan.Enabled = false;
            _btnStop.Enabled = true;

            _scanCts = new CancellationTokenSource();
            
            try
            {
                await _scanner.ScanAsync(path, _scanCts.Token);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"扫描出错：{ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                _lblStatus.Text = "扫描失败";
                _lblStatus.ForeColor = Color.Red;
            }
            finally
            {
                _btnScan.Enabled = true;
                _btnStop.Enabled = false;
            }
        }

        private void BtnStop_Click(object? sender, EventArgs e)
        {
            _scanCts?.Cancel();
            _deleteCts?.Cancel();
            _btnStop.Enabled = false;
        }

        private void BtnBrowse_Click(object? sender, EventArgs e)
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "选择要扫描的文件夹",
                UseDescriptionForTitle = true
            };

            if (!string.IsNullOrEmpty(_txtPath.Text) && Directory.Exists(_txtPath.Text))
            {
                dialog.InitialDirectory = _txtPath.Text;
            }

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                _txtPath.Text = dialog.SelectedPath;
            }
        }

        private void BtnSelectAll_Click(object? sender, EventArgs e)
        {
            foreach (ListViewItem item in _lvFiles.Items)
            {
                if (item.SubItems[1].Text == "重复")
                {
                    item.Checked = true;
                }
            }
        }

        private async void BtnDelete_Click(object? sender, EventArgs e)
        {
            var selectedFiles = _lvFiles.CheckedItems.Cast<ListViewItem>()
                .Select(item => ((Core.FileInfo)item.Tag).Path)
                .ToList();

            if (selectedFiles.Count == 0)
            {
                MessageBox.Show("请先选择要清理的文件", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var confirmResult = MessageBox.Show(
                $"确定要将选中的 {selectedFiles.Count} 个文件移至回收站吗？\n\n注意：这不会永久删除文件，您可以在回收站中找回。",
                "清理确认",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirmResult != DialogResult.Yes)
                return;

            // 显示进度对话框
            using var progressForm = new DeleteProgressForm();
            progressForm.Owner = this;
            
            _deleteCts = new CancellationTokenSource();
            
            // 启动删除任务
            var deleteTask = Task.Run(async () =>
            {
                await _deleter.DeleteToRecycleBinAsync(selectedFiles, _deleteCts.Token);
            });

            // 更新进度 UI
            _deleter.ProgressChanged += (s, ev) =>
            {
                progressForm.UpdateProgress(ev.Processed, ev.Total, ev.CurrentFile);
            };

            progressForm.CancelRequested += (s, ev) =>
            {
                _deleteCts?.Cancel();
            };

            progressForm.ShowDialog(this);

            // 等待删除完成
            await deleteTask;
        }

        private void ShowDeleteReport(int successCount, int failedCount, List<string> errors)
        {
            // 从列表中移除已删除的文件
            var itemsToRemove = _lvFiles.CheckedItems.Cast<ListViewItem>()
                .Where(item => item.Checked)
                .ToList();

            _lvFiles.BeginUpdate();
            foreach (var item in itemsToRemove)
            {
                _lvFiles.Items.Remove(item);
            }
            _lvFiles.EndUpdate();

            if (failedCount == 0 && successCount > 0)
            {
                MessageBox.Show($"已成功将 {successCount} 个文件移动至系统回收站。", "清理完成", 
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else if (errors.Count > 0)
            {
                var errorMsg = string.Join("\n", errors.Take(5));
                if (errors.Count > 5)
                    errorMsg += $"\n... 以及其他 {errors.Count - 5} 个错误";

                MessageBox.Show($"成功：{successCount} 个\n失败：{failedCount} 个\n\n失败详情:\n{errorMsg}", 
                    "部分失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            _lblSelection.Text = "";
        }

        private void LvFiles_SelectedIndexChanged(object? sender, EventArgs e)
        {
            UpdateSelectionInfo();
        }

        private void UpdateSelectionInfo()
        {
            var selectedCount = _lvFiles.CheckedItems.Count;
            long totalSize = 0;

            foreach (ListViewItem item in _lvFiles.CheckedItems)
            {
                if (item.Tag is Core.FileInfo fileInfo)
                {
                    totalSize += fileInfo.Size;
                }
            }

            _lblSelection.Text = $"已选中：{selectedCount} 个文件 ({FormatFileSize(totalSize)})";
        }

        private void LvFiles_MouseClick(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                var hitTest = _lvFiles.HitTest(e.Location);
                if (hitTest.Item != null)
                {
                    if (!_lvFiles.SelectedItems.Contains(hitTest.Item))
                    {
                        _lvFiles.SelectedItems.Clear();
                        hitTest.Item.Selected = true;
                    }
                    _contextMenu.Show(_lvFiles, e.Location);
                }
            }
        }

        private void LvFiles_ColumnClick(object? sender, ColumnClickEventArgs e)
        {
            // 简单的列排序实现
            var comparer = new ListViewItemComparer(e.Column);
            _lvFiles.ListViewItemSorter = comparer;
        }

        private void OpenFileLocation_Click(object? sender, EventArgs e)
        {
            if (_lvFiles.SelectedItems.Count > 0 && _lvFiles.SelectedItems[0].Tag is Core.FileInfo fileInfo)
            {
                try
                {
                    var folder = Path.GetDirectoryName(fileInfo.Path);
                    if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                    {
                        Process.Start("explorer.exe", folder);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"无法打开文件夹：{ex.Message}", "错误", 
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void MarkAsOriginal_Click(object? sender, EventArgs e)
        {
            foreach (ListViewItem item in _lvFiles.SelectedItems)
            {
                item.SubItems[1].Text = "保留";
                item.ForeColor = Color.FromArgb(39, 174, 96);
                if (item.Tag is Core.FileInfo fileInfo)
                {
                    fileInfo.Status = "保留";
                    fileInfo.IsDuplicate = false;
                }
            }
        }

        private void MarkAsDuplicate_Click(object? sender, EventArgs e)
        {
            foreach (ListViewItem item in _lvFiles.SelectedItems)
            {
                item.SubItems[1].Text = "重复";
                item.ForeColor = Color.FromArgb(231, 76, 60);
                if (item.Tag is Core.FileInfo fileInfo)
                {
                    fileInfo.Status = "重复";
                    fileInfo.IsDuplicate = true;
                }
            }
        }

        private static string FormatFileSize(long size)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double s = size;
            int unitIndex = 0;

            while (s >= 1024 && unitIndex < units.Length - 1)
            {
                s /= 1024;
                unitIndex++;
            }

            return $"{s:F2} {units[unitIndex]}";
        }

        private static string? GetDefaultWeChatPath()
        {
            // Windows 默认微信文件路径
            var documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var wechatPath = Path.Combine(documentsPath, "WeChat Files");

            if (Directory.Exists(wechatPath))
            {
                return wechatPath;
            }

            return null;
        }
    }

    /// <summary>
    /// 列表视图排序器
    /// </summary>
    internal class ListViewItemComparer : IComparer<ListViewItem>
    {
        private readonly int _column;
        private bool _ascending = true;

        public ListViewItemComparer(int column)
        {
            _column = column;
        }

        public int Compare(ListViewItem? x, ListViewItem? y)
        {
            if (x == null || y == null) return 0;

            _ascending = !_ascending;
            string a = x.SubItems[_column].Text;
            string b = y.SubItems[_column].Text;

            // 尝试按数字排序
            if (long.TryParse(a, out var numA) && long.TryParse(b, out var numB))
            {
                return _ascending ? numA.CompareTo(numB) : numB.CompareTo(numA);
            }

            // 尝试按文件大小排序
            if (_column == 3) // 大小列
            {
                var sizeA = ParseFileSize(a);
                var sizeB = ParseFileSize(b);
                return _ascending ? sizeA.CompareTo(sizeB) : sizeB.CompareTo(sizeA);
            }

            // 默认字符串比较
            return _ascending ? string.Compare(a, b, StringComparison.Ordinal) : string.Compare(b, a, StringComparison.Ordinal);
        }

        private static long ParseFileSize(string sizeStr)
        {
            if (double.TryParse(sizeStr.Split(' ')[0], out var value))
            {
                var unit = sizeStr.Split(' ')[1].ToUpper();
                return unit switch
                {
                    "TB" => (long)(value * 1024 * 1024 * 1024 * 1024),
                    "GB" => (long)(value * 1024 * 1024 * 1024),
                    "MB" => (long)(value * 1024 * 1024),
                    "KB" => (long)(value * 1024),
                    _ => (long)value
                };
            }
            return 0;
        }
    }
}
