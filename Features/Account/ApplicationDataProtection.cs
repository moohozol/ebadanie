#nullable enable
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Options;

namespace Ebadanie.Features.Account;

internal static class ApplicationDataProtection
{
    internal const string KeyDirectory = "/home/ASP.NET/ebadanie-auth-keys";
    internal const string ApplicationName = "ebadanie";
    private const string KeySetting = "DataProtection:KeyVaultKeyUri";

    internal static void AddApplicationDataProtection(
        this IServiceCollection services, IHostEnvironment environment, IConfiguration configuration)
    {
        if (environment.IsDevelopment())
            return;

        var uri = ParseKeyUri(configuration[KeySetting]);
        services.AddDataProtection()
            .SetApplicationName(ApplicationName)
            .PersistKeysToFileSystem(new DirectoryInfo(KeyDirectory))
            .ProtectKeysWithAzureKeyVault(uri, new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned));
    }

    internal static Uri ParseKeyUri(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort ||
            !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment) ||
            !Regex.IsMatch(uri.Host, @"^[a-z0-9-]+\.vault\.azure\.net$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ||
            !Regex.IsMatch(uri.AbsolutePath, @"^/keys/[a-z0-9-]{1,127}/?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        {
            throw new InvalidOperationException($"{KeySetting} must be a versionless HTTPS Azure Key Vault key URI.");
        }

        return uri;
    }

    internal static void VerifyReady(IServiceProvider services, string directory, Uri keyUri)
    {
        Directory.CreateDirectory(directory);
        var probe = Path.Combine(directory, Path.GetRandomFileName());
        using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
        {
        }

        VerifyStoredKeys(services, keyUri);
        var protector = services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("ebadanie.startup-verification");
        var challenge = Guid.NewGuid().ToString("N");
        if (protector.Unprotect(protector.Protect(challenge)) != challenge)
            throw new InvalidOperationException("Data Protection startup verification failed.");
        VerifyStoredKeys(services, keyUri);
        var keys = services.GetRequiredService<IKeyManager>().GetAllKeys();
        if (keys.Count == 0)
            throw new InvalidOperationException("Data Protection did not persist a key.");
        foreach (var key in keys.Where(key => !key.IsRevoked))
            _ = key.CreateEncryptor() ?? throw new InvalidOperationException("Data Protection key could not be decrypted.");
    }

    private static void VerifyStoredKeys(IServiceProvider services, Uri keyUri)
    {
        var repository = services.GetRequiredService<IOptions<KeyManagementOptions>>().Value.XmlRepository
            ?? throw new InvalidOperationException("Data Protection key repository is not configured.");
        XName encryptedSecret = XName.Get("encryptedSecret", "http://schemas.asp.net/2015/03/dataProtection");
        var expectedPrefix = keyUri.AbsoluteUri.TrimEnd('/') + "/";

        foreach (var key in repository.GetAllElements().Where(element => element.Name.LocalName == "key"))
        {
            var secrets = key.Descendants(encryptedSecret).ToArray();
            var encrypted = secrets.Length == 1 ? secrets[0].Element("encryptedKey") : null;
            var decryptor = (string?)secrets.SingleOrDefault()?.Attribute("decryptorType");
            var keyId = (string?)encrypted?.Element("kid");
            if (decryptor is null ||
                !decryptor.StartsWith("Azure.Extensions.AspNetCore.DataProtection.Keys.AzureKeyVaultXmlDecryptor,", StringComparison.Ordinal) ||
                keyId is null || !keyId.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase) ||
                keyId.Length == expectedPrefix.Length || keyId[expectedPrefix.Length..].Contains('/') ||
                key.Descendants().Any(element => element.Name.LocalName == "masterKey"))
            {
                throw new InvalidOperationException("Data Protection key ring contains a key not protected by the configured Key Vault key.");
            }
        }
    }
}
