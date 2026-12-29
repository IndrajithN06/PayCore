namespace PayCore.Domain.Merchants;

/// <summary>A business that uses PayCore. Every payment belongs to exactly one.</summary>
public class Merchant
{
    public const int MaxNameLength = 100;

    private Merchant(string name, DateTimeOffset createdAt)
    {
        Id = Guid.CreateVersion7();
        Name = name;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Merchant Create(string name, DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var trimmed = name.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trimmed.Length, MaxNameLength, nameof(name));

        return new Merchant(trimmed, createdAt);
    }
}
