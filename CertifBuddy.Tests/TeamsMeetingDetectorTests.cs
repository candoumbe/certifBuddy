using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class TeamsMeetingDetectorTests
{
    [TestMethod]
    [DataRow("hangup-button", "", true)]
    [DataRow("", "Leave", true)]
    [DataRow("", "Leave (Ctrl+Shift+H)", true)]
    [DataRow("", "Hang up", true)]
    [DataRow("", "Quitter", true)]
    [DataRow("", "Quitter (Ctrl+Maj+H)", true)]
    [DataRow("", "Quitter la réunion", true)]
    [DataRow("", "Raccrocher", true)]
    [DataRow("", "Join now", false)]
    [DataRow("", "Rejoindre maintenant", false)]
    [DataRow("", "Microphone", false)]
    [DataRow("", "Leave a message", false)]
    [DataRow("", "", false)]
    public void IsLeaveButton_DistinguishesMeetingControlsFromPreJoinAndChat(
        string automationId, string name, bool expected)
    {
        Assert.AreEqual(expected, TeamsMeetingDetector.IsLeaveButton(automationId, name));
    }
}
