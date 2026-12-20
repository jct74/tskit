# Brain Context Backup (`tskit`)

This folder stores the Antigravity conversation artifacts, transcripts, and subagent logs for continuing this session on another machine.

Because earlier tool outputs read credential-bearing files (`v7-global.fardo`, `CSVCUENTASEA.csv`, etc.), **every file in `brain-backup/` (except this README) is transparently encrypted in Git via `tscrypt` (AES-256-CBC + HMAC-SHA256).**

## Included Conversations
- `55c8f1ed-923c-41c0-896c-76ce0d0b23ce` — Main session (`implementation_plan.md`, `walkthrough.md`, transcripts, messages, step outputs)
- `8cab4c78-4b9f-4299-9f43-515602542cea` — Subagent: `TsCoordinator Builder`
- `9917f503-5c05-45dc-8aa1-3d049708523c` — Subagent: `TsBuilder Builder`

## Restoring Context on Another System
1. Clone the repo and unlock encrypted files with your backup key (`tskit-git-crypt.key`):
   ```powershell
   git clone https://github.com/jct74/tskit.git
   cd tskit
   .\build.bat
   .\dist\tscrypt.exe unlock C:\path\to\tskit-git-crypt.key
   ```
2. Either:
   - **Restore into Antigravity's brain folder:** copy the UUID folders inside `brain-backup\` into `%USERPROFILE%\.gemini\antigravity-cli\brain\`.
   - **Or start a fresh conversation** and ask the agent to read:
     - `brain-backup/55c8f1ed-923c-41c0-896c-76ce0d0b23ce/implementation_plan.md`
     - `brain-backup/55c8f1ed-923c-41c0-896c-76ce0d0b23ce/walkthrough.md`
     - `brain-backup/55c8f1ed-923c-41c0-896c-76ce0d0b23ce/.system_generated/logs/transcript.jsonl`
