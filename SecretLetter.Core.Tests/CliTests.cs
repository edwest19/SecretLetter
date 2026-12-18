// ============================================================================
// Copyright (c) 2026 Ed. Licensed under the MIT License (see LICENSE).
// AI-GENERATED CODE: This file was written by Antigravity (Google).
// SecretLetter is a project built with AI-generated code; see README.md.
// ============================================================================
using System.Text;
using SecretLetter.Cli;
using static SecretLetter.Core.Tests.TestHelper;

namespace SecretLetter.Core.Tests;

[TestClass]
public sealed class CliTests
{
    private string _tempDir = string.Empty;

    [TestInitialize]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"secretletter-cli-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [TestMethod]
    public void Help_And_Version_Succeed()
    {
        var (helpCode, helpOut, helpErr) = Invoke("--help");
        Assert.AreEqual(0, helpCode, helpErr);
        Assert.Contains("secretletter encrypt", helpOut);

        var (verCode, verOut, verErr) = Invoke("--version");
        Assert.AreEqual(0, verCode, verErr);
        Assert.Contains("secretletter ", verOut);
    }

    [TestMethod]
    public void Keygen_PrintsValidKey_And_WritesConfigJson_WithoutSilentOverwrite()
    {
        var (printCode, printOut, printErr) = Invoke("keygen");
        Assert.AreEqual(0, printCode, printErr);
        Assert.IsNull(Validation.RootKeyError(printOut.Trim()));

        string configPath = Path.Combine(_tempDir, AppConfig.FileName);
        var (writeCode, _, writeErr) = Invoke("keygen", "--out", configPath);
        Assert.AreEqual(0, writeCode, writeErr);

        AppConfig first = AppConfig.Load(configPath);
        Assert.IsNull(Validation.RootKeyError(first.RootKey));

        // Second keygen without --force refuses to overwrite existing config.json
        var (refuseCode, _, refuseErr) = Invoke("keygen", "--out", configPath);
        Assert.AreEqual(1, refuseCode);
        Assert.Contains("--force", refuseErr);
        Assert.AreEqual(first.RootKey, AppConfig.Load(configPath).RootKey);

        // With --force it replaces the key
        var (forceCode, _, forceErr) = Invoke("keygen", "--out", configPath, "--force");
        Assert.AreEqual(0, forceCode, forceErr);
        Assert.AreNotEqual(first.RootKey, AppConfig.Load(configPath).RootKey);
    }

    [TestMethod]
    public void Encrypt_And_Decrypt_RoundTrip_WithConfigAndEnvPassphrase()
    {
        string configPath = Path.Combine(_tempDir, AppConfig.FileName);
        new AppConfig { RootKey = TestRootKey }.Save(configPath);

        string mdPath = Path.Combine(_tempDir, "ticket.md");
        string expected = "---\ntitle: Cool command\n---\n\n`./dist/linux-x64/secretidea serve`\n";
        File.WriteAllText(mdPath, expected, Encoding.UTF8);

        var env = new Dictionary<string, string?> { [CliApp.DefaultPassphraseEnv] = TestPassphrase };

        // Encrypt using default output path (ticket.md -> ticket.file)
        var (encCode, _, encErr) = Invoke(env, null, "encrypt", "--in", mdPath, "--config", configPath);
        Assert.AreEqual(0, encCode, encErr);

        string filePath = Path.Combine(_tempDir, "ticket.file");
        Assert.IsTrue(File.Exists(filePath));

        // Decrypt to a new .md path
        string decPath = Path.Combine(_tempDir, "decrypted.md");
        var (decCode, _, decErr) = Invoke(env, null, "decrypt", "--in", filePath, "--out", decPath, "--config", configPath);
        Assert.AreEqual(0, decCode, decErr);
        Assert.AreEqual(expected, File.ReadAllText(decPath, Encoding.UTF8));
    }

    [TestMethod]
    public void Encrypt_And_Decrypt_RoundTrip_WithKeyEnvAndPassphraseStdin_PreservesSpaces()
    {
        string mdPath = Path.Combine(_tempDir, "spaces.md");
        string filePath = Path.Combine(_tempDir, "spaces.file");
        string decPath = Path.Combine(_tempDir, "spaces-out.md");
        File.WriteAllText(mdPath, "# Hello\n\nBody text.", Encoding.UTF8);

        string spacedPassphrase = "  correct horse battery staple  ";
        var env = new Dictionary<string, string?> { ["MY_KEY"] = TestRootKey };

        var (encCode, _, encErr) = Invoke(env, spacedPassphrase + "\n",
            "encrypt", "--in", mdPath, "--out", filePath, "--key-env", "MY_KEY", "--passphrase-stdin");
        Assert.AreEqual(0, encCode, encErr);

        // Trimmed passphrase must fail because spaces are significant
        var (badCode, _, _) = Invoke(env, spacedPassphrase.Trim() + "\n",
            "decrypt", "--in", filePath, "--out", decPath, "--key-env", "MY_KEY", "--passphrase-stdin");
        Assert.AreEqual(1, badCode);
        Assert.IsFalse(File.Exists(decPath));

        // Exact passphrase succeeds
        var (okCode, _, okErr) = Invoke(env, spacedPassphrase + "\n",
            "decrypt", "--in", filePath, "--out", decPath, "--key-env", "MY_KEY", "--passphrase-stdin");
        Assert.AreEqual(0, okCode, okErr);
        Assert.AreEqual("# Hello\n\nBody text.", File.ReadAllText(decPath, Encoding.UTF8));
    }

    [TestMethod]
    public void Decrypt_Reads_Official_KnownAnswerVector_File()
    {
        string katFile = Path.Combine(_tempDir, "kat.file");
        string katOut = Path.Combine(_tempDir, "kat.md");
        File.WriteAllBytes(katFile, Convert.FromHexString(SecretLetterCryptoTests.KnownAnswerFileHex));

        var env = new Dictionary<string, string?>
        {
            [CliApp.DefaultKeyEnv] = TestRootKey,
            [CliApp.DefaultPassphraseEnv] = TestPassphrase,
        };

        var (code, _, err) = Invoke(env, null, "decrypt", "--in", katFile, "--out", katOut);
        Assert.AreEqual(0, code, err);
        Assert.AreEqual(SecretLetterCryptoTests.KnownAnswerLetter, File.ReadAllText(katOut, Encoding.UTF8));
    }

    [TestMethod]
    public void Encrypt_RefusesOverwriteWithoutForce_And_RejectsWrongExtension()
    {
        string mdPath = Path.Combine(_tempDir, "note.md");
        string filePath = Path.Combine(_tempDir, "note.file");
        File.WriteAllText(mdPath, "hello");
        File.WriteAllText(filePath, "existing content");

        var env = new Dictionary<string, string?>
        {
            [CliApp.DefaultKeyEnv] = TestRootKey,
            [CliApp.DefaultPassphraseEnv] = TestPassphrase,
        };

        var (overwriteCode, _, overwriteErr) = Invoke(env, null, "encrypt", "--in", mdPath, "--out", filePath);
        Assert.AreEqual(1, overwriteCode);
        Assert.Contains("--force", overwriteErr);

        var (wrongExtCode, _, wrongExtErr) = Invoke(env, null, "encrypt", "--in", filePath);
        Assert.AreEqual(2, wrongExtCode);
        Assert.Contains(".md", wrongExtErr);

        var (conflictCode, _, conflictErr) = Invoke(env, null,
            "encrypt", "--in", mdPath, "--config", Path.Combine(_tempDir, "config.json"), "--key-env", "K", "--force");
        Assert.AreEqual(2, conflictCode);
        Assert.Contains("not both", conflictErr);
    }

    private static (int ExitCode, string StdOut, string StdErr) Invoke(params string[] args) =>
        Invoke(new Dictionary<string, string?>(), null, args);

    private static (int ExitCode, string StdOut, string StdErr) Invoke(
        Dictionary<string, string?> env,
        string? stdinText,
        params string[] args)
    {
        using var stdin = new StringReader(stdinText ?? string.Empty);
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        int code = CliApp.Run(args, stdin, stdout, stderr, name => env.TryGetValue(name, out string? v) ? v : null);
        return (code, stdout.ToString(), stderr.ToString());
    }
}
