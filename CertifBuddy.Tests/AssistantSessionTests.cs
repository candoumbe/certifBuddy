using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class AssistantSessionTests
{
    [TestMethod]
    public void NewSession_IsInactiveUntilExplicitlyStarted()
    {
        var session = new AssistantSession();

        Assert.IsFalse(session.IsActive);

        session.Start();

        Assert.IsTrue(session.IsActive);
    }

    [TestMethod]
    public void Pause_DeactivatesSession_AndStartCanResumeIt()
    {
        var session = new AssistantSession();
        session.Start();

        session.Pause();

        Assert.IsFalse(session.IsActive);

        session.Start();

        Assert.IsTrue(session.IsActive);
    }
}
