# WxCleanerNet - 微信重复文件清理工具 (.NET WinForm 版本)

WxCleanerNet 是一款使用 .NET 8.0 WinForm 开发的微信重复文件清理工具，基于原 Python 版本的 WxCleaner 重构而成。它能够高效扫描指定目录，通过智能哈希算法快速识别重复文件，并提供可视化的清理界面，帮助用户安全释放磁盘空间。

## ✨ 核心功能

*   **智能三级扫描**: 采用 "文件大小初筛 → 头部哈希 (Partial Hash) → 全量哈希 (Full Hash)" 策略，极大降低磁盘 I/O，极速识别重复文件，确保 100% 准确率。
*   **快速删除**: 使用多线程并发删除（最多 10 个并行线程），大幅提升清理速度。
*   **可视化预览与排序**: 清晰展示重复文件的序号、状态、路径、大小、修改时间，支持点击表头多维度排序，支持右键直接在系统文件管理器中打开文件位置。
*   **智能标记**: 扫描完成后自动标记建议删除的重复项（默认保留路径较短的文件），支持一键全选。
*   **安全清理**: 
    *   文件通过 Microsoft.VisualBasic.FileIO 安全移动至 **系统回收站**，防止误删。
    *   删除前提供二次确认与进度对话框，支持随时安全中止。
*   **现代化 UI**: 基于 WinForm 构建的简洁界面，美观易用。

## 🛠️ 技术栈

*   **框架**: .NET 8.0 (Windows Forms)
*   **语言**: C# 12.0
*   **核心特性**: 
    *   `async/await` 异步编程模型
    *   `Parallel.ForEachAsync` 并行处理
    *   SHA256 哈希算法
    *   Microsoft.VisualBasic.FileIO (回收站删除)

## 🚀 快速开始

### 环境要求

*   Windows 10/11
*   .NET 8.0 Runtime 或 SDK

### 方式一：直接运行（需要 .NET SDK）

```bash
cd WxCleanerNet/WxCleanerNet
dotnet run
```

### 方式二：发布为独立可执行文件

```bash
# 发布为单文件 EXE（包含所有依赖）
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o ./publish

# 发布为依赖框架的 EXE（体积更小，需要用户安装 .NET 8.0 Runtime）
dotnet publish -c Release -r win-x64 --self-contained false -o ./publish
```

发布完成后，`./publish` 目录下的 `WxCleanerNet.exe` 即可直接运行。

## 📖 使用指南

1.  **选择路径**:
    *   程序会自动尝试探测并预填 Windows 微信默认文件存储目录（通常在 `文档/WeChat Files`）。
    *   您也可以点击 **"浏览"** 按钮手动选择目标文件夹。

2.  **开始扫描**: 点击 **"开始扫描"**，程序将在后台异步分析目录下的所有文件并实时显示进度。
    *   第一阶段：按文件大小筛选（排除唯一大小的文件）
    *   第二阶段：计算头部哈希（前 1024 字节）
    *   第三阶段：全量哈希校验（SHA256）

3.  **查看结果**: 扫描完成后，列表中会显示所有发现的重复文件组。
    *   **绿色**: 建议保留的文件（通常是路径最短的）
    *   **红色**: 建议删除的重复副本
    *   可通过右键菜单打开文件所在位置确认内容

4.  **执行清理**: 
    *   可点击 **"全选重复项"** 或手动勾选/调整勾选状态
    *   确认无误后，点击 **"移至回收站"**
    *   在二次确认弹窗中点击确认，系统将安全地把选中的文件移动到回收站
    *   删除过程中可随时点击 **"停止清理"** 中止操作

## 📁 项目结构

```
WxCleanerNet/
├── WxCleanerNet/
│   ├── Core/
│   │   └── FileOperations.cs      # 核心文件操作（扫描器、删除器）
│   ├── Forms/
│   │   ├── MainForm.cs            # 主窗体
│   │   └── DeleteProgressForm.cs  # 删除进度对话框
│   ├── Program.cs                 # 程序入口
│   └── WxCleanerNet.csproj        # 项目文件
└── README.md
```

## ⚡ 性能优化

相比 Python 版本，.NET 版本在以下方面进行了优化：

1.  **多线程扫描**: 使用 `async/await` 异步模式，UI 响应更流畅
2.  **并行删除**: 使用 `Parallel.ForEachAsync` 实现最多 10 个并发删除线程
3.  **内存效率**: 使用 `Span<T>` 和流式处理减少内存占用
4.  **原生性能**: .NET JIT 编译带来更快的执行速度

## ⚠️ 免责声明

本工具旨在帮助用户管理和清理冗余文件，虽然提供了安全删除机制（移至系统回收站），但建议在执行大规模清理前**务必确认文件内容与重要程度**。作者不对因误操作或第三方软件冲突导致的任何数据丢失承担责任。

## 📄 许可证

本项目采用 MIT 许可证。

## 🔗 原始项目

本项目基于 [WxCleaner](https://github.com/yqxie1991/WxCleaner) 重构，感谢原作者的贡献。
