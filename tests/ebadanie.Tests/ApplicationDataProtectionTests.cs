using System.Security.Cryptography;
using Azure.Core.Cryptography;
using Ebadanie.Features.Account;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;

namespace Ebadanie.Tests;

public sealed class ApplicationDataProtectionTests
{
    private const string ValidKeyUri = "https://example.vault.azure.net/keys/ebadanie-dataprotection";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("http://example.vault.azure.net/keys/key")]
    [InlineData("https://example.vault.azure.net/secrets/key")]
    [InlineData("https://example.vault.azure.net/keys/key/version")]
    [InlineData("https://example.vault.azure.net/keys/key?secret=1")]
    [InlineData("https://example.vault.azure.net.evil.test/keys/key")]
    public void InvalidProductionKeyUriFailsClosed(string? uri)
    {
        var services = new ServiceCollection().AddLogging();
        var config = Configuration(uri);
        Assert.Throws<InvalidOperationException>(() =>
            services.AddApplicationDataProtection(Environment("Production"), config));
    }

    [Fact]
    public void DevelopmentDoesNotRequireAzure()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddApplicationDataProtection(Environment("Development"), Configuration(null));
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(IDataProtectionProvider));
    }

    [Fact]
    public void ProductionUsesFileRepositoryAndKeyVaultEncryptor()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddApplicationDataProtection(Environment("Production"), Configuration(ValidKeyUri));
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<KeyManagementOptions>>().Value;
        var repository = Assert.IsType<FileSystemXmlRepository>(options.XmlRepository);
        Assert.Equal(new DirectoryInfo(ApplicationDataProtection.KeyDirectory).FullName, repository.Directory.FullName);
        Assert.Equal("Azure.Extensions.AspNetCore.DataProtection.Keys", options.XmlEncryptor!.GetType().Assembly.GetName().Name);
        Assert.Equal(ApplicationDataProtection.ApplicationName,
            provider.GetRequiredService<IOptions<DataProtectionOptions>>().Value.ApplicationDiscriminator);
    }

    [Fact]
    public void ReadinessPersistsProtectedKeysAndTheySurviveProviderRestart()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ebadanie-dp-test-{Guid.NewGuid():N}");
        try
        {
            using var key = new TestKey();
            string payload;
            using (var first = CreateTestProvider(path, key))
            {
                ApplicationDataProtection.VerifyReady(first, path, new Uri(ValidKeyUri));
                payload = first.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Protect("sample");
            }
            Assert.Single(Directory.GetFiles(path, "key-*.xml"));
            var xml = File.ReadAllText(Directory.GetFiles(path, "key-*.xml")[0]);
            Assert.Contains("encryptedSecret", xml);
            Assert.DoesNotContain("masterKey", xml);
            using var second = CreateTestProvider(path, key);
            ApplicationDataProtection.VerifyReady(second, path, new Uri(ValidKeyUri));
            Assert.Equal("sample", second.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Unprotect(payload));
        }
        finally
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public void ReadinessFailsIfKeyEncryptionFails()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ebadanie-dp-test-{Guid.NewGuid():N}");
        try
        {
            using var key = new TestKey { Unavailable = true };
            using var provider = CreateTestProvider(path, key);
            Assert.ThrowsAny<Exception>(() => ApplicationDataProtection.VerifyReady(provider, path, new Uri(ValidKeyUri)));
            Assert.Empty(Directory.GetFiles(path, "key-*.xml"));
        }
        finally
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public void ReadinessRejectsExistingUnencryptedKeys()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ebadanie-dp-test-{Guid.NewGuid():N}");
        try
        {
            var services = new ServiceCollection().AddLogging();
            services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(path));
            using (var unprotected = services.BuildServiceProvider())
                unprotected.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Protect("sample");
            using var key = new TestKey();
            using var provider = CreateTestProvider(path, key);
            Assert.Throws<InvalidOperationException>(() =>
                ApplicationDataProtection.VerifyReady(provider, path, new Uri(ValidKeyUri)));
        }
        finally
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public void ReadinessFailsIfStoredKeyCannotBeUnwrapped()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ebadanie-dp-test-{Guid.NewGuid():N}");
        try
        {
            using var key = new TestKey();
            using (var first = CreateTestProvider(path, key))
                ApplicationDataProtection.VerifyReady(first, path, new Uri(ValidKeyUri));
            key.UnwrapUnavailable = true;
            using var second = CreateTestProvider(path, key);
            Assert.ThrowsAny<Exception>(() =>
                ApplicationDataProtection.VerifyReady(second, path, new Uri(ValidKeyUri)));
        }
        finally
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public void ReadinessRejectsKeyFromDifferentVaultKey()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ebadanie-dp-test-{Guid.NewGuid():N}");
        try
        {
            using var key = new TestKey();
            using var provider = CreateTestProvider(path, key);
            ApplicationDataProtection.VerifyReady(provider, path, new Uri(ValidKeyUri));
            Assert.Throws<InvalidOperationException>(() =>
                ApplicationDataProtection.VerifyReady(provider, path, new Uri("https://example.vault.azure.net/keys/other-key")));
        }
        finally
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public void ReadinessFailsIfKeyDirectoryCannotBeCreated()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ebadanie-dp-test-{Guid.NewGuid():N}");
        try
        {
            File.WriteAllText(path, "");
            using var key = new TestKey();
            using var provider = CreateTestProvider(path, key);
            Assert.ThrowsAny<IOException>(() =>
                ApplicationDataProtection.VerifyReady(provider, path, new Uri(ValidKeyUri)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static ServiceProvider CreateTestProvider(string path, TestKey key)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddDataProtection().SetApplicationName(ApplicationDataProtection.ApplicationName)
            .PersistKeysToFileSystem(new DirectoryInfo(path))
            .ProtectKeysWithAzureKeyVault(new Uri(ValidKeyUri), key);
        return services.BuildServiceProvider();
    }

    private static IConfiguration Configuration(string? uri) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DataProtection:KeyVaultKeyUri"] = uri
        }).Build();

    private static IHostEnvironment Environment(string name) => new TestEnvironment { EnvironmentName = name };

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "";
        public string ApplicationName { get; set; } = "";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class TestKey : IKeyEncryptionKey, IKeyEncryptionKeyResolver, IDisposable
    {
        private readonly RSA rsa = RSA.Create(2048);
        public bool Unavailable { get; set; }
        public bool UnwrapUnavailable { get; set; }
        public string KeyId => ValidKeyUri + "/test-version";

        public IKeyEncryptionKey Resolve(string keyId, CancellationToken cancellationToken = default)
        {
            if (Unavailable)
                throw new InvalidOperationException("Simulated key encryption failure.");
            return this;
        }
        public Task<IKeyEncryptionKey> ResolveAsync(string keyId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Resolve(keyId, cancellationToken));
        public byte[] WrapKey(string algorithm, ReadOnlyMemory<byte> key, CancellationToken cancellationToken = default) =>
            rsa.Encrypt(key.ToArray(), RSAEncryptionPadding.OaepSHA1);
        public Task<byte[]> WrapKeyAsync(string algorithm, ReadOnlyMemory<byte> key, CancellationToken cancellationToken = default) =>
            Task.FromResult(WrapKey(algorithm, key, cancellationToken));
        public byte[] UnwrapKey(string algorithm, ReadOnlyMemory<byte> key, CancellationToken cancellationToken = default)
        {
            if (UnwrapUnavailable)
                throw new InvalidOperationException("Simulated key unwrapping failure.");
            return rsa.Decrypt(key.ToArray(), RSAEncryptionPadding.OaepSHA1);
        }
        public Task<byte[]> UnwrapKeyAsync(string algorithm, ReadOnlyMemory<byte> key, CancellationToken cancellationToken = default) =>
            Task.FromResult(UnwrapKey(algorithm, key, cancellationToken));
        public void Dispose() => rsa.Dispose();
    }
}
