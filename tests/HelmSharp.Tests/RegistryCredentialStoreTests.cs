using HelmSharp.Registry;

namespace HelmSharp.Tests;

/// <summary>Exercises secure registry credential storage, fail-closed fallback, and redaction.</summary>
public sealed class RegistryCredentialStoreTests : IDisposable
{
    private readonly string _tempDirectory = Path.Combine(Path.GetTempPath(), $"helmsharp-reg-store-{Guid.NewGuid():N}");

    [Fact]
    public async Task InMemoryStore_RoundTripsNormalizesIsolatesAndIntegratesWithResolver()
    {
        var store = new InMemoryRegistryCredentialStore();
        var credential = new RegistryCredential("user:one", "secret:with:colons-✓");
        var ipv6Credential = new RegistryCredential("ipv6-user", "ipv6-secret");

        await store.SetAsync("REGISTRY.EXAMPLE:443", credential);
        await store.SetAsync("[0:0:0:0:0:0:0:1]:5000", ipv6Credential);

        var loaded = await store.GetAsync("registry.example:443");
        Assert.NotNull(loaded);
        Assert.Equal("user:one", loaded.Username);
        Assert.Equal("secret:with:colons-✓", loaded.Password);
        Assert.Null(await store.GetAsync("registry.example"));

        var loadedIpv6 = await store.GetAsync("[::1]:5000");
        Assert.Equal("ipv6-secret", loadedIpv6?.Password);

        var resolver = new RegistryCredentialResolver(store, _ => null);
        var resolved = await resolver.ResolveAsync("REGISTRY.example:443");
        Assert.Equal("secret:with:colons-✓", resolved?.Password);

        Assert.True(await store.RemoveAsync("registry.example:443"));
        Assert.False(await store.RemoveAsync("registry.example:443"));
        Assert.Null(await store.GetAsync("registry.example:443"));
        Assert.NotNull(await store.GetAsync("[::1]:5000"));
    }

    [Theory]
    [InlineData("user:sentinel-secret@registry.example")]
    [InlineData("https://registry.example")]
    [InlineData("registry.example/repo")]
    public async Task Stores_RejectInvalidAuthorityWithoutEchoingInput(string invalidAuthority)
    {
        var inMemory = new InMemoryRegistryCredentialStore();
        var secure = new SecureRegistryCredentialStore(new FakeSecretBackend());

        var inMemoryError = await Assert.ThrowsAsync<ArgumentException>(() => inMemory.GetAsync(invalidAuthority));
        Assert.DoesNotContain(invalidAuthority, inMemoryError.ToString());

        var secureError = await Assert.ThrowsAsync<ArgumentException>(() =>
            secure.SetAsync(invalidAuthority, new RegistryCredential("user", "sentinel-secret")));
        Assert.DoesNotContain(invalidAuthority, secureError.ToString());
        Assert.DoesNotContain("sentinel-secret", secureError.ToString());
    }

    [Fact]
    public async Task SecureStore_RoundTripsViaSecureBackendWithoutWritingPlaintext()
    {
        var backend = new FakeSecretBackend();
        var options = new SecureRegistryCredentialStoreOptions
        {
            StorageDirectory = _tempDirectory,
            AllowInsecurePlaintextFallback = true
        };
        var store = new SecureRegistryCredentialStore(backend, options);

        await store.SetAsync("REGISTRY.example:5000", new RegistryCredential("alice", "s3cr3t:value"));
        var loaded = await store.GetAsync("registry.example:5000");

        Assert.Equal("alice", loaded?.Username);
        Assert.Equal("s3cr3t:value", loaded?.Password);
        Assert.Null(await store.GetAsync("registry.example"));
        Assert.False(Directory.Exists(_tempDirectory));

        Assert.True(await store.RemoveAsync("REGISTRY.example:5000"));
        Assert.False(await store.RemoveAsync("registry.example:5000"));
        Assert.Null(await store.GetAsync("registry.example:5000"));
    }

    [Fact]
    public async Task SecureStore_FailsClosedWhenBackendIsUnavailableWithoutWritingPlaintextOrLeakingSecrets()
    {
        var options = new SecureRegistryCredentialStoreOptions
        {
            StorageDirectory = _tempDirectory,
            AllowInsecurePlaintextFallback = false
        };
        var store = new SecureRegistryCredentialStore(new UnavailableRegistrySecretBackend(), options);

        var setError = await Assert.ThrowsAsync<RegistryCredentialStoreException>(() =>
            store.SetAsync("registry.example", new RegistryCredential("user-sentinel", "password-sentinel")));
        Assert.Null(setError.InnerException);
        Assert.DoesNotContain("user-sentinel", setError.ToString());
        Assert.DoesNotContain("password-sentinel", setError.ToString());
        Assert.DoesNotContain(_tempDirectory, setError.ToString());
        Assert.Contains("AllowInsecurePlaintextFallback", setError.Message);
        Assert.False(Directory.Exists(_tempDirectory));

        await Assert.ThrowsAsync<RegistryCredentialStoreException>(() => store.GetAsync("registry.example"));
        await Assert.ThrowsAsync<RegistryCredentialStoreException>(() => store.RemoveAsync("registry.example"));
    }

    [Fact]
    public async Task SecureStore_DoesNotDowngradeToPlaintextOnSecureBackendError()
    {
        var backend = new FakeSecretBackend { FailWithStoreException = true };
        var options = new SecureRegistryCredentialStoreOptions
        {
            StorageDirectory = _tempDirectory,
            AllowInsecurePlaintextFallback = true
        };
        var store = new SecureRegistryCredentialStore(backend, options);

        await Assert.ThrowsAsync<RegistryCredentialStoreException>(() =>
            store.SetAsync("registry.example", new RegistryCredential("user", "password-sentinel")));
        Assert.False(Directory.Exists(_tempDirectory));
    }

    [Fact]
    public async Task SecureStore_ExplicitInsecureFallbackPersistsWithRestrictivePermissions()
    {
        var options = new SecureRegistryCredentialStoreOptions
        {
            StorageDirectory = _tempDirectory,
            AllowInsecurePlaintextFallback = true
        };
        var writer = new SecureRegistryCredentialStore(new UnavailableRegistrySecretBackend(), options);
        await writer.SetAsync("REGISTRY.example", new RegistryCredential("fallback-user", "fallback-secret"));

        var reader = new SecureRegistryCredentialStore(new UnavailableRegistrySecretBackend(), options);
        var loaded = await reader.GetAsync("registry.example");
        Assert.Equal("fallback-user", loaded?.Username);
        Assert.Equal("fallback-secret", loaded?.Password);

        var fallbackDir = Path.Combine(_tempDirectory, "insecure");
        var fallbackFiles = Directory.GetFiles(fallbackDir, "*.json");
        var fallbackFile = Assert.Single(fallbackFiles);

        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                File.GetUnixFileMode(fallbackDir));
            Assert.Equal(
                UnixFileMode.UserRead | UnixFileMode.UserWrite,
                File.GetUnixFileMode(fallbackFile));
        }

        Assert.True(await reader.RemoveAsync("registry.example"));
        Assert.Null(await reader.GetAsync("registry.example"));
        Assert.Empty(Directory.GetFiles(fallbackDir, "*.json"));
    }

    [Fact]
    public async Task SecureStore_RedactsMalformedStoredPayload()
    {
        var backend = new FakeSecretBackend();
        backend.RawEntries["registry.example"] = "not-json-sentinel-secret";
        var store = new SecureRegistryCredentialStore(backend);

        var error = await Assert.ThrowsAsync<RegistryCredentialStoreException>(() => store.GetAsync("registry.example"));
        Assert.Null(error.InnerException);
        Assert.DoesNotContain("sentinel-secret", error.ToString());
    }

    [Fact]
    public async Task LinuxSecretServiceBackend_UsesStdinAndFailsClosedWithoutDbusOrOnError()
    {
        var noDbus = new LinuxSecretServiceBackend(
            "HelmSharp.Registry",
            (_, _, _) => throw new InvalidOperationException("Should not invoke process without D-Bus."),
            _ => null);
        await Assert.ThrowsAsync<RegistrySecretBackendUnavailableException>(() =>
            noDbus.ReadSecretAsync("registry.example", CancellationToken.None));

        var secrets = new Dictionary<string, string>(StringComparer.Ordinal);
        string? capturedStdin = null;
        IReadOnlyList<string>? capturedArgs = null;

        var backend = new LinuxSecretServiceBackend(
            "HelmSharp.Registry",
            (startInfo, stdin, _) =>
            {
                capturedArgs = startInfo.ArgumentList.ToArray();
                capturedStdin = stdin;
                var command = capturedArgs[0];
                var authority = capturedArgs[^1];

                if (command == "store")
                {
                    secrets[authority] = stdin ?? "";
                    return Task.FromResult(new ProcessExecutionResult(0, "", ""));
                }

                if (command == "lookup")
                {
                    return Task.FromResult(secrets.TryGetValue(authority, out var value)
                        ? new ProcessExecutionResult(0, value, "")
                        : new ProcessExecutionResult(1, "", ""));
                }

                if (command == "clear")
                {
                    secrets.Remove(authority);
                    return Task.FromResult(new ProcessExecutionResult(0, "", ""));
                }

                return Task.FromResult(new ProcessExecutionResult(1, "", "unexpected"));
            },
            name => name == "DBUS_SESSION_BUS_ADDRESS" ? "unix:path=/tmp/fake-bus" : null);

        var store = new SecureRegistryCredentialStore(backend);
        await store.SetAsync("registry.example:5000", new RegistryCredential("linux-user", "linux-secret"));

        // Secret must be passed via stdin, never via process arguments.
        Assert.NotNull(capturedArgs);
        Assert.DoesNotContain(capturedArgs, arg => arg.Contains("linux-secret", StringComparison.Ordinal));
        Assert.Contains("linux-secret", capturedStdin);

        var loaded = await store.GetAsync("registry.example:5000");
        Assert.Equal("linux-secret", loaded?.Password);

        Assert.True(await store.RemoveAsync("registry.example:5000"));
        Assert.False(await store.RemoveAsync("registry.example:5000"));
        Assert.Null(await store.GetAsync("registry.example:5000"));

        var failingBackend = new LinuxSecretServiceBackend(
            "HelmSharp.Registry",
            (_, _, _) => Task.FromResult(new ProcessExecutionResult(1, "", "secret-tool stderr sentinel-secret")),
            name => name == "DBUS_SESSION_BUS_ADDRESS" ? "unix:path=/tmp/fake-bus" : null);
        var failingStore = new SecureRegistryCredentialStore(failingBackend);
        var error = await Assert.ThrowsAsync<RegistryCredentialStoreException>(() => failingStore.GetAsync("registry.example"));
        Assert.DoesNotContain("sentinel-secret", error.ToString());
    }

    [Fact]
    public async Task MacOsKeychainBackend_UsesInteractiveStdinAndHandlesNotFoundAndErrors()
    {
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        IReadOnlyList<string>? storeArgs = null;

        var backend = new MacOsKeychainSecretBackend(
            "HelmSharp.Registry",
            (startInfo, stdin, _) =>
            {
                var args = startInfo.ArgumentList.ToArray();
                if (args is ["-i"])
                {
                    storeArgs = args;
                    var parts = (stdin ?? "").Trim().Split(' ');
                    var authority = parts[5];
                    var encoded = parts[7];
                    entries[authority] = encoded;
                    return Task.FromResult(new ProcessExecutionResult(0, "", ""));
                }

                if (args[0] == "find-generic-password")
                {
                    var authority = args[4];
                    return Task.FromResult(entries.TryGetValue(authority, out var encoded)
                        ? new ProcessExecutionResult(0, encoded + "\n", "")
                        : new ProcessExecutionResult(44, "", "not found"));
                }

                if (args[0] == "delete-generic-password")
                {
                    var authority = args[4];
                    return Task.FromResult(entries.Remove(authority)
                        ? new ProcessExecutionResult(0, "", "")
                        : new ProcessExecutionResult(44, "", "not found"));
                }

                return Task.FromResult(new ProcessExecutionResult(1, "", "unexpected"));
            });

        var store = new SecureRegistryCredentialStore(backend);
        await store.SetAsync("registry.example", new RegistryCredential("mac-user", "mac-secret"));

        Assert.Equal(["-i"], storeArgs);
        var loaded = await store.GetAsync("registry.example");
        Assert.Equal("mac-user", loaded?.Username);
        Assert.Equal("mac-secret", loaded?.Password);

        Assert.True(await store.RemoveAsync("registry.example"));
        Assert.False(await store.RemoveAsync("registry.example"));
        Assert.Null(await store.GetAsync("registry.example"));

        // Interactive mode errors may exit 0 while writing to stderr; treat non-empty stderr as failure.
        var stderrFailingBackend = new MacOsKeychainSecretBackend(
            "HelmSharp.Registry",
            (_, _, _) => Task.FromResult(new ProcessExecutionResult(0, "", "security: sentinel-secret denied")));
        var failingStore = new SecureRegistryCredentialStore(stderrFailingBackend);
        var error = await Assert.ThrowsAsync<RegistryCredentialStoreException>(() =>
            failingStore.SetAsync("registry.example", new RegistryCredential("mac-user", "mac-secret")));
        Assert.DoesNotContain("sentinel-secret", error.ToString());
        Assert.DoesNotContain("mac-secret", error.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("HelmSharp Registry")]
    [InlineData("HelmSharp\"Registry")]
    [InlineData("HelmSharp;rm")]
    public void SecureStoreOptions_RejectsUnsafeServiceName(string serviceName)
    {
        var options = new SecureRegistryCredentialStoreOptions { ServiceName = serviceName };
        var error = Assert.Throws<ArgumentException>(() => new SecureRegistryCredentialStore(new FakeSecretBackend(), options));
        Assert.DoesNotContain(serviceName.Length > 0 ? serviceName : "unused", error.Message);
    }

    [Fact]
    public async Task Stores_HonorCancellationBeforeAccessingBackend()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var inMemory = new InMemoryRegistryCredentialStore();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            inMemory.SetAsync("registry.example", new RegistryCredential("user", "secret"), cancellation.Token));

        var secure = new SecureRegistryCredentialStore(new UnavailableRegistrySecretBackend());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            secure.GetAsync("registry.example", cancellation.Token));
    }

    [Fact]
    public async Task PlatformBackends_DoNotDowngradeToPlaintextOnRejectedSecureOperations()
    {
        var fallbackOptions = new SecureRegistryCredentialStoreOptions
        {
            StorageDirectory = _tempDirectory,
            AllowInsecurePlaintextFallback = true
        };

        // Linux Secret Service rejecting a store operation must throw RegistryCredentialStoreException without writing plaintext.
        var linuxRejected = new LinuxSecretServiceBackend(
            "HelmSharp.Registry",
            (_, _, _) => Task.FromResult(new ProcessExecutionResult(1, "", "secret-tool: keyring is locked")),
            name => name == "DBUS_SESSION_BUS_ADDRESS" ? "unix:path=/tmp/fake-bus" : null);
        var linuxRejectedStore = new SecureRegistryCredentialStore(linuxRejected, fallbackOptions);
        await Assert.ThrowsAsync<RegistryCredentialStoreException>(() =>
            linuxRejectedStore.SetAsync("registry.example", new RegistryCredential("user", "secret-sentinel")));
        Assert.False(Directory.Exists(_tempDirectory));

        // macOS Keychain rejecting an operation must also throw RegistryCredentialStoreException without writing plaintext.
        var macRejected = new MacOsKeychainSecretBackend(
            "HelmSharp.Registry",
            (_, _, _) => Task.FromResult(new ProcessExecutionResult(0, "", "security: User interaction is not allowed.")));
        var macRejectedStore = new SecureRegistryCredentialStore(macRejected, fallbackOptions);
        await Assert.ThrowsAsync<RegistryCredentialStoreException>(() =>
            macRejectedStore.SetAsync("registry.example", new RegistryCredential("user", "secret-sentinel")));
        Assert.False(Directory.Exists(_tempDirectory));

        // Confirmed backend unavailability (D-Bus ServiceUnknown / macOS errSecNoDefaultKeychain) activates explicit fallback.
        var linuxUnavailable = new LinuxSecretServiceBackend(
            "HelmSharp.Registry",
            (_, _, _) => Task.FromResult(new ProcessExecutionResult(1, "", "org.freedesktop.DBus.Error.ServiceUnknown: org.freedesktop.secrets")),
            name => name == "DBUS_SESSION_BUS_ADDRESS" ? "unix:path=/tmp/fake-bus" : null);
        var linuxFallbackStore = new SecureRegistryCredentialStore(linuxUnavailable, fallbackOptions);
        await linuxFallbackStore.SetAsync("linux-fallback.example", new RegistryCredential("user", "linux-fallback-secret"));
        Assert.Equal("linux-fallback-secret", (await linuxFallbackStore.GetAsync("linux-fallback.example"))?.Password);

        var macUnavailable = new MacOsKeychainSecretBackend(
            "HelmSharp.Registry",
            (_, _, _) => Task.FromResult(new ProcessExecutionResult(50, "", "No default keychain")));
        var macFallbackStore = new SecureRegistryCredentialStore(macUnavailable, fallbackOptions);
        await macFallbackStore.SetAsync("mac-fallback.example", new RegistryCredential("user", "mac-fallback-secret"));
        Assert.Equal("mac-fallback-secret", (await macFallbackStore.GetAsync("mac-fallback.example"))?.Password);
    }

    [Fact]
    public async Task MacOsKeychainBackend_RejectsOversizedCredentialBeforeInvokingProcess()
    {
        var invoked = false;
        var backend = new MacOsKeychainSecretBackend(
            "HelmSharp.Registry",
            (_, _, _) =>
            {
                invoked = true;
                return Task.FromResult(new ProcessExecutionResult(0, "", ""));
            });
        var store = new SecureRegistryCredentialStore(backend);
        var oversizedSecret = new string('x', 3500) + "sentinel-secret";

        var error = await Assert.ThrowsAsync<RegistryCredentialStoreException>(() =>
            store.SetAsync("registry.example", new RegistryCredential("mac-user", oversizedSecret)));
        Assert.False(invoked);
        Assert.DoesNotContain("sentinel-secret", error.ToString());
        Assert.Contains("maximum length", error.Message);
    }

    [Fact]
    public async Task SecureStore_ConcurrentFallbackInstancesDoNotClobberDistinctAuthorities()
    {
        var authorities = Enumerable.Range(1, 12).Select(i => $"registry-{i}.example:5000").ToArray();

        await Task.WhenAll(authorities.Select(authority =>
        {
            var instance = new SecureRegistryCredentialStore(
                new UnavailableRegistrySecretBackend(),
                new SecureRegistryCredentialStoreOptions
                {
                    StorageDirectory = _tempDirectory,
                    AllowInsecurePlaintextFallback = true
                });
            return instance.SetAsync(authority, new RegistryCredential($"user-{authority}", $"secret-{authority}"));
        }));

        var verifier = new SecureRegistryCredentialStore(
            new UnavailableRegistrySecretBackend(),
            new SecureRegistryCredentialStoreOptions
            {
                StorageDirectory = _tempDirectory,
                AllowInsecurePlaintextFallback = true
            });
        foreach (var authority in authorities)
            Assert.Equal($"secret-{authority}", (await verifier.GetAsync(authority))?.Password);
    }

    [Fact]
    public async Task SecureStore_RemoveAndSetCleanUpStaleFallbackEntryWhenPrimaryBecomesAvailable()
    {
        var options = new SecureRegistryCredentialStoreOptions
        {
            StorageDirectory = _tempDirectory,
            AllowInsecurePlaintextFallback = true
        };
        var unavailableStore = new SecureRegistryCredentialStore(new UnavailableRegistrySecretBackend(), options);
        await unavailableStore.SetAsync("registry.example", new RegistryCredential("fallback-user", "fallback-secret"));
        await unavailableStore.SetAsync("other.example", new RegistryCredential("other-user", "other-secret"));

        // Primary backend becomes available: RemoveAsync must delete the fallback copy and report true.
        var primaryBackend = new FakeSecretBackend();
        var availableStore = new SecureRegistryCredentialStore(primaryBackend, options);
        Assert.True(await availableStore.RemoveAsync("registry.example"));
        Assert.False(await availableStore.RemoveAsync("registry.example"));

        // Primary SetAsync for other.example must also remove its stale plaintext fallback file.
        await availableStore.SetAsync("other.example", new RegistryCredential("secure-user", "secure-secret"));

        // When primary becomes unavailable again, neither authority should resurrect a stale plaintext secret.
        Assert.Null(await unavailableStore.GetAsync("registry.example"));
        Assert.Null(await unavailableStore.GetAsync("other.example"));
        Assert.Empty(Directory.GetFiles(Path.Combine(_tempDirectory, "insecure"), "*.json"));
    }

    [Fact]
    public async Task CredentialProcessRunner_TerminatesHelperWhenCanceledDuringStdinWrite()
    {
        if (OperatingSystem.IsWindows())
            return;

        // Child sleeps without reading stdin; a 2 MiB payload blocks StandardInput.WriteAsync until canceled.
        var startInfo = new System.Diagnostics.ProcessStartInfo("/bin/sh");
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add("sleep 30");

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        var oversizedInput = new string('a', 2 * 1024 * 1024);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CredentialProcessRunner.RunAsync(startInfo, oversizedInput, cts.Token));
        sw.Stop();

        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
            Directory.Delete(_tempDirectory, recursive: true);
    }

    private sealed class FakeSecretBackend : IRegistrySecretBackend
    {
        public Dictionary<string, string> RawEntries { get; } = new(StringComparer.Ordinal);

        public bool FailWithStoreException { get; init; }

        public Task<string?> ReadSecretAsync(string authority, CancellationToken cancellationToken)
        {
            if (FailWithStoreException)
                throw new RegistryCredentialStoreException("Simulated secure backend failure.");

            return Task.FromResult(RawEntries.TryGetValue(authority, out var value) ? value : null);
        }

        public Task WriteSecretAsync(string authority, string secretPayload, CancellationToken cancellationToken)
        {
            if (FailWithStoreException)
                throw new RegistryCredentialStoreException("Simulated secure backend failure.");

            RawEntries[authority] = secretPayload;
            return Task.CompletedTask;
        }

        public Task<bool> DeleteSecretAsync(string authority, CancellationToken cancellationToken)
        {
            if (FailWithStoreException)
                throw new RegistryCredentialStoreException("Simulated secure backend failure.");

            return Task.FromResult(RawEntries.Remove(authority));
        }
    }
}
