namespace CertifBuddy.Core;

public sealed class AssistantSession
{
    public AssistantSession(bool initiallyActive = false)
    {
        IsActive = initiallyActive;
    }

    public bool IsActive { get; private set; }

    public void Start()
    {
        IsActive = true;
    }

    public void Pause()
    {
        IsActive = false;
    }
}
