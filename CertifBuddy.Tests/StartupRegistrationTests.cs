using CertifBuddy.Desktop;
using Microsoft.Win32;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class StartupRegistrationTests
{
    private const string TestRootKeyPath = @"Software\CertifBuddyTests";
    private const string ExecutablePath = @"C:\Apps\Certif Buddy\CertifBuddy.Desktop.exe";
    private string _testKeyPath = string.Empty;
    private string _runKeyPath = string.Empty;

    [TestInitialize]
    public void Initialize()
    {
        _testKeyPath = $@"{TestRootKeyPath}\{Guid.NewGuid():N}";
        _runKeyPath = $@"{_testKeyPath}\Run";
    }

    [TestCleanup]
    public void Cleanup() =>
        Registry.CurrentUser.DeleteSubKeyTree(_testKeyPath, throwOnMissingSubKey: false);

    [TestMethod]
    public void Apply_WhenEnabled_RegistersQuotedExecutableWithBackgroundArgument()
    {
        var registration = new StartupRegistration(_runKeyPath, "CertifBuddy", ExecutablePath);

        registration.Apply(enabled: true);

        Assert.AreEqual(
            "\"C:\\Apps\\Certif Buddy\\CertifBuddy.Desktop.exe\" --startup",
            registration.ReadRegisteredCommand());
    }

    [TestMethod]
    public void Apply_WhenEnabled_RewritesAnEntryPointingToAnOldLocation()
    {
        new StartupRegistration(_runKeyPath, "CertifBuddy", @"C:\Old\CertifBuddy.Desktop.exe").Apply(true);
        var registration = new StartupRegistration(_runKeyPath, "CertifBuddy", ExecutablePath);

        registration.Apply(enabled: true);

        Assert.AreEqual(registration.Command, registration.ReadRegisteredCommand());
    }

    [TestMethod]
    public void Apply_WhenDisabled_RemovesOnlyTheCertifBuddyEntry()
    {
        var registration = new StartupRegistration(_runKeyPath, "CertifBuddy", ExecutablePath);
        registration.Apply(enabled: true);
        using (var key = Registry.CurrentUser.CreateSubKey(_runKeyPath))
        {
            key.SetValue("OtherApplication", "other.exe");
        }

        registration.Apply(enabled: false);
        registration.Apply(enabled: false);

        Assert.IsNull(registration.ReadRegisteredCommand());
        using var runKey = Registry.CurrentUser.OpenSubKey(_runKeyPath);
        Assert.AreEqual("other.exe", runKey?.GetValue("OtherApplication"));
    }

    [TestMethod]
    public void Apply_WhenDisabledWithoutRunKey_DoesNothing()
    {
        var registration = new StartupRegistration(_runKeyPath, "CertifBuddy", ExecutablePath);

        registration.Apply(enabled: false);

        Assert.IsNull(registration.ReadRegisteredCommand());
    }

    [TestMethod]
    [DataRow(new[] { "--startup" }, true)]
    [DataRow(new[] { "--STARTUP" }, true)]
    [DataRow(new string[0], false)]
    [DataRow(new[] { "--other" }, false)]
    public void IsBackgroundStart_DetectsTheStartupArgument(string[] arguments, bool expected)
    {
        Assert.AreEqual(expected, StartupRegistration.IsBackgroundStart(arguments));
    }
}
