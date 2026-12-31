# ChatDesk

[简体中文](README.md) · **English**

Search, read, and back up local **Codex** and **Claude Code** conversations. To read old chats elsewhere, bring the ChatDesk build for that system and a backup ZIP. No restore or client sign-in is required.

## Download v2.2.0

[Release notes](https://github.com/pinzi/ChatDesk/releases/tag/v2.2.0) · [SHA256SUMS.txt](https://github.com/pinzi/ChatDesk/releases/download/v2.2.0/SHA256SUMS.txt)

Choose the file for your operating system and processor. All four builds include the .NET runtime. No SDK is required. The desktop UI is in Simplified Chinese; this guide includes the Chinese button labels.

| Platform | Download | Launch |
| --- | --- | --- |
| Windows x64 | [ChatDesk.exe](https://github.com/pinzi/ChatDesk/releases/download/v2.2.0/ChatDesk.exe) | Double-click the executable |
| Windows x64 · portable | [ChatDesk-2.2.0-win-x64.zip](https://github.com/pinzi/ChatDesk/releases/download/v2.2.0/ChatDesk-2.2.0-win-x64.zip) | Extract and run `ChatDesk.exe` (includes a Chinese guide) |
| Linux x64 | [ChatDesk-2.2.0-linux-x64.tar.gz](https://github.com/pinzi/ChatDesk/releases/download/v2.2.0/ChatDesk-2.2.0-linux-x64.tar.gz) | Extract and run `./ChatDesk` in a terminal |
| macOS · Apple silicon | [ChatDesk-2.2.0-osx-arm64.tar.gz](https://github.com/pinzi/ChatDesk/releases/download/v2.2.0/ChatDesk-2.2.0-osx-arm64.tar.gz) | Extract and run `./ChatDesk` in a terminal |
| macOS · Intel | [ChatDesk-2.2.0-osx-x64.tar.gz](https://github.com/pinzi/ChatDesk/releases/download/v2.2.0/ChatDesk-2.2.0-osx-x64.tar.gz) | Extract and run `./ChatDesk` in a terminal |

The Windows build has been tested locally. The Linux and macOS builds were cross-compiled and checked for the correct CPU architecture, but have not yet been run on those systems. Linux needs a graphical desktop, native graphics dependencies and a font with Chinese glyphs. The Windows executable is unsigned. The macOS downloads contain standalone executables, not notarized `.app` bundles.

**Upgrading from v1:** Open existing ZIPs directly without converting or restoring them. New backups default to `~/ChatDesk/backups`. You can choose another directory in New backup (新建备份). Existing files are not moved.

![ChatDesk v2.1.0 with search and filters on the left and a conversation on the right](docs/preview.png)

*The screenshot uses fictional conversations and projects.*

## Quick start

- **Search local conversations:** ChatDesk reads both sources at startup. Choose All (全部), Codex, or Claude Code. Search by title, project path, session ID, or message text.
- **Read a backup:** Select Open backup (打开备份) and choose a ZIP created by ChatDesk or the legacy ClaudeBackup tool. After verification, ChatDesk reads the archive directly without writing to the clients’ directories.
- **Return to local data:** Select Local records (本机记录). Select text to copy an excerpt, or use Copy conversation (复制对话) to copy the visible conversation text.
- **Copy the resume command:** Select a conversation with a valid session ID, click 复制命令, then paste the command into a terminal in the project folder. You can also copy from a ZIP preview, but restore the session locally before running the command.
- **Resume a conversation (Windows):** Select a local conversation and click 进入对话 at the top right. ChatDesk opens a new CMD window in the original project folder and launches Codex or Claude Code with the selected session ID. Install the corresponding CLI on your `PATH` first. If the folder is unavailable, choose its new location. Restore ZIP records locally before resuming them.

| Shortcut | Action |
| --- | --- |
| `Ctrl+F` (`⌘+F` on macOS) | Focus the search box |
| `F3` / `Shift+F3` | Next / previous message, restricted to matches when the search finds message text |
| `F5` | Reload local records or the open ZIP |

**Updated reader (v2.2.0):** Your messages appear on the right and AI replies on the left. Previous (上一条) and Next (下一条) cycle through messages, or just matches when a search finds message text.

- **Copy one message:** Click 复制 in a message bubble to copy just its original Markdown.
- **Entire conversation:** Use 复制对话 to copy the Markdown transcript or the top 导出 button to save all readable messages, even during a search.
- **One AI reply:** Click 导出 in the reply bubble. The export excludes the conversation title, prompts and other messages. Markdown saves only the original reply text.
- **Formats:** Markdown (`.md`), PDF (`.pdf`), editable Word document (`.docx`) and standalone HTML (`.html`). No Office installation is required. Embedded fonts can make PDFs large.
- Export from local records or ZIP previews. Exported documents cannot restore sessions. Check for sensitive content before sharing.

Headings, lists, quotes, code and tables render inline. The reader filters out tool calls, does not execute HTML and never loads external images. **Backups preserve the original session files**, not just the text shown in the reader.

## Create a backup

Pause active conversations to avoid changes during backup. Select New backup (新建备份), choose a scope and destination, then select Start backup (开始备份). The default location is `~/ChatDesk/backups`. Each ZIP is verified file by file with SHA-256. Older ZIPs beside the v1 executable are not moved; use Open backup to read them.

| Scope | Filename | Sources |
| --- | --- | --- |
| All (全部, default) | `ChatDesk-*.zip` | Codex and Claude Code |
| Codex only (仅 Codex) | `Codex-*.zip` | Codex |
| Claude Code only (仅 Claude Code) | `Claude-*.zip` | Claude Code |

Backups include **all supported local records for the selected sources**, regardless of search results, the active tab, or the ZIP being previewed.

> [!WARNING]
> ZIP files are **not encrypted**. Raw messages, pasted text, and tool output can contain code, secrets, or personal information. Use encrypted storage and never commit real backups to GitHub. The checksum manifest detects corruption but does not authenticate the archive’s origin.

## Migrate and restore

Open a ZIP to read it. To write records back into client directories:

1. Close the relevant clients and editor sessions on the destination PC. Back up its existing records first.
2. Open a trusted ZIP, review its contents, and select Restore archive (恢复此包). Restoration applies to the **entire archive**. Use a single-source backup to migrate only one client.
3. For relocated Claude Code projects, select one project or map a parent directory, such as `D:\Projects` to `/Users/demo/Code`. The old path can use Windows or Unix syntax. Use a native absolute path for the new location and review the mapping before proceeding.
4. Review destination paths and conflict counts before confirming. Select Local records (本机记录) to check the result. Keep the original backup until you have verified the migration.

**Merge behavior:** Missing files are added. Identical files are skipped. If a session file has the same name but different contents, the local copy wins. Input history is appended with exact-line deduplication. Existing Codex session IDs keep their local titles. An interrupted restore does not roll back completed writes; fix the problem and retry.

**Limits:** Path mapping changes only Claude Code project storage directories. It does not rewrite messages or Codex working paths. ChatDesk does not rebuild client databases or move project source trees. Resuming a restored conversation in its original client depends on the client version, index, and project location.

## Data coverage

| Source | Default directory | Override | Included data |
| --- | --- | --- | --- |
| Codex | `~/.codex` | `CODEX_HOME` | Rollout JSONL files in `sessions` and `archived_sessions`, `history.jsonl`, and `session_index.jsonl` |
| Claude Code | `~/.claude` | `CLAUDE_CONFIG_DIR` | Project sessions, Markdown memory, associated subagent records, tool results, images, input history, and text from the paste cache |

Client login files, API key configuration files, SQLite databases, and project source directories are excluded. If conversations are missing, check the directory overrides and restart ChatDesk.

## Development and feedback

**Run from source:** Install an SDK that supports .NET 10. Run this command from the project root. The first build restores NuGet packages. The app runs offline.

```sh
dotnet run --project ChatDesk.csproj -c Release
```

**Publish a self-contained executable:** Set both occurrences of `win-x64` to the desired runtime identifier: `win-x64`, `linux-x64`, `osx-arm64`, or `osx-x64`. The output includes the .NET runtime.

```sh
dotnet publish ChatDesk.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o artifacts/win-x64
```

| File | Responsibility |
| --- | --- |
| [MainWindow.axaml](MainWindow.axaml) · [MainWindow.axaml.cs](MainWindow.axaml.cs) · [Dialogs.cs](Dialogs.cs) | Desktop UI, search controls, backup and restore dialogs |
| [Conversations.cs](Conversations.cs) | Local and ZIP readers, conversation parsers |
| [MarkdownMessage.cs](MarkdownMessage.cs) | Offline Markdown rendering with Markdig and native controls |
| [ConversationExport.cs](ConversationExport.cs) · [ConversationPdf.cs](ConversationPdf.cs) | Multi-format exports of a conversation or a single AI reply |
| [SessionLauncher.cs](SessionLauncher.cs) | Resume command formatting and Windows CMD launch |
| [ClaudeBackup.cs](ClaudeBackup.cs) | File selection, archiving, verification, and restore |
| [ChatDesk.csproj](ChatDesk.csproj) · [Program.cs](Program.cs) | SDK project and cross-platform entry point |

When reporting a parsing or restore issue, include your OS, CPU architecture, client versions, reproduction steps, and a minimal redacted example. Do not attach real conversations or full backup archives.

ChatDesk is an independent project and is not an official OpenAI or Anthropic product.
