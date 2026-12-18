// ============================================================================
// Copyright (c) 2026 Ed. Licensed under the MIT License (see LICENSE).
// AI-GENERATED CODE: This file was written by Antigravity (Google).
// SecretLetter is a project built with AI-generated code; see README.md.
// ============================================================================
using System.Reflection;
using System.Security.Cryptography;
using SecretLetter.Core;

namespace SecretLetter.Cli;

/// <summary>
/// Cross-platform command-line interface for SecretLetter.Core.
/// Local only: makes no network connections and delegates all crypto, validation,
/// file-extension rules, and config.json handling to SecretLetter.Core.
/// </summary>
public static class CliApp
{
    public const string DefaultPassphraseEnv = "SECRETLETTER_PASSPHRASE";
    public const string DefaultKeyEnv = "SECRETLETTER_KEY";

    public static int Run(
        string[] args,
        TextReader stdin,
        TextWriter stdout,
        TextWriter stderr,
        Func<string, string?>? getEnv = null)
    {
        getEnv ??= Environment.GetEnvironmentVariable;

        if (args.Length == 0 || IsHelpFlag(args[0]))
        {
            WriteUsage(stdout);
            return 0;
        }

        if (args[0] is "--version" or "-v")
        {
            stdout.WriteLine($"secretletter {GetVersion()}");
            return 0;
        }

        string command = args[0].Trim().ToLowerInvariant();
        string[] rest = args[1..];

        return command switch
        {
            "keygen" => RunKeygen(rest, stdout, stderr),
            "encrypt" => RunCrypto(LetterOperation.Encrypt, rest, stdin, stdout, stderr, getEnv),
            "decrypt" => RunCrypto(LetterOperation.Decrypt, rest, stdin, stdout, stderr, getEnv),
            _ => Fail(stderr, $"Unknown command '{args[0]}'. Run 'secretletter --help' for usage.", exitCode: 2),
        };
    }

    private static int RunKeygen(string[] args, TextWriter stdout, TextWriter stderr)
    {
        string? outPath = null;
        bool force = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (IsHelpFlag(arg))
            {
                WriteUsage(stdout);
                return 0;
            }
            if (arg is "--out" or "-o")
            {
                if (!TryReadValue(args, ref i, out outPath, stderr))
                {
                    return 2;
                }
            }
            else if (arg is "--force" or "-f")
            {
                force = true;
            }
            else
            {
                return Fail(stderr, $"Unknown option for keygen: '{arg}'.", exitCode: 2);
            }
        }

        string key = SecretLetterCrypto.GenerateRootKey();
        if (string.IsNullOrWhiteSpace(outPath))
        {
            stdout.WriteLine(key);
            return 0;
        }

        string fullPath = Path.GetFullPath(outPath);
        if (!force && FileExistsAndNonEmpty(fullPath))
        {
            return Fail(stderr, $"Refusing to overwrite existing file '{outPath}'. Pass --force to replace it.", exitCode: 1);
        }

        string? parent = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent))
        {
            return Fail(stderr, $"The output folder doesn't exist: {parent ?? outPath}", exitCode: 2);
        }

        try
        {
            var config = new AppConfig { RootKey = key };
            config.Save(fullPath);
            stdout.WriteLine($"Wrote new root key to {outPath}");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Fail(stderr, $"Could not write config file: {ex.Message}", exitCode: 1);
        }
    }

    private static int RunCrypto(
        LetterOperation expectedOperation,
        string[] args,
        TextReader stdin,
        TextWriter stdout,
        TextWriter stderr,
        Func<string, string?> getEnv)
    {
        string? inputPath = null;
        string? outputPath = null;
        string? configPath = null;
        string? keyEnv = null;
        string? passphraseEnv = null;
        bool passphraseStdin = false;
        bool force = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (IsHelpFlag(arg))
            {
                WriteUsage(stdout);
                return 0;
            }
            if (arg is "--in" or "-i")
            {
                if (!TryReadValue(args, ref i, out inputPath, stderr))
                {
                    return 2;
                }
            }
            else if (arg is "--out" or "-o")
            {
                if (!TryReadValue(args, ref i, out outputPath, stderr))
                {
                    return 2;
                }
            }
            else if (arg is "--config" or "-c")
            {
                if (!TryReadValue(args, ref i, out configPath, stderr))
                {
                    return 2;
                }
            }
            else if (arg == "--key-env")
            {
                if (!TryReadValue(args, ref i, out keyEnv, stderr))
                {
                    return 2;
                }
            }
            else if (arg == "--passphrase-env")
            {
                if (!TryReadValue(args, ref i, out passphraseEnv, stderr))
                {
                    return 2;
                }
            }
            else if (arg == "--passphrase-stdin")
            {
                passphraseStdin = true;
            }
            else if (arg is "--force" or "-f")
            {
                force = true;
            }
            else
            {
                return Fail(stderr, $"Unknown option: '{arg}'.", exitCode: 2);
            }
        }

        if (string.IsNullOrWhiteSpace(inputPath))
        {
            return Fail(stderr, "Missing required option --in <path>.", exitCode: 2);
        }

        LetterOperation detected = LetterFiles.OperationFor(inputPath);
        if (detected != expectedOperation)
        {
            string expectedExt = expectedOperation == LetterOperation.Encrypt
                ? LetterFiles.LetterExtension
                : LetterFiles.EncryptedExtension;
            return Fail(stderr, $"The input file for '{expectedOperation.ToString().ToLowerInvariant()}' must end in {expectedExt}.", exitCode: 2);
        }

        string resolvedOutput = string.IsNullOrWhiteSpace(outputPath)
            ? LetterFiles.SuggestOutputPath(inputPath, null)
            : outputPath;

        string? pathError = LetterFiles.PathsError(inputPath, resolvedOutput);
        if (pathError is not null)
        {
            return Fail(stderr, pathError, exitCode: 2);
        }

        if (!force && FileExistsAndNonEmpty(resolvedOutput))
        {
            return Fail(stderr, $"Refusing to overwrite existing file '{resolvedOutput}'. Pass --force to replace it.", exitCode: 1);
        }

        if (!TryResolveRootKey(configPath, keyEnv, getEnv, out string rootKey, out string? keyError))
        {
            return Fail(stderr, keyError!, exitCode: 2);
        }

        if (!TryResolvePassphrase(passphraseStdin, passphraseEnv, stdin, getEnv, out string passphrase, out string? passError))
        {
            return Fail(stderr, passError!, exitCode: 2);
        }

        try
        {
            if (expectedOperation == LetterOperation.Encrypt)
            {
                SecretLetterCrypto.EncryptFile(inputPath, resolvedOutput, rootKey, passphrase);
                stdout.WriteLine($"Encrypted {inputPath} -> {resolvedOutput}");
            }
            else
            {
                SecretLetterCrypto.DecryptFile(inputPath, resolvedOutput, rootKey, passphrase);
                stdout.WriteLine($"Decrypted {inputPath} -> {resolvedOutput}");
            }
            return 0;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException or CryptographicException or IOException or UnauthorizedAccessException)
        {
            return Fail(stderr, ex.Message, exitCode: 1);
        }
    }

    private static bool TryResolveRootKey(
        string? configPath,
        string? keyEnv,
        Func<string, string?> getEnv,
        out string rootKey,
        out string? error)
    {
        rootKey = string.Empty;
        error = null;

        if (!string.IsNullOrWhiteSpace(configPath) && !string.IsNullOrWhiteSpace(keyEnv))
        {
            error = "Specify either --config or --key-env, not both.";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(configPath))
        {
            if (!File.Exists(configPath))
            {
                error = $"The config file doesn't exist: {configPath}";
                return false;
            }

            try
            {
                AppConfig config = AppConfig.Load(configPath);
                rootKey = config.RootKey;
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                error = ex.Message;
                return false;
            }
        }
        else
        {
            string envName = string.IsNullOrWhiteSpace(keyEnv) ? DefaultKeyEnv : keyEnv;
            string? value = getEnv(envName);
            if (string.IsNullOrWhiteSpace(value))
            {
                error = $"No root key provided. Pass --config <config.json> or set environment variable {envName}.";
                return false;
            }
            rootKey = value;
        }

        string? keyProblem = Validation.RootKeyError(rootKey);
        if (keyProblem is not null)
        {
            error = keyProblem;
            return false;
        }

        return true;
    }

    private static bool TryResolvePassphrase(
        bool passphraseStdin,
        string? passphraseEnv,
        TextReader stdin,
        Func<string, string?> getEnv,
        out string passphrase,
        out string? error)
    {
        passphrase = string.Empty;
        error = null;

        if (passphraseStdin && !string.IsNullOrWhiteSpace(passphraseEnv))
        {
            error = "Specify either --passphrase-stdin or --passphrase-env, not both.";
            return false;
        }

        if (passphraseStdin)
        {
            passphrase = stdin.ReadLine() ?? string.Empty;
        }
        else
        {
            string envName = string.IsNullOrWhiteSpace(passphraseEnv) ? DefaultPassphraseEnv : passphraseEnv;
            string? value = getEnv(envName);
            if (value is null)
            {
                error = $"No passphrase provided. Set environment variable {envName} or pass --passphrase-stdin.";
                return false;
            }
            passphrase = value;
        }

        string? passProblem = Validation.PassphraseError(passphrase);
        if (passProblem is not null)
        {
            error = passProblem;
            return false;
        }

        return true;
    }

    private static bool TryReadValue(string[] args, ref int index, out string? value, TextWriter stderr)
    {
        if (index + 1 >= args.Length)
        {
            stderr.WriteLine($"Option '{args[index]}' requires a value.");
            value = null;
            return false;
        }
        value = args[++index];
        return true;
    }

    private static bool FileExistsAndNonEmpty(string path) =>
        File.Exists(path) && new FileInfo(path).Length > 0;

    private static bool IsHelpFlag(string arg) =>
        arg is "-h" or "--help" or "help";

    private static int Fail(TextWriter stderr, string message, int exitCode)
    {
        stderr.WriteLine(message);
        return exitCode;
    }

    private static string GetVersion()
    {
        string? info = typeof(CliApp).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrEmpty(info))
        {
            int plus = info.IndexOf('+');
            return plus > 0 ? info[..plus] : info;
        }
        return typeof(CliApp).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
    }

    private static void WriteUsage(TextWriter output)
    {
        output.WriteLine("""
            SecretLetter CLI — encrypt and decrypt SecretLetter (.md <-> .file) envelopes locally.

            Usage:
              secretletter keygen [--out config.json] [--force]
              secretletter encrypt --in letter.md [--out letter.file] (--config config.json | --key-env VAR) [--passphrase-env VAR | --passphrase-stdin] [--force]
              secretletter decrypt --in letter.file [--out letter.md] (--config config.json | --key-env VAR) [--passphrase-env VAR | --passphrase-stdin] [--force]
              secretletter --version
              secretletter --help

            Options:
              -i, --in PATH              Input file (.md for encrypt, .file for decrypt)
              -o, --out PATH             Output file (defaults to swapping .md <-> .file; for keygen writes config.json)
              -c, --config PATH          Path to SecretLetter config.json holding RootKey
              --key-env VAR              Environment variable holding the 64-hex RootKey (default: SECRETLETTER_KEY)
              --passphrase-env VAR       Environment variable holding the passphrase (default: SECRETLETTER_PASSPHRASE)
              --passphrase-stdin         Read the passphrase as a single line from standard input
              -f, --force                Overwrite an existing non-empty output file
              -v, --version              Show version
              -h, --help                 Show this help message
            """);
    }
}
