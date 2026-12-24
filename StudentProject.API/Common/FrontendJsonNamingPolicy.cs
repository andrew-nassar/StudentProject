using System.Text.Json;

namespace StudentProject.API.Common;

/// <summary>
/// camelCase policy with one project rule: "YouTube*" contracts serialize as
/// "youtube*" (youtubeUrl, youtubeVideoId) to match the documented API.
/// Also applied to dictionary keys so validation errors come out as
/// { "grade": [...], "targetGrade": [...] } instead of PascalCase.
/// </summary>
public sealed class FrontendJsonNamingPolicy : JsonNamingPolicy
{
    public override string ConvertName(string name)
    {
        var adjusted = name.StartsWith("YouTube", StringComparison.Ordinal)
            ? "youtube" + name["YouTube".Length..]
            : name;
        return JsonNamingPolicy.CamelCase.ConvertName(adjusted);
    }
}
