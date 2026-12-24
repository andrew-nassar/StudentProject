namespace StudentProject.Domain.ValueObjects;

/// <summary>The 12 fixed grade levels. Teachers pick from them, never add new ones.</summary>
public static class GradeCatalog
{
    public static readonly IReadOnlyList<string> All = new[]
    {
        "Primary1", "Primary2", "Primary3", "Primary4", "Primary5", "Primary6",
        "Prep1", "Prep2", "Prep3",
        "Secondary1", "Secondary2", "Secondary3"
    };

    private static readonly HashSet<string> Valid = new(All, StringComparer.Ordinal);

    public static bool IsValid(string? name) => name is not null && Valid.Contains(name);
}
