using System.Text;
using System.Text.Json.Nodes;
using HelmSharp.Action;
using HelmSharp.Registry;

namespace HelmSharp.Tests;

/// <summary>Exercises HelmClient registry login/logout wiring, atomic metadata updates, and Helm config fixtures.</summary>
public sealed class RegistryLoginLogoutTests : IDisposable
{
    private readonly string _tempDirectory = Path.Combine(Path.GetTempPath(), $"helmsharp-reg-login-{Guid.NewGuid():N}");

    private string ConfigPath => Path.Combine(_tempDirectory, "registry", "config.json");

    [Fact]
    public async Task RegistryLoginAndLogout_NeverWritePlaintextAndIsolateTwoHosts()
    {
        var store = new InMemoryRegistryCredentialStore();
        var client = CreateClient(store, ConfigPath);

        var loginA = await client.RegistryLoginAsync("https://REGISTRY-A.example:5000/", "user-a", "secret-a-sentinel");
        var loginB = await client.RegistryLoginAsync("registry-b.example", "user-b", "secret-b-sentinel");

        Assert.Equal(0, loginA.ExitCode);
        Assert.Equal("Login Succeeded for: https://registry-a.example:5000", loginA.StandardOutput);
        Assert.Equal(0, loginB.ExitCode);
        Assert.Equal("Login Succeeded for: https://registry-b.example", loginB.StandardOutput);

        var rawConfig = await File.ReadAllTextAsync(ConfigPath);
        Assert.DoesNotContain("user-a", rawConfig);
        Assert.DoesNotContain("secret-a-sentinel", rawConfig);
        Assert.DoesNotContain("user-b", rawConfig);
        Assert.DoesNotContain("secret-b-sentinel", rawConfig);
        Assert.DoesNotContain(Convert.ToBase64String(Encoding.UTF8.GetBytes("user-a:secret-a-sentinel")), rawConfig);

        // Verify restrictive permissions on Unix.
        if (!OperatingSystem.IsWindows())
        {
            var configDir = Path.GetDirectoryName(ConfigPath)!;
            Assert.Equal(
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                File.GetUnixFileMode(configDir));
            Assert.Equal(
                UnixFileMode.UserRead | UnixFileMode.UserWrite,
                File.GetUnixFileMode(ConfigPath));
        }

        // Credentials resolve from the store via the resolver even when config.json is also supplied.
        var resolver = new RegistryCredentialResolver(store, _ => null);
        Assert.Equal("secret-a-sentinel", (await resolver.ResolveAsync("registry-a.example:5000", helmConfigPath: ConfigPath))?.Password);
        Assert.Equal("secret-b-sentinel", (await resolver.ResolveAsync("registry-b.example", helmConfigPath: ConfigPath))?.Password);

        // Logout removes only registry-a and preserves registry-b.
        var logoutA = await client.RegistryLogoutAsync("REGISTRY-A.example:5000");
        Assert.Equal(0, logoutA.ExitCode);
        Assert.Equal("Removed login credentials for: https://registry-a.example:5000", logoutA.StandardOutput);

        Assert.Null(await store.GetAsync("registry-a.example:5000"));
        Assert.Equal("secret-b-sentinel", (await store.GetAsync("registry-b.example"))?.Password);

        var updatedConfig = JsonNode.Parse(await File.ReadAllTextAsync(ConfigPath))!.AsObject();
        var auths = updatedConfig["auths"]!.AsObject();
        Assert.False(auths.ContainsKey("registry-a.example:5000"));
        Assert.True(auths.ContainsKey("registry-b.example"));

        var logoutAgain = await client.RegistryLogoutAsync("registry-a.example:5000");
        Assert.Equal(0, logoutAgain.ExitCode);
        Assert.Equal("Not logged in to: https://registry-a.example:5000", logoutAgain.StandardOutput);
    }

    [Fact]
    public async Task RegistryLogout_LeavesConflictingHigherPrecedenceSourcesAvailable()
    {
        var store = new InMemoryRegistryCredentialStore();
        var client = CreateClient(store, ConfigPath);
        await client.RegistryLoginAsync("registry.example:5000", "store-user", "store-secret");

        var fixturePath = GetFixturePath("helm-registry-config.json");
        var env = new Dictionary<string, string>
        {
            ["HELMSHARP_REGISTRY_HOST"] = "registry.example:5000",
            ["HELMSHARP_REGISTRY_USERNAME"] = "env-user",
            ["HELMSHARP_REGISTRY_PASSWORD"] = "env-secret"
        };
        var resolver = new RegistryCredentialResolver(store, env.GetValueOrDefault);

        // Precedence: explicit > environment > Helm config > writable store.
        var explicitCred = new RegistryCredential("explicit-user", "explicit-secret");
        Assert.Same(explicitCred, await resolver.ResolveAsync("registry.example:5000", explicitCred, fixturePath));
        Assert.Equal("env-user", (await resolver.ResolveAsync("registry.example:5000", helmConfigPath: fixturePath))?.Username);

        // Logout deletes only the writable store entry; environment and read-only Helm config remain available.
        var logout = await client.RegistryLogoutAsync("registry.example:5000");
        Assert.Equal(0, logout.ExitCode);
        Assert.Null(await store.GetAsync("registry.example:5000"));
        Assert.Equal("env-user", (await resolver.ResolveAsync("registry.example:5000", helmConfigPath: fixturePath))?.Username);

        env.Clear();
        Assert.Equal("fixture-user", (await resolver.ResolveAsync("registry.example:5000", helmConfigPath: fixturePath))?.Username);
        Assert.Equal("other-user", (await resolver.ResolveAsync("other.example", helmConfigPath: fixturePath))?.Username);
    }

    [Fact]
    public async Task HelmFixtures_PreserveUnrelatedMetadataAndRejectExternalHelpers()
    {
        var fixturePath = GetFixturePath("helm-registry-config.json");
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
        File.Copy(fixturePath, ConfigPath);

        var store = new InMemoryRegistryCredentialStore();
        var client = CreateClient(store, ConfigPath);

        // Logging in to registry.example:5000 scrubs its legacy base64 auth entry while preserving other hosts and metadata.
        var login = await client.RegistryLoginAsync("registry.example:5000", "new-user", "new-secret-sentinel");
        Assert.Equal(0, login.ExitCode);

        var updatedJson = JsonNode.Parse(await File.ReadAllTextAsync(ConfigPath))!.AsObject();
        Assert.Equal("helm-fixture", updatedJson["httpHeaders"]?["X-Custom-Header"]?.GetValue<string>());
        Assert.Equal("http://proxy.example:8080", updatedJson["proxies"]?["default"]?["httpProxy"]?.GetValue<string>());

        var auths = updatedJson["auths"]!.AsObject();
        Assert.False(auths.ContainsKey("https://REGISTRY.example:5000/"));
        Assert.True(auths.ContainsKey("registry.example:5000"));
        Assert.Empty(auths["registry.example:5000"]!.AsObject());
        Assert.True(auths.ContainsKey("other.example"));

        var rawConfig = await File.ReadAllTextAsync(ConfigPath);
        Assert.DoesNotContain("new-secret-sentinel", rawConfig);
        Assert.DoesNotContain("Zml4dHVyZS11c2VyOmZpeHR1cmUtdG9rZW4=", rawConfig);

        // External helper fixture must fail explicitly in RegistryCredentialResolver.
        var helperFixturePath = GetFixturePath("helm-registry-config-helpers.json");
        var resolver = new RegistryCredentialResolver(store, _ => null);
        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            resolver.ResolveAsync("registry.example", helmConfigPath: helperFixturePath));
        Assert.Equal("External registry credential helpers are unsupported.", error.Message);
    }

    [Theory]
    [InlineData("{ not valid json sentinel-secret")]
    [InlineData("[]")]
    [InlineData("{\"auths\": \"not-an-object-sentinel\"}")]
    [InlineData("{\"auths\": {\"registry.example\": {}, \"registry.example\": {\"auth\": \"sentinel\"}}}")]
    [InlineData("{\"auths\": {}, \"auths\": {\"sentinel\": {}}}")]
    public async Task MalformedConfig_FailsClosedWithoutMutatingStoreOrLeakingContent(string malformedJson)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
        await File.WriteAllTextAsync(ConfigPath, malformedJson);

        var store = new InMemoryRegistryCredentialStore();
        await store.SetAsync("registry.example", new RegistryCredential("existing-user", "existing-secret"));
        var client = CreateClient(store, ConfigPath);

        var loginResult = await client.RegistryLoginAsync("registry.example", "new-user", "new-password-sentinel");
        Assert.NotEqual(0, loginResult.ExitCode);
        Assert.DoesNotContain("sentinel", loginResult.StandardError);
        Assert.DoesNotContain("new-password-sentinel", loginResult.StandardError);
        Assert.DoesNotContain(ConfigPath, loginResult.StandardError);
        Assert.Equal("existing-secret", (await store.GetAsync("registry.example"))?.Password);
        Assert.Equal(malformedJson, await File.ReadAllTextAsync(ConfigPath));

        var logoutResult = await client.RegistryLogoutAsync("registry.example");
        Assert.NotEqual(0, logoutResult.ExitCode);
        Assert.DoesNotContain("sentinel", logoutResult.StandardError);
        Assert.DoesNotContain(ConfigPath, logoutResult.StandardError);
        Assert.Equal("existing-secret", (await store.GetAsync("registry.example"))?.Password);
    }

    [Fact]
    public async Task ConcurrentLogins_PreserveAllDistinctRegistriesAtomically()
    {
        var store = new InMemoryRegistryCredentialStore();
        var client = CreateClient(store, ConfigPath);

        var hosts = Enumerable.Range(1, 10).Select(i => $"registry-{i}.example:5000").ToArray();
        var results = await Task.WhenAll(
            hosts.Select(h => client.RegistryLoginAsync(h, $"user-{h}", $"secret-{h}")));

        Assert.All(results, result => Assert.Equal(0, result.ExitCode));

        var config = JsonNode.Parse(await File.ReadAllTextAsync(ConfigPath))!.AsObject();
        var auths = config["auths"]!.AsObject();
        foreach (var host in hosts)
        {
            Assert.True(auths.ContainsKey(host));
            Assert.Equal($"secret-{host}", (await store.GetAsync(host))?.Password);
        }
    }

    [Fact]
    public async Task FailedAtomicMetadataWrite_PreservesExistingFileRollsBackStoreAndRedactsErrors()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
        const string initialContent = "{\n  \"auths\": {\n    \"kept.example\": {}\n  }\n}";
        await File.WriteAllTextAsync(ConfigPath, initialContent);

        var store = new InMemoryRegistryCredentialStore();
        var coordinator = new RegistryCredentialConfigStore(
            store,
            ConfigPath,
            (_, _, _) => throw new IOException($"disk full at {ConfigPath} with secret-sentinel"));

        var result = await coordinator.LoginAsync("new.example", "user-sentinel", "secret-sentinel", CancellationToken.None);

        Assert.NotEqual(0, result.ExitCode);
        Assert.DoesNotContain("user-sentinel", result.StandardError);
        Assert.DoesNotContain("secret-sentinel", result.StandardError);
        Assert.DoesNotContain(ConfigPath, result.StandardError);
        Assert.Equal(initialContent, await File.ReadAllTextAsync(ConfigPath));
        Assert.Null(await store.GetAsync("new.example"));
    }

    [Fact]
    public async Task UnavailableSecureStore_FailsClosedAndRedactsDiagnostics()
    {
        var unavailableStore = new SecureRegistryCredentialStore(new UnavailableRegistrySecretBackend());
        var client = CreateClient(unavailableStore, ConfigPath);

        var loginResult = await client.RegistryLoginAsync("registry.example", "user-sentinel", "password-sentinel");
        Assert.NotEqual(0, loginResult.ExitCode);
        Assert.DoesNotContain("user-sentinel", loginResult.StandardError);
        Assert.DoesNotContain("password-sentinel", loginResult.StandardError);
        Assert.DoesNotContain(ConfigPath, loginResult.StandardError);
        Assert.False(File.Exists(ConfigPath));
    }

    [Theory]
    [InlineData("http://registry.example")]
    [InlineData("user:secret-sentinel@registry.example")]
    [InlineData("registry.example/repo")]
    [InlineData("https://registry.example/repo")]
    public async Task InvalidHost_IsRejectedWithoutEchoingInput(string invalidHost)
    {
        var store = new InMemoryRegistryCredentialStore();
        var client = CreateClient(store, ConfigPath);

        var loginResult = await client.RegistryLoginAsync(invalidHost, "user", "password-sentinel");
        Assert.NotEqual(0, loginResult.ExitCode);
        Assert.DoesNotContain(invalidHost, loginResult.StandardError);
        Assert.DoesNotContain("password-sentinel", loginResult.StandardError);

        var logoutResult = await client.RegistryLogoutAsync(invalidHost);
        Assert.NotEqual(0, logoutResult.ExitCode);
        Assert.DoesNotContain(invalidHost, logoutResult.StandardError);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
            Directory.Delete(_tempDirectory, recursive: true);
    }

    private static HelmClient CreateClient(IRegistryCredentialStore store, string configPath) =>
        new(new StaticOptionsProvider(new HelmExecutionOptions
        {
            RegistryCredentialStore = store,
            RegistryConfigPath = configPath
        }));

    private static string GetFixturePath(string fileName) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Registry", fileName);

    private sealed class StaticOptionsProvider(HelmExecutionOptions options) : IHelmOptionsProvider
    {
        public ValueTask<HelmExecutionOptions> GetHelmAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(options);
    }
}
