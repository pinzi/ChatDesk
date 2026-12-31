# ChatDesk · 对话档案

**简体中文** · [English](README.en.md)

在 Windows 上集中搜索、阅读和备份 **Codex** 与 **Claude Code** 的本地对话。换电脑后，只带上 `ChatDesk.exe` 和备份 ZIP 就能查阅旧记录，无需先恢复，也无需登录原客户端。

![ChatDesk 主界面：左侧按来源筛选会话，右侧阅读消息](docs/preview.png)

*界面使用模拟数据。应用界面为简体中文，文档提供中英文两版。*

## 快速开始

**运行环境：** Windows 10/11 x64、.NET Framework 4.8、Windows PowerShell。应用使用 C# 和 WPF，不依赖 Python、Node.js 或在线服务。

下载并解压仓库源码，在项目根目录打开 Windows PowerShell：

```powershell
.\build.ps1
.\ChatDesk.exe
```

构建脚本使用 Windows 自带的 .NET Framework C# 编译器，将界面嵌入可执行文件。请将程序放在可写目录中，避免放入客户端的数据目录。

- **查找本机对话**：启动后自动读取两个来源。选择「全部」「Codex」或「Claude Code」，输入标题、项目路径、会话 ID 或消息关键词。
- **查看旧备份**：点击「打开备份」，选择 ChatDesk 或旧版 ClaudeBackup 生成的 ZIP。校验通过后直接预览，不向客户端目录写入文件。
- **回到当前记录**：点击「本机记录」。可以选中部分文字复制，也可以用「复制对话」复制整段可读消息。

| 快捷键 | 操作 |
| --- | --- |
| `Ctrl+F` | 聚焦搜索框 |
| `F3` / `Shift+F3` | 在当前会话的命中消息间前进 / 后退 |
| `F5` | 重新读取本机记录或当前 ZIP |

阅读器主要展示用户和助手的文字，过滤工具调用等事件，用占位符表示图片。**备份保留原始会话文件**，不只保存阅读器显示的内容。

## 创建备份

暂停正在写入的对话，点击「新建备份」，选择范围后点击「开始备份」。每次在可执行文件旁的 `backups\` 目录生成一个带时间戳的 ZIP，并逐文件校验 SHA-256。

| 范围 | 文件名 | 包含的来源 |
| --- | --- | --- |
| 全部（默认） | `ChatDesk-*.zip` | Codex 和 Claude Code |
| 仅 Codex | `Codex-*.zip` | Codex |
| 仅 Claude Code | `Claude-*.zip` | Claude Code |

备份针对**所选来源的全部本机记录**，不受搜索结果、当前标签或正在预览的 ZIP 影响。

> [!WARNING]
> ZIP **未加密**。原始消息、粘贴内容和工具输出可能包含代码、密钥或个人信息。请使用加密存储介质，不要将真实备份提交到 GitHub。包内校验清单可以发现文件损坏，不能证明来源可信。

## 迁移与恢复

如果只想阅读，打开 ZIP 即可。需要把记录写回客户端目录时：

1. 在目标电脑退出相关客户端和编辑器会话，先备份已有记录。
2. 打开来自可信设备的 ZIP，核对内容，点击「恢复此包」。恢复处理**整个包**；只迁移一端时，请使用对应的单独备份。
3. 如果 Claude Code 项目换了位置，选中单个项目并输入新路径，或输入新旧父目录批量映射。例如将 `D:\Projects` 映射到 `E:\Code`。路径未变可直接继续。
4. 核对目标目录和冲突数量，确认写入。完成后点击「本机记录」检查，确认无误前保留原始备份。

**合并规则：** 缺失文件会新增，内容相同则跳过，同名不同内容的会话保留本机版本。输入历史按整行去重追加；Codex 索引保留本机已有会话 ID 的标题。恢复中断不会撤销已写入的文件，可排除问题后重试。

**恢复边界：** 路径映射只改变 Claude Code 项目的存储目录，不改写消息或 Codex 工作路径。ChatDesk 不重建客户端数据库，也不迁移项目源码。原客户端能否直接续聊取决于其版本、索引及项目位置。

## 数据范围

| 来源 | 默认目录 | 目录覆盖变量 | 备份内容 |
| --- | --- | --- | --- |
| Codex | `%USERPROFILE%\.codex` | `CODEX_HOME` | `sessions` 和 `archived_sessions` 下的 rollout JSONL、`history.jsonl`、`session_index.jsonl` |
| Claude Code | `%USERPROFILE%\.claude` | `CLAUDE_CONFIG_DIR` | 项目会话、Markdown 记忆、会话关联的子代理记录、工具输出与图片、输入历史和粘贴缓存文本 |

不打包客户端登录配置、API 密钥配置文件、SQLite 数据库或项目源码目录。若找不到记录，请检查环境变量是否指向实际数据目录，重启程序后重新读取。

## 开发与反馈

| 文件 | 用途 |
| --- | --- |
| [ChatDesk.xaml](ChatDesk.xaml) · [ChatDesk.cs](ChatDesk.cs) | 桌面界面、搜索交互、备份与恢复对话框 |
| [Conversations.cs](Conversations.cs) | 读取本机会话与 ZIP，解析两种消息格式 |
| [ClaudeBackup.cs](ClaudeBackup.cs) | 文件筛选、归档、校验与恢复 |
| [build.ps1](build.ps1) | 构建 Windows x64 可执行文件 |

反馈解析或恢复问题时，请附上 Windows 版本、客户端版本、复现步骤和脱敏后的最小示例，不要上传真实对话或整个 ZIP。

ChatDesk 是独立开发的工具，非 OpenAI 或 Anthropic 官方产品。
