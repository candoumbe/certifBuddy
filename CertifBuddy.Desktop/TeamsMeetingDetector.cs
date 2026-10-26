using System.Diagnostics;
using System.Windows.Automation;

namespace CertifBuddy.Desktop;

internal sealed class TeamsMeetingDetector
{
    internal bool IsMeetingActive()
    {
        var processIds = new HashSet<int>();
        foreach (var processName in new[] { "ms-teams", "msteams", "Teams" })
        {
            foreach (var process in Process.GetProcessesByName(processName))
            {
                using (process)
                {
                    processIds.Add(process.Id);
                }
            }
        }

        if (processIds.Count == 0)
        {
            return false;
        }

        var conditions = processIds.Select(id =>
            (Condition)new PropertyCondition(AutomationElement.ProcessIdProperty, id)).ToArray();
        var teamsWindows = AutomationElement.RootElement.FindAll(
            TreeScope.Children, conditions.Length == 1 ? conditions[0] : new OrCondition(conditions));
        var cache = new CacheRequest();
        cache.Add(AutomationElement.NameProperty);
        cache.Add(AutomationElement.AutomationIdProperty);
        using (cache.Activate())
        {
            foreach (AutomationElement window in teamsWindows)
            {
                var buttons = window.FindAll(TreeScope.Descendants, new AndCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                    new PropertyCondition(AutomationElement.IsEnabledProperty, true)));
                foreach (AutomationElement button in buttons)
                {
                    if (IsLeaveButton(button.Cached.AutomationId, button.Cached.Name))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    internal static bool IsLeaveButton(string automationId, string name)
    {
        if (string.Equals(automationId, "hangup-button", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var label in new[] { "Leave", "Leave meeting", "Hang up", "Quitter", "Quitter la réunion", "Raccrocher" })
        {
            if (string.Equals(name, label, StringComparison.OrdinalIgnoreCase)
                || name.StartsWith(label + " (", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
