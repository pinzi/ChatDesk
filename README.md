# ChatDesk · AI对话档案

**简体中文** · [English](README.en.md)

集中搜索、阅读和备份 **Codex** 与 **Claude Code** 的本地对话。换电脑后，只需目标系统对应的 ChatDesk 和备份 ZIP 就能查阅旧记录，无需先恢复或登录原客户端。

## 下载 v2.2.0

[发布说明](https://github.com/pinzi/ChatDesk/releases/tag/v2.2.0) · [SHA256SUMS.txt](https://github.com/pinzi/ChatDesk/releases/download/v2.2.0/SHA256SUMS.txt)

选择与操作系统和处理器匹配的文件。四个版本均内置 .NET 运行时，无需另装 SDK。应用界面为简体中文。

| 平台 | 下载 | 启动方式 |
| --- | --- | --- |
| Windows x64 | [ChatDesk.exe](https://github.com/pinzi/ChatDesk/releases/download/v2.2.0/ChatDesk.exe) | 双击运行 |
| Windows x64 · 便携包 | [ChatDesk-2.2.0-win-x64.zip](https://github.com/pinzi/ChatDesk/releases/download/v2.2.0/ChatDesk-2.2.0-win-x64.zip) | 解压后双击 `ChatDesk.exe`，内含中文使用说明 |
| Linux x64 | [ChatDesk-2.2.0-linux-x64.tar.gz](https://github.com/pinzi/ChatDesk/releases/download/v2.2.0/ChatDesk-2.2.0-linux-x64.tar.gz) | 解压后在终端运行 `./ChatDesk` |
| macOS · Apple 芯片 | [ChatDesk-2.2.0-osx-arm64.tar.gz](https://github.com/pinzi/ChatDesk/releases/download/v2.2.0/ChatDesk-2.2.0-osx-arm64.tar.gz) | 解压后在终端运行 `./ChatDesk` |
| macOS · Intel | [ChatDesk-2.2.0-osx-x64.tar.gz](https://github.com/pinzi/ChatDesk/releases/download/v2.2.0/ChatDesk-2.2.0-osx-x64.tar.gz) | 解压后在终端运行 `./ChatDesk` |

Windows 版已在本机运行测试。Linux 和 macOS 版已交叉编译并核对处理器架构，尚未在对应系统上实机验证。Linux 需要桌面环境、图形依赖和中文字体。Windows 程序未签名，macOS 版本是独立可执行文件，不是已公证的 `.app`。

**从 v1 升级：** 原有 ZIP 可直接打开，不必重新备份或先恢复。新备份默认写入 `~/ChatDesk/backups`，也可在「新建备份」中选择目录。旧文件不会自动移动。

![ChatDesk v2.1.0 主界面：左侧筛选和搜索会话，右侧阅读消息](docs/preview.png)

*截图中的对话和项目均为虚构示例。*

## 快速开始

- **查找本机对话**：启动后自动读取两个来源。选择「全部」「Codex」或「Claude Code」，输入标题、项目路径、会话 ID 或消息关键词。
- **查看旧备份**：点击「打开备份」，选择 ChatDesk 或旧版 ClaudeBackup 生成的 ZIP。校验通过后直接预览，不向客户端目录写入文件。
- **回到当前记录**：点击「本机记录」。可以选中部分文字复制，也可以用「复制对话」复制整段可读消息。
- **复制恢复命令**：选中有效会话后，点击「复制命令」，在对应项目目录的终端中粘贴运行。ZIP 预览也可复制命令，但运行前需先将会话恢复到本机。
- **进入对话（Windows）**：在「本机记录」选中对话，点击右上角「进入对话」。ChatDesk 会在原项目目录打开新的 CMD 窗口，按会话 ID 启动 Codex 或 Claude Code。请先安装对应客户端并加入 `PATH`。原目录不可用时可重新选择；ZIP 中的对话需先恢复到本机。

| 快捷键 | 操作 |
| --- | --- |
| `Ctrl+F`（macOS：`⌘+F`） | 聚焦搜索框 |
| `F3` / `Shift+F3` | 下一条 / 上一条；搜索命中正文时在匹配消息间跳转 |
| `F5` | 重新读取本机记录或当前 ZIP |

**新版阅读器（v2.2.0）**：用户消息在右侧，AI 回复在左侧。「上一条」「下一条」默认逐条循环浏览；搜索命中正文时只在匹配消息间跳转。

- **复制单条**：点击消息气泡右上角的「复制」，只复制该条消息的 Markdown 原文。
- **整段对话**：顶部「复制对话」将整段 Markdown 写入剪贴板；「导出」保存当前对话全部可读消息，不受搜索结果限制。
- **单条 AI 回复**：点击对应回复右上角的「导出」。不附带会话标题、提问或其他消息。选择 Markdown 时仅保存该条回复原文。
- **导出格式**：Markdown（`.md`）、PDF（`.pdf`）、可编辑的 Word 文档（`.docx`）或独立网页（`.html`）。无需安装 Office。PDF 嵌入字体，文件可能较大。
- 本机记录和 ZIP 预览均可导出。导出文档不是备份，不能用于恢复。分享前请检查敏感内容。

消息直接预览 Markdown 标题、列表、引用、代码和表格。阅读器过滤工具调用等事件，不执行 HTML，不加载外部图片。**备份保留原始会话文件**，不只保存阅读器显示的内容。

## 创建备份

暂停正在写入的对话，点击「新建备份」，选择范围和保存目录，再点击「开始备份」。v2 默认保存到当前用户主目录下的 `ChatDesk/backups`，逐文件校验 SHA-256。v1 程序旁的旧 ZIP 不会自动移动，请用「打开备份」直接选择。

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
3. 如果 Claude Code 项目换了位置，选中单个项目并输入新路径，或输入新旧父目录批量映射。例如将 `D:\Projects` 映射到 `/Users/demo/Code`。原目录可用 Windows 或 Unix 格式，新目录须为本机绝对路径。核对映射结果后继续。
4. 核对目标目录和冲突数量，确认写入。完成后点击「本机记录」检查，确认无误前保留原始备份。

**合并规则：** 缺失文件会新增，内容相同则跳过，同名不同内容的会话保留本机版本。输入历史按整行去重追加；Codex 索引保留本机已有会话 ID 的标题。恢复中断不会撤销已写入的文件，可排除问题后重试。

**恢复边界：** 路径映射只改变 Claude Code 项目的存储目录，不改写消息或 Codex 工作路径。ChatDesk 不重建客户端数据库，也不迁移项目源码。原客户端能否直接续聊取决于其版本、索引及项目位置。

## 数据范围

| 来源 | 默认目录 | 目录覆盖变量 | 备份内容 |
| --- | --- | --- | --- |
| Codex | `~/.codex` | `CODEX_HOME` | `sessions` 和 `archived_sessions` 下的 rollout JSONL、`history.jsonl`、`session_index.jsonl` |
| Claude Code | `~/.claude` | `CLAUDE_CONFIG_DIR` | 项目会话、Markdown 记忆、会话关联的子代理记录、工具输出与图片、输入历史和粘贴缓存文本 |

不打包客户端登录配置、API 密钥配置文件、SQLite 数据库或项目源码目录。若找不到记录，请检查环境变量是否指向实际数据目录，重启程序后重新读取。

## 开发与反馈

**从源码运行：** 安装支持 .NET 10 的 SDK，在项目根目录执行。首次构建需还原 NuGet 依赖。使用时无需在线服务。

```sh
dotnet run --project ChatDesk.csproj -c Release
```

**构建独立程序：** 将命令中的两处 `win-x64` 换成目标标识：`win-x64`、`linux-x64`、`osx-arm64` 或 `osx-x64`。输出包含 .NET 运行时，不需要另装 SDK。

```sh
dotnet publish ChatDesk.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o artifacts/win-x64
```

| 文件 | 用途 |
| --- | --- |
| [MainWindow.axaml](MainWindow.axaml) · [MainWindow.axaml.cs](MainWindow.axaml.cs) · [Dialogs.cs](Dialogs.cs) | 桌面界面、搜索交互、备份与恢复对话框 |
| [Conversations.cs](Conversations.cs) | 读取本机会话与 ZIP，解析两种消息格式 |
| [MarkdownMessage.cs](MarkdownMessage.cs) | 使用 Markdig 解析消息，以原生控件离线排版 |
| [ConversationExport.cs](ConversationExport.cs) · [ConversationPdf.cs](ConversationPdf.cs) | 整段对话与单条 AI 回复的多格式导出 |
| [SessionLauncher.cs](SessionLauncher.cs) | 生成恢复命令，在 Windows 上启动 CMD 续聊 |
| [ClaudeBackup.cs](ClaudeBackup.cs) | 文件筛选、归档、校验与恢复 |
| [ChatDesk.csproj](ChatDesk.csproj) · [Program.cs](Program.cs) | SDK 项目和跨平台应用入口 |

反馈解析或恢复问题时，请附上操作系统和架构、客户端版本、复现步骤和脱敏后的最小示例，不要上传真实对话或整个 ZIP。

ChatDesk 是独立开发的工具，非 OpenAI 或 Anthropic 官方产品。
