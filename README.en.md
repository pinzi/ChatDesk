# ChatDesk

[简体中文](README.md) · **English**

Search, read, and back up local **Codex** and **Claude Code** conversations on Windows. To read old chats on another PC, bring `ChatDesk.exe` and a backup ZIP. No restore or client sign-in is required.

![ChatDesk showing a conversation list filtered by source and a message reader](docs/preview.png)

*The screenshot uses fictional conversations. The desktop interface is in Simplified Chinese. This guide includes the Chinese button labels.*

## Quick start

**Requirements:** Windows 10/11 x64, .NET Framework 4.8, and Windows PowerShell. ChatDesk is a C# and WPF application. It does not require Python, Node.js, or an online service.

Download and extract the repository, then run these commands in Windows PowerShell from the project root:

```powershell
.\build.ps1
.\ChatDesk.exe
```

The build script uses the .NET Framework C# compiler included with Windows and embeds the interface in the executable. Keep the executable in a writable folder outside the clients’ data directories.

- **Search local conversations:** ChatDesk reads both sources at startup. Choose All (全部), Codex, or Claude Code. Search by title, project path, session ID, or message text.
- **Read a backup:** Select Open backup (打开备份) and choose a ZIP created by ChatDesk or the legacy ClaudeBackup tool. After verification, ChatDesk reads the archive directly without writing to the clients’ directories.
- **Return to local data:** Select Local records (本机记录). Select text to copy an excerpt, or use Copy conversation (复制对话) to copy the visible conversation text.

| Shortcut | Action |
| --- | --- |
| `Ctrl+F` | Focus the search box |
| `F3` / `Shift+F3` | Go to the next / previous matching message in the current conversation |
| `F5` | Reload local records or the open ZIP |

The reader focuses on user and assistant text. It filters out events such as tool calls and shows placeholders for images. **Backups preserve the original session files**, not just the text shown in the reader.

## Create a backup

Pause active conversations to avoid changes during backup. Select New backup (新建备份), choose a scope, and select Start backup (开始备份). Each run creates one timestamped ZIP in the `backups\` folder beside the executable and verifies each file with SHA-256.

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
3. For relocated Claude Code projects, select a project and enter its new path, or map an old parent directory to a new one, such as `D:\Projects` to `E:\Code`. Skip mapping if paths are unchanged.
4. Review destination paths and conflict counts before confirming. Select Local records (本机记录) to check the result. Keep the original backup until you have verified the migration.

**Merge behavior:** Missing files are added. Identical files are skipped. If a session file has the same name but different contents, the local copy wins. Input history is appended with exact-line deduplication. Existing Codex session IDs keep their local titles. An interrupted restore does not roll back completed writes; fix the problem and retry.

**Limits:** Path mapping changes only Claude Code project storage directories. It does not rewrite messages or Codex working paths. ChatDesk does not rebuild client databases or move project source trees. Resuming a restored conversation in its original client depends on the client version, index, and project location.

## Data coverage

| Source | Default directory | Override | Included data |
| --- | --- | --- | --- |
| Codex | `%USERPROFILE%\.codex` | `CODEX_HOME` | Rollout JSONL files in `sessions` and `archived_sessions`, `history.jsonl`, and `session_index.jsonl` |
| Claude Code | `%USERPROFILE%\.claude` | `CLAUDE_CONFIG_DIR` | Project sessions, Markdown memory, associated subagent records, tool results, images, input history, and text from the paste cache |

Client login files, API key configuration files, SQLite databases, and project source directories are excluded. If conversations are missing, check the directory overrides and restart ChatDesk.

## Development and feedback

| File | Responsibility |
| --- | --- |
| [ChatDesk.xaml](ChatDesk.xaml) · [ChatDesk.cs](ChatDesk.cs) | Desktop UI, search controls, backup and restore dialogs |
| [Conversations.cs](Conversations.cs) | Local and ZIP readers, conversation parsers |
| [ClaudeBackup.cs](ClaudeBackup.cs) | File selection, archiving, verification, and restore |
| [build.ps1](build.ps1) | Windows x64 build script |

When reporting a parsing or restore issue, include your Windows and client versions, reproduction steps, and a minimal redacted example. Do not attach real conversations or full backup archives.

ChatDesk is an independent project and is not an official OpenAI or Anthropic product.
