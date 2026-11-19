using System.Windows;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class WpfApplicationHostTests
{
    [TestMethod]
    public async Task WpfHost_ReusesDispatcherAndCleansStateAfterFailure()
    {
        const string marker = nameof(WpfHost_ReusesDispatcherAndCleansStateAfterFailure);
        Application? firstApplication = null;
        var firstThreadId = 0;
        var expectedFailure = new InvalidOperationException("Simulated test failure");

        var failure = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => WpfApplicationHost.RunAsync<object>(() =>
            {
                firstApplication = Application.Current;
                firstThreadId = Environment.CurrentManagedThreadId;
                firstApplication.Resources[marker] = true;
                firstApplication.Resources.MergedDictionaries.Add(new ResourceDictionary());
                _ = new Window();
                return Task.FromException<object>(expectedFailure);
            }));
        Assert.AreSame(expectedFailure, failure);

        await WpfApplicationHost.RunAsync(() =>
        {
            var application = Application.Current;
            Assert.AreSame(firstApplication, application);
            Assert.AreEqual(firstThreadId, Environment.CurrentManagedThreadId);
            Assert.AreEqual(ApartmentState.STA, Thread.CurrentThread.GetApartmentState());
            Assert.IsFalse(application.Resources.Contains(marker));
            Assert.IsEmpty(application.Resources.MergedDictionaries);
            Assert.IsEmpty(application.Windows.Cast<Window>());
            return Task.FromResult(true);
        });
    }
}
