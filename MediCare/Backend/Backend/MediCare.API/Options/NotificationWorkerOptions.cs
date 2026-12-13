namespace MediCare.API.Options;

public sealed class NotificationWorkerOptions
{
    public const string SectionName = "NotificationWorker";

    public bool Enabled { get; set; } = true;

    public int PollSeconds { get; set; } = 30;
}