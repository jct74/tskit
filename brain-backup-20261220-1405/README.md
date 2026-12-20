# Brain Context Backup Snapshot (`2026-12-20 14:05`)

Complete updated snapshot of the main Antigravity session (`55c8f1ed-923c-41c0-896c-76ce0d0b23ce`), including all 77 new files and 5 modified files created after the initial `brain-backup/` snapshot (URI launch fix, `WindowFromPoint` click-capture fix, `fornite-tsinfo.json` live capture, `decrypt-tutorial.md`, and `ts2`/`bugts-fornite` test run).

Because tool outputs in transcripts, messages, and step logs may contain credentials, **every file in `brain-backup-20261220-1405/` (except this README) is transparently encrypted in Git via `tscrypt` (AES-256-CBC + HMAC-SHA256)** using the same repo key (`tskit-git-crypt.key`).

## Included Conversations
- `55c8f1ed-923c-41c0-896c-76ce0d0b23ce` — Main session (updated snapshot)

Unchanged subagent logs remain in `brain-backup/`:
- `8cab4c78-4b9f-4299-9f43-515602542cea` — Subagent: `TsCoordinator Builder`
- `9917f503-5c05-45dc-8aa1-3d049708523c` — Subagent: `TsBuilder Builder`

## Restoring on Another System
1. Follow `decrypt-tutorial.md` to unlock encrypted files with your backup key (`tskit-git-crypt.key`).
2. Copy `brain-backup-20261220-1405\55c8f1ed-923c-41c0-896c-76ce0d0b23ce` (and optionally the two subagent folders from `brain-backup\`) into `%USERPROFILE%\.gemini\antigravity-cli\brain\`.
