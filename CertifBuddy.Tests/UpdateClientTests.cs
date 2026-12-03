using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class UpdateClientTests
{
    [TestMethod]
    [DataRow("9.0.0")]
    [DataRow("9.0.0.7")]
    public async Task CheckAndOfferAsync_VerifiesHashAndRequiresConfirmation(string version)
    {
        var installerBytes = Encoding.UTF8.GetBytes("signed installer");
        var sha256 = Convert.ToHexString(SHA256.HashData(installerBytes)).ToLowerInvariant();
        var metadata = $$"""
            {"version":"{{version}}","url":"https://certifbuddy.blob.core.windows.net/certifbuddy/releases/{{version}}/CertifBuddy-{{version}}-Setup.exe","sha256":"{{sha256}}"}
            """;
        var handler = new UpdateHandler(metadata, installerBytes);
        using var httpClient = new HttpClient(handler);
        using var updateClient = new UpdateClient(httpClient, _ => true);
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var declined = await updateClient.CheckAndOfferAsync(directory, _ => Task.FromResult(false));
            Assert.AreEqual(UpdateResultKind.Cancelled, declined.Kind);
            Assert.IsEmpty(Directory.GetFiles(directory));

            var ready = await updateClient.CheckAndOfferAsync(directory, _ => Task.FromResult(true));
            Assert.AreEqual(UpdateResultKind.Ready, ready.Kind);
            Assert.IsNotNull(ready.InstallerPath);
            CollectionAssert.AreEqual(installerBytes, await File.ReadAllBytesAsync(ready.InstallerPath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task CheckAndOfferAsync_ReportsCurrentVersionWithoutDownloading()
    {
        var version = UpdateClient.GetApplicationVersion();
        var metadata = $$"""
            {"version":"{{version}}","url":"https://certifbuddy.blob.core.windows.net/certifbuddy/releases/{{version}}/CertifBuddy-{{version}}-Setup.exe","sha256":"0000000000000000000000000000000000000000000000000000000000000000"}
            """;
        var handler = new UpdateHandler(metadata, []);
        using var httpClient = new HttpClient(handler);
        using var updateClient = new UpdateClient(httpClient, _ => true);

        var result = await updateClient.CheckAndOfferAsync(Path.GetTempPath());

        Assert.AreEqual(UpdateResultKind.Current, result.Kind);
        Assert.AreEqual(0, handler.InstallerRequestCount);
    }

    [TestMethod]
    public async Task CheckAndOfferAsync_OffersHigherBuildOfSameRelease()
    {
        var current = Version.Parse(UpdateClient.GetApplicationVersion());
        var version = new Version(current.Major, current.Minor, current.Build, Math.Max(0, current.Revision) + 1);
        var metadata = $$"""
            {"version":"{{version}}","url":"https://certifbuddy.blob.core.windows.net/certifbuddy/releases/{{version}}/CertifBuddy-{{version}}-Setup.exe","sha256":"0000000000000000000000000000000000000000000000000000000000000000"}
            """;
        using var httpClient = new HttpClient(new UpdateHandler(metadata, []));
        using var updateClient = new UpdateClient(httpClient, _ => true);

        var result = await updateClient.CheckAndOfferAsync(Path.GetTempPath(), _ => Task.FromResult(false));

        Assert.AreEqual(UpdateResultKind.Cancelled, result.Kind);
    }

    [TestMethod]
    public async Task CheckAndOfferAsync_RejectsHashMismatch()
    {
        var installerBytes = Encoding.UTF8.GetBytes("tampered installer");
        var metadata = """
            {"version":"9.0.0","url":"https://certifbuddy.blob.core.windows.net/certifbuddy/releases/9.0.0/CertifBuddy-9.0.0-Setup.exe","sha256":"0000000000000000000000000000000000000000000000000000000000000000"}
            """;
        using var httpClient = new HttpClient(new UpdateHandler(metadata, installerBytes));
        using var updateClient = new UpdateClient(httpClient, _ => true);
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var result = await updateClient.CheckAndOfferAsync(directory, _ => Task.FromResult(true));
            Assert.AreEqual(UpdateResultKind.Failed, result.Kind);
            Assert.AreEqual("UpdateFailureHash", result.MessageKey);
            Assert.IsEmpty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task CheckAndOfferAsync_RejectsInvalidSignatureAndRemovesDownloadedFile()
    {
        var installerBytes = Encoding.UTF8.GetBytes("unsigned installer");
        var sha256 = Convert.ToHexString(SHA256.HashData(installerBytes));
        var metadata = $$"""
            {"version":"9.0.0","url":"https://certifbuddy.blob.core.windows.net/certifbuddy/releases/9.0.0/CertifBuddy-9.0.0-Setup.exe","sha256":"{{sha256}}"}
            """;
        using var httpClient = new HttpClient(new UpdateHandler(metadata, installerBytes));
        using var updateClient = new UpdateClient(httpClient, _ => false);
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var result = await updateClient.CheckAndOfferAsync(directory, _ => Task.FromResult(true));

            Assert.AreEqual(UpdateResultKind.Failed, result.Kind);
            Assert.AreEqual("UpdateFailureSignature", result.MessageKey);
            Assert.IsEmpty(Directory.GetFiles(directory));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [TestMethod]
    public async Task CheckAndOfferAsync_ReportsInstallerDownloadFailureAfterConfirmation()
    {
        var metadata = """
            {"version":"9.0.0","url":"https://certifbuddy.blob.core.windows.net/certifbuddy/releases/9.0.0/CertifBuddy-9.0.0-Setup.exe","sha256":"0000000000000000000000000000000000000000000000000000000000000000"}
            """;
        using var httpClient = new HttpClient(new UpdateHandler(metadata, [], HttpStatusCode.ServiceUnavailable));
        using var updateClient = new UpdateClient(httpClient, _ => true);
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var result = await updateClient.CheckAndOfferAsync(directory, _ => Task.FromResult(true));

            Assert.AreEqual(UpdateResultKind.Failed, result.Kind);
            Assert.AreEqual("UpdateFailureDownload", result.MessageKey);
            Assert.IsEmpty(Directory.GetFiles(directory));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [TestMethod]
    public async Task CheckAndOfferAsync_RejectsReleaseUrlOutsideTrustedContainer()
    {
        var metadata = """
            {"version":"9.0.0","url":"https://example.com/CertifBuddy-9.0.0-Setup.exe","sha256":"0000000000000000000000000000000000000000000000000000000000000000"}
            """;
        var handler = new UpdateHandler(metadata, Encoding.UTF8.GetBytes("installer"));
        using var httpClient = new HttpClient(handler);
        using var updateClient = new UpdateClient(httpClient, _ => true);
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var result = await updateClient.CheckAndOfferAsync(directory, _ => Task.FromResult(true));

            Assert.AreEqual(UpdateResultKind.Failed, result.Kind);
            Assert.AreEqual(0, handler.InstallerRequestCount);
            Assert.IsFalse(Directory.Exists(directory));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private sealed class UpdateHandler(
        string metadata,
        byte[] installerBytes,
        HttpStatusCode installerStatus = HttpStatusCode.OK) : HttpMessageHandler
    {
        public int InstallerRequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var isMetadataRequest = request.RequestUri!.AbsoluteUri.EndsWith("latest.json");
            if (!isMetadataRequest)
            {
                InstallerRequestCount++;
            }
            var content = isMetadataRequest
                ? new ByteArrayContent(Encoding.UTF8.GetBytes(metadata))
                : new ByteArrayContent(installerBytes);
            return Task.FromResult(new HttpResponseMessage(isMetadataRequest ? HttpStatusCode.OK : installerStatus)
                { Content = content });
        }
    }
}
