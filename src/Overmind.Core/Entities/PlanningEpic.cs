namespace Overmind.Core;

public sealed class PlanningEpic
{
    public const int MaxNameLength = 200;
    public const int MaxDescriptionLength = 2000;

    private PlanningEpic()
    {
    }

    public Guid Id { get; private set; }
    public Guid ProjectId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool Archived { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static PlanningEpic Create(Guid projectId, string name, string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var now = DateTime.UtcNow;
        return new PlanningEpic
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            Name = name.Trim(),
            Description = NormalizeDescription(description),
            Archived = false,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(string name, string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name.Trim();
        Description = NormalizeDescription(description);
        UpdatedAt = DateTime.UtcNow;
    }

    public void Archive()
    {
        Archived = true;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Unarchive()
    {
        Archived = false;
        UpdatedAt = DateTime.UtcNow;
    }

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}
