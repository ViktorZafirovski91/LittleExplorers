using System.Security.Cryptography;
using System.Text;

namespace LittleExplorers.Modules.Content.Services;

/// <summary>
/// Release signing settings (ADR-0004 addendum). The private key is a secret: supply it through an environment
/// variable or the host's secret store (<c>Content__Signing__PrivateKeyPem</c>), never a committed file.
/// </summary>
public sealed class SigningOptions
{
    /// <summary>ECDSA P-256 private key in PEM (PKCS#8 or SEC1). Empty = releases are published unsigned.</summary>
    public string? PrivateKeyPem { get; set; }

    /// <summary>When true the app refuses to start without a valid key, so production can never publish unsigned.</summary>
    public bool Required { get; set; }

    /// <summary>Public keys (PEM) of earlier signing keys, still served so apps can verify older releases.</summary>
    public string[] RetiredPublicKeysPem { get; set; } = [];
}

public sealed record SignatureInfo(string Algorithm, string KeyId, string Signature);

public sealed record PublicKeyInfo(string KeyId, string PublicKeyPem, bool Active);

/// <summary>Signs release payloads with ECDSA P-256 / SHA-256 ("ES256", IEEE P1363 r||s, Base64) using the configured key.</summary>
public sealed class ReleaseSigner : IDisposable
{
    public const string Algorithm = "ES256";

    private readonly ECDsa? _key;
    private readonly object _lock = new();
    private readonly List<PublicKeyInfo> _publicKeys = [];
    private readonly string? _keyId;

    public ReleaseSigner(SigningOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!string.IsNullOrWhiteSpace(options.PrivateKeyPem))
        {
            _key = ReleaseSignature.LoadPrivateKey(options.PrivateKeyPem);
            _keyId = ReleaseSignature.KeyIdOf(_key);
            _publicKeys.Add(new PublicKeyInfo(_keyId, _key.ExportSubjectPublicKeyInfoPem(), true));
        }
        else if (options.Required)
        {
            throw new InvalidOperationException("Content:Signing:Required is true but Content:Signing:PrivateKeyPem is not set.");
        }
        foreach (var pem in options.RetiredPublicKeysPem.Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            using var retired = ReleaseSignature.LoadPublicKey(pem);
            var id = ReleaseSignature.KeyIdOf(retired);
            if (_publicKeys.All(k => k.KeyId != id)) _publicKeys.Add(new PublicKeyInfo(id, retired.ExportSubjectPublicKeyInfoPem(), false));
        }
    }

    public bool IsConfigured => _key is not null;

    public IReadOnlyList<PublicKeyInfo> PublicKeys => _publicKeys;

    /// <summary>Signs the exact UTF-8 bytes of <paramref name="payloadJson"/>; null when no key is configured.</summary>
    public SignatureInfo? Sign(string payloadJson)
    {
        if (_key is null || _keyId is null) return null;
        byte[] signature;
        lock (_lock)
            signature = _key.SignData(Encoding.UTF8.GetBytes(payloadJson), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return new SignatureInfo(Algorithm, _keyId, Convert.ToBase64String(signature));
    }

    public void Dispose() => _key?.Dispose();
}

/// <summary>
/// Verification helper: what an app (or a test) does with a downloaded release. Never throws on malformed input;
/// any problem is simply "not valid".
/// </summary>
public static class ReleaseSignature
{
    public static bool Verify(string publicKeyPem, ReadOnlySpan<byte> payload, string signatureBase64)
    {
        try
        {
            var signature = Convert.FromBase64String(signatureBase64);
            if (signature.Length != 64) return false;
            using var key = LoadPublicKey(publicKeyPem);
            return key.VerifyData(payload, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Verifies against a set of trusted keys, choosing the key by <paramref name="keyId"/>.</summary>
    public static bool Verify(IEnumerable<PublicKeyInfo> trusted, string keyId, ReadOnlySpan<byte> payload, string signatureBase64)
    {
        var key = trusted.FirstOrDefault(k => k.KeyId == keyId);
        return key is not null && Verify(key.PublicKeyPem, payload, signatureBase64);
    }

    /// <summary>Key id = first 16 hex characters of SHA-256 over the DER public key, so it needs no configuration.</summary>
    public static string KeyIdOf(ECDsa key) =>
        Convert.ToHexString(SHA256.HashData(key.ExportSubjectPublicKeyInfo())).ToLowerInvariant()[..16];

    internal static ECDsa LoadPrivateKey(string pem)
    {
        var key = ECDsa.Create();
        try
        {
            key.ImportFromPem(NormalisePem(pem));
            RequireP256(key);
            return key;
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            key.Dispose();
            throw new InvalidOperationException("Content:Signing:PrivateKeyPem is not a valid ECDSA P-256 private key in PEM format.", ex);
        }
        catch
        {
            key.Dispose();
            throw;
        }
    }

    internal static ECDsa LoadPublicKey(string pem)
    {
        var key = ECDsa.Create();
        try
        {
            key.ImportFromPem(NormalisePem(pem));
            RequireP256(key);
            return key;
        }
        catch
        {
            key.Dispose();
            throw;
        }
    }

    // Environment variables often carry PEM with literal "\n" sequences instead of line breaks.
    private static string NormalisePem(string pem) => pem.Replace("\\n", "\n", StringComparison.Ordinal).Trim();

    private static void RequireP256(ECDsa key)
    {
        var oid = key.ExportParameters(false).Curve.Oid;
        if (oid.Value != "1.2.840.10045.3.1.7" && oid.FriendlyName != "nistP256")
            throw new CryptographicException("Only the NIST P-256 curve is supported.");
    }
}
