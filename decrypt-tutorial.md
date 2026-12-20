# Decrypt Tutorial (`tscrypt` in `tskit`)

This guide explains how to decrypt and work with the encrypted files in [`jct74/tskit`](https://github.com/jct74/tskit) on this PC or a new Windows machine.

> **Important:** Never commit or upload `*.key` files (`tskit-git-crypt.key` or `.git\tscrypt.key`) to GitHub. Keep a separate secure backup copy (USB drive, password manager, etc.).

---

## 1. What Is Encrypted?

GitHub stores ciphertext (`\0TSCRYPT1\0` magic header + AES-256-CBC + HMAC-SHA256) for files matching [.gitattributes](.gitattributes):

- `*.fardo`, `*.fardo.bak`
- `*.aiproj`, `*.aiproj.bak`
- `*.tsproj`, `*.tsproj.bak`
- `*tsinfo.json` *(except the synthetic `samples/sample_notepad_login.tsinfo.json`)*
- `*.csv`
- `brain-backup/**` *(except `brain-backup/README.md`)*

On your **local disk**, after unlocking, these files remain **normal plaintext** so `tsbuilder.exe`, editors, and scripts read them directly.

---

## 2. Unlocking on a New Windows PC (Full Repo)

### Prerequisites
- Windows with built-in .NET Framework 4.x (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`)
- [Git for Windows](https://git-scm.com/download/win)
- Your backup key file: **`tskit-git-crypt.key`** (128 hex characters = 512-bit AES+HMAC key)

### Steps
1. **Clone the repository:**
   ```powershell
   git clone https://github.com/jct74/tskit.git
   cd tskit
   ```
   *(Right after cloning, encrypted files will look like binary blobs starting with `TSCRYPT1`.)*

2. **Build `tscrypt.exe` (and `tscoordinator.exe` / `tsbuilder.exe`):**
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1
   # or double-click build.bat
   ```
   This compiles `dist\tscrypt.exe` with zero external downloads.

3. **Unlock the repository using your key file:**
   ```powershell
   .\dist\tscrypt.exe unlock C:\path\to\tskit-git-crypt.key
   ```
   What this does automatically:
   - Validates the 128-hex-character key and copies it to `.git\tscrypt.key` (gitignored).
   - Configures Git's local `filter.tscrypt.*` (`clean`, `smudge`, `required`) and `diff.tscrypt.textconv`.
   - Re-checks out tracked files through `smudge` so every encrypted file is decrypted to plaintext on disk.

4. **Verify everything matches and decrypts cleanly:**
   ```powershell
   .\dist\tscrypt.exe verify-staged
   ```
   Expected result: every `filter=tscrypt` file prints `[ENCRYPTED IN GIT]` and ends with `failures=0`.

---

## 3. Inspecting a Single Encrypted File (Without Checking Out)

If the repo is already unlocked (`.git\tscrypt.key` exists), you can dump the plaintext of any encrypted file to stdout:

```powershell
.\dist\tscrypt.exe textconv path\to\encrypted-file
```

To redirect the decrypted output to a temporary copy:

```powershell
.\dist\tscrypt.exe textconv taurito-samples\v7-global.fardo > v7-global-plain.json
```

---

## 4. Re-installing the `pre-commit` Guard on a New Clone

Git does not clone hooks automatically. To block accidental plaintext commits or `.key` files on a new PC, save the following to `.git\hooks\pre-commit` (with LF line endings):

```sh
#!/bin/sh
# Block any staged *.key file
if git diff --cached --name-only | grep -Eqi '\.key$'; then
  echo "BLOCKED: Refusing to commit a .key file!" >&2
  exit 1
fi
# Verify every filter=tscrypt staged file is encrypted in Git's index
"$(git rev-parse --show-toplevel)/dist/tscrypt.exe" verify-staged
```

---

## 5. Key Backup & Normal Daily Workflow

- **Master key backup location on the original PC:** `C:\Users\NEW-06\tskit-git-crypt.key`
- **Active repo key (do not share/commit):** `.git\tscrypt.key`
- Once unlocked, normal `git add`, `git commit`, and `git push` automatically encrypt matching files — **no manual lock/unlock step is needed.**
- If you add a new file extension that can contain secrets, add it to `.gitattributes` **before** staging it:
  ```gitattributes
  *.myext -text filter=tscrypt diff=tscrypt
  ```

---

## 6. Troubleshooting

| Error | Cause & Fix |
| :--- | :--- |
| `repository is locked (.git/tscrypt.key missing)` | Run `.\dist\tscrypt.exe unlock C:\path\to\tskit-git-crypt.key`. |
| `HMAC verification failed (wrong key or corrupted blob)` | Double-check you passed the exact `tskit-git-crypt.key` for this repo. |
| `Key file must contain exactly 128 hex characters` | The key file was truncated or modified; restore your backup copy. |
| `git` not found in PowerShell | Use `"C:\Program Files\Git\cmd\git.exe"` or add `C:\Program Files\Git\cmd` to your `PATH`. |
