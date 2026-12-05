namespace Finance.Infrastructure.Data;

public sealed class NotificationPreference
{
    public string UserId { get; set; } = null!;
    public bool Email { get; set; }
    public bool Push { get; set; }
    public TimeOnly SendTime { get; set; } = new(9, 0);
    public string Language { get; set; } = "pl";
}

public sealed class BillNotificationRule
{
    public string UserId { get; set; } = null!;
    public Guid BillId { get; set; }
    public string RulesJson { get; set; } = "[]";
}

public sealed class PersonalReminder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = null!;
    public string Name { get; set; } = null!;
    public DateOnly DueOn { get; set; }
    public string RulesJson { get; set; } = "[]";
}

public sealed class NotificationDevice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = null!;
    public string Label { get; set; } = null!;
    public string EndpointHash { get; set; } = null!;
    public string Endpoint { get; set; } = null!;
    public string PublicKey { get; set; } = null!;
    public string Auth { get; set; } = null!;
    public DateTimeOffset RegisteredAt { get; set; }
}

public sealed class NotificationDelivery
{
    public string Id { get; set; } = null!;
    public DateOnly SendOn { get; set; }
    public DateTimeOffset RetryAfter { get; set; }
    public int Attempts { get; set; }
    public bool Finished { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}
