using System.Net.Http;
using System.Net.Http.Headers;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace CertifBuddy.Desktop;

internal sealed class UpdateClient : IDisposable
{
    private const string MetadataUrl = "https://certifbuddy.blob.core.windows.net/certifbuddy/latest.json";
    private const string ReleaseBaseUrl = "https://certifbuddy.blob.core.windows.net/certifbuddy/releases/";
    private static readonly TimeSpan MetadataTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan InstallerDownloadTimeout = TimeSpan.FromMinutes(15);
    private readonly HttpClient _httpClient;
    private readonly Func<string, bool>? _verifySignature;
    private readonly bool _ownsHttpClient;

    internal UpdateClient(HttpClient? httpClient = null, Func<string, bool>? verifySignature = null)
    {
        _ownsHttpClient = httpClient is null;
        _httpClient = httpClient ?? new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        _httpClient.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };
        _verifySignature = verifySignature ?? VerifyAuthenticodeSignature;
    }

    internal async Task<UpdateResult> CheckAndOfferAsync(
        string downloadDirectory,
        Func<UpdateMetadata, Task<bool>>? confirm = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var metadataTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            metadataTimeout.CancelAfter(MetadataTimeout);
            using var response = await _httpClient.GetAsync(MetadataUrl, metadataTimeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                return UpdateResult.Failed("UpdateFailureMetadataUnavailable");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(metadataTimeout.Token);
            var metadata = await JsonSerializer.DeserializeAsync<UpdateMetadata>(stream,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, metadataTimeout.Token);
            if (metadata is null || !IsValidMetadata(metadata))
            {
                return UpdateResult.Failed("UpdateFailureMetadataInvalid");
            }
            if (!Version.TryParse(GetApplicationVersion(), out var current))
            {
                return UpdateResult.Failed("UpdateFailureCurrentVersion");
            }
            if (!Version.TryParse(metadata.Version, out var available))
            {
                return UpdateResult.Failed("UpdateFailureMetadataInvalid");
            }
            if (available <= current)
            {
                return UpdateResult.Current();
            }
            if (confirm is not null && !await confirm(metadata))
            {
                return UpdateResult.Cancelled();
            }

            Directory.CreateDirectory(downloadDirectory);
            var installerPath = Path.Combine(downloadDirectory,
                $"CertifBuddy-{metadata.Version}-Setup.exe");
            var failure = await DownloadVerifiedInstallerAsync(metadata, installerPath, cancellationToken);
            if (failure is not null)
            {
                return UpdateResult.Failed(failure);
            }
            return UpdateResult.Ready(installerPath);
        }
        catch (HttpRequestException)
        {
            return UpdateResult.Failed("UpdateFailureNetwork");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return UpdateResult.Failed("UpdateFailureTimeout");
        }
        catch (JsonException)
        {
            return UpdateResult.Failed("UpdateFailureMetadataInvalid");
        }
        catch (IOException)
        {
            return UpdateResult.Failed("UpdateFailureSave");
        }
        catch (UnauthorizedAccessException)
        {
            return UpdateResult.Failed("UpdateFailureAccess");
        }
        catch (CryptographicException)
        {
            return UpdateResult.Failed("UpdateFailureSignature");
        }
    }

    internal static string GetApplicationVersion()
    {
        var informationalVersion =
            typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? typeof(App).Assembly.GetName().Version?.ToString()
            ?? "0.0.0";
        var metadataSeparator = informationalVersion.IndexOf('+');
        return metadataSeparator >= 0
            ? informationalVersion[..metadataSeparator]
            : informationalVersion;
    }

    private static bool IsValidMetadata(UpdateMetadata metadata)
    {
        if (!Version.TryParse(metadata.Version, out var version) ||
            version.Build < 0 ||
            !Uri.TryCreate(metadata.Url, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(
                metadata.Url,
                $"{ReleaseBaseUrl}{metadata.Version}/CertifBuddy-{metadata.Version}-Setup.exe",
                StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(metadata.Sha256) ||
            metadata.Sha256.Length != 64)
        {
            return false;
        }
        return metadata.Sha256.All(character =>
            character is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F');
    }

    private static bool VerifySha256(string path, string expected)
    {
        using var stream = File.OpenRead(path);
        var actual = Convert.ToHexString(SHA256.HashData(stream));
        return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string?> DownloadVerifiedInstallerAsync(
        UpdateMetadata metadata,
        string installerPath,
        CancellationToken cancellationToken)
    {
        var temporaryPath = $"{installerPath}.download";
        using var downloadTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        downloadTimeout.CancelAfter(InstallerDownloadTimeout);
        try
        {
            using var response = await _httpClient.GetAsync(
                metadata.Url,
                HttpCompletionOption.ResponseHeadersRead,
                downloadTimeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                return "UpdateFailureDownload";
            }
            await using (var source = await response.Content.ReadAsStreamAsync(downloadTimeout.Token))
            await using (var destination = File.Create(temporaryPath))
            {
                await source.CopyToAsync(destination, downloadTimeout.Token);
            }
            if (!VerifySha256(temporaryPath, metadata.Sha256))
            {
                return "UpdateFailureHash";
            }
            if (_verifySignature is not null && !_verifySignature(temporaryPath))
            {
                return "UpdateFailureSignature";
            }

            File.Move(temporaryPath, installerPath, overwrite: true);
            return null;
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static bool VerifyAuthenticodeSignature(string path)
    {
        var expectedThumbprint = typeof(App).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .SingleOrDefault(attribute => attribute.Key == "CertifBuddy.AuthenticodeSignerThumbprint")
            ?.Value;
        return VerifyAuthenticodeSignature(path, expectedThumbprint);
    }

    internal static bool VerifyAuthenticodeSignature(string path, string? expectedThumbprint)
    {
        if (string.IsNullOrWhiteSpace(expectedThumbprint))
        {
            return false;
        }

        var fileInfo = new WinTrustFileInfo
        {
            cbStruct = (uint)Marshal.SizeOf<WinTrustFileInfo>(),
            pcwszFilePath = path,
            hFile = IntPtr.Zero,
            pgKnownSubject = IntPtr.Zero
        };
        var fileInfoPointer = Marshal.AllocHGlobal(Marshal.SizeOf<WinTrustFileInfo>());
        var fileInfoInitialized = false;
        try
        {
            Marshal.StructureToPtr(fileInfo, fileInfoPointer, false);
            fileInfoInitialized = true;
            var trustData = new WinTrustData
            {
                cbStruct = (uint)Marshal.SizeOf<WinTrustData>(),
                dwUIChoice = WinTrustDataNone,
                fdwRevocationChecks = WinTrustRevocationCheckWholeChain,
                dwUnionChoice = 1,
                dwStateAction = 0,
                dwProvFlags = WinTrustRevocationCheckChainExcludeRoot,
                pwszURLReference = IntPtr.Zero,
                hWVTStateData = IntPtr.Zero,
                pPolicyCallbackData = IntPtr.Zero,
                pSIPClientData = IntPtr.Zero,
                pInfo = fileInfoPointer,
                pSignatureSettings = IntPtr.Zero
            };
            var actionGuid = WinTrustActionGuid;
            var trustResult = WinVerifyTrust(IntPtr.Zero, ref actionGuid, ref trustData);
            if (trustResult != 0 && trustResult != CertEUntrustedRoot)
            {
                return false;
            }

#pragma warning disable SYSLIB0057 // Extract the signer certificate embedded in this Authenticode-signed file.
            using var certificate = X509Certificate.CreateFromSignedFile(path);
#pragma warning restore SYSLIB0057
            if (!string.Equals(certificate.GetCertHashString(), expectedThumbprint, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if (trustResult == 0)
            {
                return true;
            }

            // Trust only the pinned self-signed certificate for this check, without modifying Windows stores.
            using var signer = X509CertificateLoader.LoadCertificate(certificate.Export(X509ContentType.Cert));
            if (!signer.SubjectName.RawData.AsSpan().SequenceEqual(signer.IssuerName.RawData))
            {
                return false;
            }
            using var chain = new X509Chain();
            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.CustomTrustStore.Add(signer);
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            chain.ChainPolicy.ApplicationPolicy.Add(new Oid("1.3.6.1.5.5.7.3.3"));
            return chain.Build(signer);
        }
        finally
        {
            if (fileInfoInitialized)
            {
                Marshal.DestroyStructure<WinTrustFileInfo>(fileInfoPointer);
            }
            Marshal.FreeHGlobal(fileInfoPointer);
        }
    }

    private static readonly Guid WinTrustActionGuid =
        new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
    private const uint WinTrustDataNone = 2;
    private const int CertEUntrustedRoot = unchecked((int)0x800B0109);
    private const uint WinTrustRevocationCheckWholeChain = 1;
    private const uint WinTrustRevocationCheckChainExcludeRoot = 0x80;

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid pgActionID, ref WinTrustData pWTD);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WinTrustFileInfo
    {
        public uint cbStruct;
        [MarshalAs(UnmanagedType.LPWStr)] public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustData
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pInfo;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }
}

internal sealed class UpdateMetadata
{
    public string Version { get; init; } = "";
    public string Url { get; init; } = "";
    public string Sha256 { get; init; } = "";
}

internal sealed class UpdateResult
{
    public UpdateResultKind Kind { get; }
    public string? InstallerPath { get; }
    public string? MessageKey { get; }

    private UpdateResult(UpdateResultKind kind, string? installerPath = null, string? messageKey = null)
    {
        Kind = kind;
        InstallerPath = installerPath;
        MessageKey = messageKey;
    }

    internal static UpdateResult Ready(string path) => new(UpdateResultKind.Ready, installerPath: path);
    internal static UpdateResult Failed(string messageKey) => new(UpdateResultKind.Failed, messageKey: messageKey);
    internal static UpdateResult Current() => new(UpdateResultKind.Current);
    internal static UpdateResult Cancelled() => new(UpdateResultKind.Cancelled);
}

internal enum UpdateResultKind
{
    Ready,
    Failed,
    Current,
    Cancelled
}
