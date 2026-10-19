using CertifBuddy.Infrastructure;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class SingleInstanceCoordinatorTests
{
    [TestMethod]
    public void SecondInstance_NotifiesAndActivatesPrimaryInstance()
    {
        using var primary = new SingleInstanceCoordinator();
        Assert.IsTrue(primary.IsPrimaryInstance);

        using var activationReceived = new ManualResetEventSlim();
        var listenerTask = primary.StartActivationListener(activationReceived.Set);

        try
        {
            using var secondary = new SingleInstanceCoordinator();
            Assert.IsFalse(secondary.IsPrimaryInstance);
            Assert.IsTrue(secondary.NotifyExistingInstanceAsync().GetAwaiter().GetResult());
            Assert.IsTrue(activationReceived.Wait(TimeSpan.FromSeconds(5)));
        }
        finally
        {
            primary.Dispose();
            try
            {
                listenerTask.GetAwaiter().GetResult();
            }
            catch (OperationCanceledException)
            {
            }
        }
    }
}
