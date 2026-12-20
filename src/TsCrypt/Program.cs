using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace TsSuite.Crypt
{
    internal static class Program
    {
        private const string GitExePath = @"C:\Program Files\Git\cmd\git.exe";
        private static readonly byte[] Magic = new byte[]
        {
            0x00, (byte)'T', (byte)'S', (byte)'C', (byte)'R',
            (byte)'Y', (byte)'P', (byte)'T', (byte)'1', 0x00
        };
        private const int KeyLength = 64; // 32 bytes AES-256 + 32 bytes HMAC-SHA256
        private const int IvLength = 16;
        private const int TagLength = 32;

        private static int Main(string[] args)
        {
            if (args.Length == 0)
            {
                PrintUsage();
                return 1;
            }

            string cmd = args[0].ToLowerInvariant();
            try
            {
                if (cmd == "clean")
                {
                    string relPath = args.Length > 1 ? args[1] : "";
                    return CmdClean(relPath);
                }
                if (cmd == "smudge")
                {
                    string relPath = args.Length > 1 ? args[1] : "";
                    return CmdSmudge(relPath);
                }
                if (cmd == "textconv")
                {
                    if (args.Length < 2)
                    {
                        Console.Error.WriteLine("tscrypt textconv requires <filePath>");
                        return 1;
                    }
                    return CmdTextConv(args[1]);
                }
                if (cmd == "init")
                {
                    string exportPath = args.Length > 1 ? args[1] : null;
                    return CmdInit(exportPath);
                }
                if (cmd == "unlock")
                {
                    if (args.Length < 2)
                    {
                        Console.Error.WriteLine("tscrypt unlock requires <keyFilePath>");
                        return 1;
                    }
                    return CmdUnlock(args[1]);
                }
                if (cmd == "verify-staged")
                {
                    return CmdVerifyStaged();
                }

                Console.Error.WriteLine("Unknown command: " + cmd);
                PrintUsage();
                return 1;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("tscrypt ERROR: " + ex.Message);
                return 1;
            }
        }

        private static void PrintUsage()
        {
            Console.Error.WriteLine("Usage:");
            Console.Error.WriteLine("  tscrypt.exe init [exportKeyPath]");
            Console.Error.WriteLine("  tscrypt.exe unlock <keyFilePath>");
            Console.Error.WriteLine("  tscrypt.exe clean <repoRelPath>");
            Console.Error.WriteLine("  tscrypt.exe smudge <repoRelPath>");
            Console.Error.WriteLine("  tscrypt.exe textconv <filePath>");
            Console.Error.WriteLine("  tscrypt.exe verify-staged");
        }

        private static int CmdClean(string relPath)
        {
            byte[] input = ReadAllBytes(Console.OpenStandardInput());
            if (HasMagic(input))
            {
                byte[] existingKey = TryLoadKey();
                if (existingKey != null)
                {
                    byte[] aesK, macK;
                    SplitKey(existingKey, out aesK, out macK);
                    Decrypt(input, aesK, macK); // verify HMAC tag
                }
                WriteAllBytes(Console.OpenStandardOutput(), input);
                return 0;
            }

            byte[] key = TryLoadKey();
            if (key == null)
            {
                Console.Error.WriteLine("tscrypt ERROR: repository is locked (.git/tscrypt.key missing); refusing to stage plaintext.");
                return 1;
            }

            byte[] aesKey, macKey;
            SplitKey(key, out aesKey, out macKey);
            byte[] encrypted = Encrypt(input, relPath, aesKey, macKey);
            WriteAllBytes(Console.OpenStandardOutput(), encrypted);
            return 0;
        }

        private static int CmdSmudge(string relPath)
        {
            byte[] input = ReadAllBytes(Console.OpenStandardInput());
            if (!HasMagic(input))
            {
                WriteAllBytes(Console.OpenStandardOutput(), input);
                return 0;
            }

            byte[] key = TryLoadKey();
            if (key == null)
            {
                // Locked clone: safe passthrough until unlocked
                WriteAllBytes(Console.OpenStandardOutput(), input);
                return 0;
            }

            byte[] aesKey, macKey;
            SplitKey(key, out aesKey, out macKey);
            byte[] plain = Decrypt(input, aesKey, macKey);
            WriteAllBytes(Console.OpenStandardOutput(), plain);
            return 0;
        }

        private static int CmdTextConv(string filePath)
        {
            byte[] input = File.ReadAllBytes(filePath);
            if (!HasMagic(input))
            {
                WriteAllBytes(Console.OpenStandardOutput(), input);
                return 0;
            }

            byte[] key = TryLoadKey();
            if (key == null)
            {
                byte[] msg = Encoding.UTF8.GetBytes("[tscrypt encrypted blob]\n");
                WriteAllBytes(Console.OpenStandardOutput(), msg);
                return 0;
            }

            byte[] aesKey, macKey;
            SplitKey(key, out aesKey, out macKey);
            byte[] plain = Decrypt(input, aesKey, macKey);
            WriteAllBytes(Console.OpenStandardOutput(), plain);
            return 0;
        }

        private static int CmdInit(string exportKeyPath)
        {
            string gitDir = FindGitDir();
            if (string.IsNullOrEmpty(gitDir))
            {
                Console.Error.WriteLine("tscrypt ERROR: .git directory not found. Run 'git init' first.");
                return 1;
            }

            string localKeyPath = Path.Combine(gitDir, "tscrypt.key");
            byte[] keyBytes;

            if (File.Exists(localKeyPath))
            {
                keyBytes = ReadKeyFile(localKeyPath);
                Console.WriteLine("Loaded existing local key: " + localKeyPath);
            }
            else if (!string.IsNullOrEmpty(exportKeyPath) && File.Exists(exportKeyPath))
            {
                keyBytes = ReadKeyFile(exportKeyPath);
                WriteKeyFile(localKeyPath, keyBytes);
                Console.WriteLine("Imported existing key from: " + exportKeyPath);
            }
            else
            {
                keyBytes = new byte[KeyLength];
                using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
                {
                    rng.GetBytes(keyBytes);
                }
                WriteKeyFile(localKeyPath, keyBytes);
                Console.WriteLine("Generated new 512-bit master key at: " + localKeyPath);
            }

            if (!string.IsNullOrEmpty(exportKeyPath))
            {
                string parent = Path.GetDirectoryName(exportKeyPath);
                if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
                {
                    Directory.CreateDirectory(parent);
                }
                WriteKeyFile(exportKeyPath, keyBytes);
                Console.WriteLine("Exported backup key to: " + exportKeyPath);
            }

            ConfigureGitFilters(gitDir);
            Console.WriteLine("Configured local git filter.tscrypt and diff.tscrypt.");
            return 0;
        }

        private static int CmdUnlock(string keyFilePath)
        {
            string gitDir = FindGitDir();
            if (string.IsNullOrEmpty(gitDir))
            {
                Console.Error.WriteLine("tscrypt ERROR: .git directory not found.");
                return 1;
            }
            if (!File.Exists(keyFilePath))
            {
                Console.Error.WriteLine("tscrypt ERROR: key file not found: " + keyFilePath);
                return 1;
            }

            byte[] keyBytes = ReadKeyFile(keyFilePath);
            string localKeyPath = Path.Combine(gitDir, "tscrypt.key");
            WriteKeyFile(localKeyPath, keyBytes);
            ConfigureGitFilters(gitDir);

            string workTree = Path.GetDirectoryName(gitDir);
            int code = RunGit(workTree, new string[] { "checkout", "--force", "HEAD", "--", "." }, false);
            if (code != 0)
            {
                Console.Error.WriteLine("tscrypt WARNING: git checkout exited with code " + code);
                return code;
            }

            Console.WriteLine("Repository unlocked and encrypted files checked out in plaintext.");
            return 0;
        }

        private static int CmdVerifyStaged()
        {
            string gitDir = FindGitDir();
            if (string.IsNullOrEmpty(gitDir))
            {
                Console.Error.WriteLine("tscrypt ERROR: .git directory not found.");
                return 1;
            }

            string workTree = Path.GetDirectoryName(gitDir);
            byte[] key = TryLoadKey();
            if (key == null)
            {
                Console.Error.WriteLine("tscrypt ERROR: .git/tscrypt.key missing; cannot verify staged blobs.");
                return 1;
            }
            byte[] aesKey, macKey;
            SplitKey(key, out aesKey, out macKey);

            byte[] listBytes = RunGitCaptureBytes(workTree, new string[] { "ls-files", "-z" });
            string listText = Encoding.UTF8.GetString(listBytes);
            string[] files = listText.Split(new char[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);

            int checkedCount = 0;
            int failures = 0;

            for (int i = 0; i < files.Length; i++)
            {
                string path = files[i];
                byte[] attrBytes = RunGitCaptureBytes(workTree, new string[] { "check-attr", "filter", "--", path });
                string attrOut = Encoding.UTF8.GetString(attrBytes).Trim();
                bool isEncryptedAttr = attrOut.EndsWith(": tscrypt", StringComparison.OrdinalIgnoreCase);

                if (path.EndsWith(".key", StringComparison.OrdinalIgnoreCase))
                {
                    Console.Error.WriteLine("[FAIL] Key file is staged: " + path);
                    failures++;
                    continue;
                }

                if (!isEncryptedAttr)
                {
                    continue;
                }

                checkedCount++;
                byte[] blob = RunGitCaptureBytes(workTree, new string[] { "cat-file", "blob", ":" + path });
                if (!HasMagic(blob))
                {
                    Console.Error.WriteLine("[FAIL] NOT ENCRYPTED IN GIT INDEX: " + path);
                    failures++;
                    continue;
                }

                try
                {
                    Decrypt(blob, aesKey, macKey);
                    Console.WriteLine("[ENCRYPTED IN GIT] " + path + " (" + blob.Length + " bytes ciphertext)");
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("[FAIL] DECRYPT CHECK FAILED for " + path + ": " + ex.Message);
                    failures++;
                }
            }

            Console.WriteLine("Verified " + checkedCount + " filter=tscrypt staged file(s); failures=" + failures);
            return failures == 0 ? 0 : 1;
        }

        private static void ConfigureGitFilters(string gitDir)
        {
            string workTree = Path.GetDirectoryName(gitDir);
            string exePath = Assembly.GetExecutingAssembly().Location;
            string exeFwd = exePath.Replace('\\', '/');

            string cleanCmd = "\"" + exeFwd + "\" clean %f";
            string smudgeCmd = "\"" + exeFwd + "\" smudge %f";
            string textconvCmd = "\"" + exeFwd + "\" textconv";

            RunGitOrThrow(workTree, new string[] { "config", "--local", "filter.tscrypt.clean", cleanCmd });
            RunGitOrThrow(workTree, new string[] { "config", "--local", "filter.tscrypt.smudge", smudgeCmd });
            RunGitOrThrow(workTree, new string[] { "config", "--local", "filter.tscrypt.required", "true" });
            RunGitOrThrow(workTree, new string[] { "config", "--local", "diff.tscrypt.textconv", textconvCmd });
        }

        private static string ResolveGitExe()
        {
            if (File.Exists(GitExePath))
            {
                return GitExePath;
            }
            return "git";
        }

        private static void RunGitOrThrow(string workDir, string[] args)
        {
            int code = RunGit(workDir, args, false);
            if (code != 0)
            {
                throw new InvalidOperationException("git exited with code " + code + " for: " + string.Join(" ", args));
            }
        }

        private static int RunGit(string workDir, string[] args, bool quiet)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = ResolveGitExe();
            psi.Arguments = BuildArgs(args);
            psi.WorkingDirectory = string.IsNullOrEmpty(workDir) ? Directory.GetCurrentDirectory() : workDir;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = quiet;
            psi.RedirectStandardError = quiet;

            using (Process p = Process.Start(psi))
            {
                p.WaitForExit();
                return p.ExitCode;
            }
        }

        private static byte[] RunGitCaptureBytes(string workDir, string[] args)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = ResolveGitExe();
            psi.Arguments = BuildArgs(args);
            psi.WorkingDirectory = string.IsNullOrEmpty(workDir) ? Directory.GetCurrentDirectory() : workDir;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;

            using (Process p = Process.Start(psi))
            {
                byte[] output = ReadAllBytes(p.StandardOutput.BaseStream);
                string err = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0)
                {
                    throw new InvalidOperationException("git failed (" + p.ExitCode + "): " + err.Trim());
                }
                return output;
            }
        }

        private static string BuildArgs(string[] args)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < args.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append(' ');
                }
                sb.Append(QuoteArg(args[i]));
            }
            return sb.ToString();
        }

        private static string QuoteArg(string arg)
        {
            if (arg == null)
            {
                return "\"\"";
            }
            bool needsQuote = arg.Length == 0 || arg.IndexOfAny(new char[] { ' ', '\t', '"' }) >= 0;
            if (!needsQuote)
            {
                return arg;
            }
            StringBuilder sb = new StringBuilder();
            sb.Append('"');
            int backslashes = 0;
            for (int i = 0; i < arg.Length; i++)
            {
                char c = arg[i];
                if (c == '\\')
                {
                    backslashes++;
                }
                else if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                }
                else
                {
                    sb.Append('\\', backslashes);
                    sb.Append(c);
                    backslashes = 0;
                }
            }
            sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        private static byte[] Encrypt(byte[] plaintext, string relPath, byte[] aesKey, byte[] macKey)
        {
            string normPath = (relPath ?? "").Replace('\\', '/');
            byte[] iv;
            using (HMACSHA256 hmacIv = new HMACSHA256(macKey))
            {
                byte[] prefix = Encoding.UTF8.GetBytes("TSCRYPT-IV-v1\0" + normPath + "\0");
                byte[] ivInput = new byte[prefix.Length + plaintext.Length];
                Buffer.BlockCopy(prefix, 0, ivInput, 0, prefix.Length);
                Buffer.BlockCopy(plaintext, 0, ivInput, prefix.Length, plaintext.Length);
                byte[] digest = hmacIv.ComputeHash(ivInput);
                iv = new byte[IvLength];
                Buffer.BlockCopy(digest, 0, iv, 0, IvLength);
            }

            byte[] ciphertext;
            using (AesCryptoServiceProvider aes = new AesCryptoServiceProvider())
            {
                aes.KeySize = 256;
                aes.BlockSize = 128;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = aesKey;
                aes.IV = iv;

                using (ICryptoTransform enc = aes.CreateEncryptor())
                {
                    ciphertext = enc.TransformFinalBlock(plaintext, 0, plaintext.Length);
                }
            }

            byte[] body = new byte[Magic.Length + IvLength + ciphertext.Length];
            Buffer.BlockCopy(Magic, 0, body, 0, Magic.Length);
            Buffer.BlockCopy(iv, 0, body, Magic.Length, IvLength);
            Buffer.BlockCopy(ciphertext, 0, body, Magic.Length + IvLength, ciphertext.Length);

            byte[] tag;
            using (HMACSHA256 hmac = new HMACSHA256(macKey))
            {
                tag = hmac.ComputeHash(body);
            }

            byte[] result = new byte[body.Length + TagLength];
            Buffer.BlockCopy(body, 0, result, 0, body.Length);
            Buffer.BlockCopy(tag, 0, result, body.Length, TagLength);
            return result;
        }

        private static byte[] Decrypt(byte[] blob, byte[] aesKey, byte[] macKey)
        {
            if (!HasMagic(blob) || blob.Length < Magic.Length + IvLength + TagLength)
            {
                throw new InvalidDataException("Invalid tscrypt blob format.");
            }

            int bodyLen = blob.Length - TagLength;
            byte[] expectedTag = new byte[TagLength];
            Buffer.BlockCopy(blob, bodyLen, expectedTag, 0, TagLength);

            byte[] actualTag;
            using (HMACSHA256 hmac = new HMACSHA256(macKey))
            {
                actualTag = hmac.ComputeHash(blob, 0, bodyLen);
            }

            int diff = 0;
            for (int i = 0; i < TagLength; i++)
            {
                diff |= actualTag[i] ^ expectedTag[i];
            }
            if (diff != 0)
            {
                throw new CryptographicException("HMAC verification failed (wrong key or corrupted blob).");
            }

            byte[] iv = new byte[IvLength];
            Buffer.BlockCopy(blob, Magic.Length, iv, 0, IvLength);

            int cipherOffset = Magic.Length + IvLength;
            int cipherLen = bodyLen - cipherOffset;

            using (AesCryptoServiceProvider aes = new AesCryptoServiceProvider())
            {
                aes.KeySize = 256;
                aes.BlockSize = 128;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = aesKey;
                aes.IV = iv;

                using (ICryptoTransform dec = aes.CreateDecryptor())
                {
                    return dec.TransformFinalBlock(blob, cipherOffset, cipherLen);
                }
            }
        }

        private static bool HasMagic(byte[] data)
        {
            if (data == null || data.Length < Magic.Length)
            {
                return false;
            }
            for (int i = 0; i < Magic.Length; i++)
            {
                if (data[i] != Magic[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static void SplitKey(byte[] key, out byte[] aesKey, out byte[] macKey)
        {
            aesKey = new byte[32];
            macKey = new byte[32];
            Buffer.BlockCopy(key, 0, aesKey, 0, 32);
            Buffer.BlockCopy(key, 32, macKey, 0, 32);
        }

        private static string FindGitDir()
        {
            string envGit = Environment.GetEnvironmentVariable("GIT_DIR");
            if (!string.IsNullOrEmpty(envGit) && Directory.Exists(envGit))
            {
                return Path.GetFullPath(envGit);
            }

            string dir = Directory.GetCurrentDirectory();
            while (!string.IsNullOrEmpty(dir))
            {
                string candidate = Path.Combine(dir, ".git");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
                string parent = Path.GetDirectoryName(dir);
                if (parent == dir)
                {
                    break;
                }
                dir = parent;
            }
            return null;
        }

        private static byte[] TryLoadKey()
        {
            string gitDir = FindGitDir();
            if (string.IsNullOrEmpty(gitDir))
            {
                return null;
            }
            string keyPath = Path.Combine(gitDir, "tscrypt.key");
            if (!File.Exists(keyPath))
            {
                return null;
            }
            return ReadKeyFile(keyPath);
        }

        private static byte[] ReadKeyFile(string path)
        {
            string hex = File.ReadAllText(path, Encoding.ASCII).Trim();
            if (hex.Length != KeyLength * 2)
            {
                throw new InvalidDataException("Key file must contain exactly " + (KeyLength * 2) + " hex characters.");
            }
            byte[] key = new byte[KeyLength];
            for (int i = 0; i < KeyLength; i++)
            {
                key[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            }
            return key;
        }

        private static void WriteKeyFile(string path, byte[] keyBytes)
        {
            StringBuilder sb = new StringBuilder(KeyLength * 2 + 2);
            for (int i = 0; i < keyBytes.Length; i++)
            {
                sb.Append(keyBytes[i].ToString("X2"));
            }
            sb.Append('\n');
            File.WriteAllText(path, sb.ToString(), Encoding.ASCII);
        }

        private static byte[] ReadAllBytes(Stream stream)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] buffer = new byte[8192];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    ms.Write(buffer, 0, read);
                }
                return ms.ToArray();
            }
        }

        private static void WriteAllBytes(Stream stream, byte[] data)
        {
            stream.Write(data, 0, data.Length);
            stream.Flush();
        }
    }
}
