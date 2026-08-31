using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace WxCleanerNet.Core
{
    /// <summary>
    /// 文件信息类
    /// </summary>
    public class FileInfo
    {
        public string Path { get; set; } = string.Empty;
        public long Size { get; set; }
        public DateTime ModifiedTime { get; set; }
        public bool IsDuplicate { get; set; }
        public string Status { get; set; } = "待扫描";
    }

    /// <summary>
    /// 重复文件组
    /// </summary>
    public class DuplicateGroup
    {
        public string Hash { get; set; } = string.Empty;
        public List<FileInfo> Files { get; set; } = new();
    }

    /// <summary>
    /// 扫描进度事件参数
    /// </summary>
    public class ScanProgressEventArgs : EventArgs
    {
        public int Current { get; set; }
        public int Total { get; set; }
        public string StatusText { get; set; } = string.Empty;
        public int ProgressPercent { get; set; }
    }

    /// <summary>
    /// 删除进度事件参数
    /// </summary>
    public class DeleteProgressEventArgs : EventArgs
    {
        public int Processed { get; set; }
        public int Total { get; set; }
        public string CurrentFile { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string? ErrorMessage { get; set; }
    }

    /// <summary>
    /// 文件扫描器 - 实现智能三级扫描策略
    /// </summary>
    public class FileScanner
    {
        private CancellationTokenSource? _cancellationTokenSource;

        /// <summary>
        /// 扫描进度变化事件
        /// </summary>
        public event EventHandler<ScanProgressEventArgs>? ProgressChanged;

        /// <summary>
        /// 扫描完成事件
        /// </summary>
        public event EventHandler<List<DuplicateGroup>>? ScanCompleted;

        /// <summary>
        /// 扫描错误事件
        /// </summary>
        public event EventHandler<string>? ScanError;

        /// <summary>
        /// 计算文件哈希值
        /// </summary>
        /// <param name="filePath">文件路径</param>
        /// <param name="partial">是否只计算部分哈希（前 1024 字节）</param>
        /// <returns>SHA256 哈希值，失败返回 null</returns>
        public static string? CalculateHash(string filePath, bool partial = false)
        {
            try
            {
                using var sha256 = SHA256.Create();
                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                
                if (partial)
                {
                    var buffer = new byte[1024];
                    var bytesRead = stream.Read(buffer, 0, buffer.Length);
                    return Convert.ToHexString(sha256.ComputeHash(buffer, 0, bytesRead)).ToLower();
                }
                else
                {
                    var hash = sha256.ComputeHash(stream);
                    return Convert.ToHexString(hash).ToLower();
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 异步扫描目录查找重复文件
        /// </summary>
        /// <param name="scanPath">扫描路径</param>
        /// <param name="cancellationToken">取消令牌</param>
        /// <returns>重复文件组列表</returns>
        public async Task<List<DuplicateGroup>> ScanAsync(string scanPath, CancellationToken cancellationToken = default)
        {
            _cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var ct = _cancellationTokenSource.Token;

            try
            {
                // 0. 预扫描：统计文件总数
                OnProgressChanged(new ScanProgressEventArgs 
                { 
                    Current = 0, 
                    Total = 0, 
                    StatusText = "正在统计文件总数...",
                    ProgressPercent = 0
                });

                var allFiles = Directory.GetFiles(scanPath, "*.*", SearchOption.AllDirectories)
                    .Where(f => new FileInfo(f).Length > 0)
                    .ToArray();

                int totalFiles = allFiles.Length;
                
                if (totalFiles == 0)
                {
                    OnProgressChanged(new ScanProgressEventArgs 
                    { 
                        StatusText = "未找到任何文件",
                        ProgressPercent = 100
                    });
                    return new List<DuplicateGroup>();
                }

                OnProgressChanged(new ScanProgressEventArgs 
                { 
                    Current = 0, 
                    Total = totalFiles, 
                    StatusText = $"共找到 {totalFiles} 个文件，开始分析...",
                    ProgressPercent = 0
                });

                // 1. 按大小对文件进行初步分组
                var sizeGroups = new Dictionary<long, List<string>>();
                int processedCount = 0;

                foreach (var filePath in allFiles)
                {
                    ct.ThrowIfCancellationRequested();
                    
                    try
                    {
                        var fileInfo = new FileInfo(filePath);
                        long size = fileInfo.Length;
                        
                        if (!sizeGroups.ContainsKey(size))
                            sizeGroups[size] = new List<string>();
                        
                        sizeGroups[size].Add(filePath);
                    }
                    catch
                    {
                        // 忽略无法访问的文件
                    }

                    processedCount++;
                    if (processedCount % 100 == 0)
                    {
                        OnProgressChanged(new ScanProgressEventArgs 
                        { 
                            Current = processedCount, 
                            Total = totalFiles, 
                            StatusText = "正在按大小筛选...",
                            ProgressPercent = (int)((double)processedCount / totalFiles * 50)
                        });
                    }
                }

                // 2. 对大小相同的文件，计算头部哈希 (Partial Hash)
                var partialHashGroups = new Dictionary<string, List<string>>();
                int potentialDuplicatesCount = sizeGroups.Values.Where(g => g.Count > 1).Sum(g => g.Count);
                int currentHashProcessed = 0;

                foreach (var group in sizeGroups.Where(g => g.Value.Count > 1))
                {
                    foreach (var filePath in group.Value)
                    {
                        ct.ThrowIfCancellationRequested();
                        
                        var hash = CalculateHash(filePath, partial: true);
                        if (!string.IsNullOrEmpty(hash))
                        {
                            var key = $"{group.Key}_{hash}";
                            if (!partialHashGroups.ContainsKey(key))
                                partialHashGroups[key] = new List<string>();
                            
                            partialHashGroups[key].Add(filePath);
                        }

                        currentHashProcessed++;
                        if (currentHashProcessed % 10 == 0)
                        {
                            int progress = 50 + (int)(25.0 * currentHashProcessed / Math.Max(1, potentialDuplicatesCount));
                            OnProgressChanged(new ScanProgressEventArgs 
                            { 
                                Current = currentHashProcessed, 
                                Total = potentialDuplicatesCount, 
                                StatusText = "正在计算头部哈希...",
                                ProgressPercent = progress
                            });
                        }
                    }
                }

                // 3. 对头部哈希相同的文件，计算全量哈希 (Full Hash)
                var duplicates = new Dictionary<string, List<string>>();
                int potentialFullHashCount = partialHashGroups.Values.Where(g => g.Count > 1).Sum(g => g.Count);
                int currentFullHashProcessed = 0;

                foreach (var group in partialHashGroups.Where(g => g.Value.Count > 1))
                {
                    foreach (var filePath in group.Value)
                    {
                        ct.ThrowIfCancellationRequested();
                        
                        var hash = CalculateHash(filePath, partial: false);
                        if (!string.IsNullOrEmpty(hash))
                        {
                            if (!duplicates.ContainsKey(hash))
                                duplicates[hash] = new List<string>();
                            
                            duplicates[hash].Add(filePath);
                        }

                        currentFullHashProcessed++;
                        int progress = 75 + (int)(25.0 * currentFullHashProcessed / Math.Max(1, potentialFullHashCount));
                        OnProgressChanged(new ScanProgressEventArgs 
                        { 
                            Current = currentFullHashProcessed, 
                            Total = potentialFullHashCount, 
                            StatusText = "正在进行全量校验...",
                            ProgressPercent = progress
                        });
                    }
                }

                // 4. 过滤掉没有重复的文件并转换为结果格式
                var result = new List<DuplicateGroup>();
                foreach (var kvp in duplicates.Where(kvp => kvp.Value.Count > 1))
                {
                    var group = new DuplicateGroup
                    {
                        Hash = kvp.Key,
                        Files = kvp.Value.Select(path =>
                        {
                            var fileInfo = new FileInfo(path);
                            return new Core.FileInfo
                            {
                                Path = path,
                                Size = fileInfo.Length,
                                ModifiedTime = fileInfo.LastWriteTime,
                                IsDuplicate = false, // 初始标记为非重复
                                Status = "待处理"
                            };
                        }).ToList()
                    };

                    // 策略：保留路径最短的文件
                    group.Files.Sort((a, b) => a.Path.Length.CompareTo(b.Path.Length));
                    
                    // 标记第一个为保留，其余为重复
                    if (group.Files.Count > 0)
                    {
                        group.Files[0].Status = "保留";
                        for (int i = 1; i < group.Files.Count; i++)
                        {
                            group.Files[i].IsDuplicate = true;
                            group.Files[i].Status = "重复";
                        }
                    }

                    result.Add(group);
                }

                OnProgressChanged(new ScanProgressEventArgs 
                { 
                    StatusText = $"扫描完成！找到 {result.Count} 组重复文件",
                    ProgressPercent = 100
                });

                ScanCompleted?.Invoke(this, result);
                return result;
            }
            catch (OperationCanceledException)
            {
                OnProgressChanged(new ScanProgressEventArgs 
                { 
                    StatusText = "扫描已取消",
                    ProgressPercent = 0
                });
                return new List<DuplicateGroup>();
            }
            catch (Exception ex)
            {
                ScanError?.Invoke(this, ex.Message);
                return new List<DuplicateGroup>();
            }
        }

        /// <summary>
        /// 取消扫描
        /// </summary>
        public void CancelScan()
        {
            _cancellationTokenSource?.Cancel();
        }

        protected virtual void OnProgressChanged(ScanProgressEventArgs e)
        {
            ProgressChanged?.Invoke(this, e);
        }
    }

    /// <summary>
    /// 文件删除器 - 支持安全删除到回收站
    /// </summary>
    public class FileDeleter
    {
        private CancellationTokenSource? _cancellationTokenSource;

        public event EventHandler<DeleteProgressEventArgs>? ProgressChanged;
        public event EventHandler<(int success, int failed, List<string> errors)>? DeleteCompleted;

        /// <summary>
        /// 异步删除文件到回收站
        /// </summary>
        /// <param name="files">要删除的文件路径列表</param>
        /// <param name="cancellationToken">取消令牌</param>
        public async Task DeleteToRecycleBinAsync(List<string> files, CancellationToken cancellationToken = default)
        {
            _cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var ct = _cancellationTokenSource.Token;

            int successCount = 0;
            int failedCount = 0;
            var errors = new List<string>();

            try
            {
                int total = files.Count;
                int processed = 0;

                // 使用并行处理提高删除速度
                var options = new ParallelOptions
                {
                    CancellationToken = ct,
                    MaxDegreeOfParallelism = 10 // 最多 10 个并发线程
                };

                await Parallel.ForEachAsync(files, options, async (filePath, token) =>
                {
                    token.ThrowIfCancellationRequested();

                    try
                    {
                        // .NET 6+ 支持直接删除到回收站
                        Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
                            filePath,
                            Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                            Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,
                            Microsoft.VisualBasic.FileIO.UICancelOption.DoNothing);

                        Interlocked.Increment(ref successCount);
                        
                        ProgressChanged?.Invoke(this, new DeleteProgressEventArgs
                        {
                            Processed = Interlocked.Increment(ref processed),
                            Total = total,
                            CurrentFile = Path.GetFileName(filePath),
                            Success = true
                        });
                    }
                    catch (Exception ex)
                    {
                        Interlocked.Increment(ref failedCount);
                        errors.Add($"{Path.GetFileName(filePath)}: {ex.Message}");
                        
                        ProgressChanged?.Invoke(this, new DeleteProgressEventArgs
                        {
                            Processed = Interlocked.Increment(ref processed),
                            Total = total,
                            CurrentFile = Path.GetFileName(filePath),
                            Success = false,
                            ErrorMessage = ex.Message
                        });
                    }
                });

                DeleteCompleted?.Invoke(this, (successCount, failedCount, errors));
            }
            catch (OperationCanceledException)
            {
                DeleteCompleted?.Invoke(this, (successCount, failedCount, errors));
            }
            catch (Exception ex)
            {
                errors.Add($"删除过程出错：{ex.Message}");
                DeleteCompleted?.Invoke(this, (successCount, failedCount, errors));
            }
        }

        /// <summary>
        /// 取消删除
        /// </summary>
        public void CancelDelete()
        {
            _cancellationTokenSource?.Cancel();
        }
    }
}
