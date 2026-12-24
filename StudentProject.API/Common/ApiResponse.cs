namespace StudentProject.API.Common;

/// <summary>
/// Standard response envelope for every endpoint.
/// Success: { "success": true, "message": "...", "data": ... }
/// Error:   { "success": false, "message": "...", "code": "...", "errors": { ... } }
/// NOTE: The project brief references external "Custom Response" / "Response Header"
/// files that were not present in the repository. This envelope (plus the
/// X-Request-Id / X-Api-Version headers) is the documented assumption and is
/// centralized here so it can be swapped in one place when those files arrive.
/// </summary>
public sealed record ApiResponse<T>(
    bool Success,
    string Message,
    T? Data,
    string? Code = null,
    IReadOnlyDictionary<string, string[]>? Errors = null);

public static class ApiResponses
{
    public static object Success<T>(T data, string message = "OK") =>
        new ApiResponse<T>(true, message, data);

    public static object Error(string message, string code, IReadOnlyDictionary<string, string[]>? errors = null) =>
        new ApiResponse<object>(false, message, null, code, errors);
}
