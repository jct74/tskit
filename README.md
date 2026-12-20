# tskit

Windows game-launcher automation suite built with zero external dependencies (built-in .NET 4 `csc.exe` + AutoIt3 `Aut2exe.exe`).

## Components

- **`tscoordinator.exe`** (`src/TsCoordinator/`) — Intuitive GUI recorder for capturing screen coordinates, delta timestamps, active window focus steps, `{placeholderX}` (`F9`), and `[keyevent-X]` (`F10`) markers with a click-through live HUD, outputting `tsinfo.json`.
- **`tsbuilder.exe`** (`src/TsBuilder/`) — GUI project editor for importing `tsinfo.json`, managing `.tsproj` projects, editing procedure steps and dynamic per-PC parameter tables (CSV import/export), and compiling a **single self-contained AutoIt3 binary per game** (`ts-<game>.exe` and debug `bugts-<game>.exe`).
- **`tscrypt.exe`** (`src/TsCrypt/`) — Built-in `git-crypt`-style transparent Git filter (AES-256-CBC + HMAC-SHA256 with deterministic synthetic IV). Keeps `.fardo`, `.aiproj`, `.tsproj`, `.csv`, `*tsinfo.json`, and `brain-backup/` files readable in plaintext locally while storing encrypted blobs in Git/GitHub.
- **`brain-backup/`** — `tscrypt`-encrypted backup of the Antigravity conversation context and subagent logs for cross-system continuation (see [brain-backup/README.md](brain-backup/README.md)).

## Build

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
# or double-click build.bat
```

Outputs are written to `dist/` (gitignored):
- `dist\tscoordinator.exe`
- `dist\tsbuilder.exe`
- `dist\tscrypt.exe`

## Encrypted Config Files (`tscrypt`)

Credential-bearing files stay **plaintext on your local disk** and are **transparently encrypted** on commit/push. The master key is stored **outside the repository** (never commit `*.key` files).

### Unlock on a new machine

```powershell
git clone https://github.com/jct74/tskit.git
cd tskit
.\build.bat
.\dist\tscrypt.exe unlock C:\path\to\tskit-git-crypt.key
```

### Verify encryption before pushing

```powershell
.\dist\tscrypt.exe verify-staged
```

A local `.git/hooks/pre-commit` hook also runs `tscrypt.exe verify-staged` automatically before every commit.

## Hotkeys Quick Reference

### `tscoordinator.exe` (Capture)
- `Ctrl+Alt+Q` — Stop capture
- `F8` — Pause / Resume
- `F9` — Insert `{placeholderX}` marker
- `F10` — Insert `[keyevent-X]` marker
- `F6` — Insert explicit `sleep` marker
- `F7` — Capture active foreground window (`win_wait_activate`)

### `ts-<game>.exe` / `bugts-<game>.exe` (Playback)
- `Pause` (fallback `Ctrl+Pause`) — Emergency abort (releases `BlockInput(0)`)
