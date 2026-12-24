namespace StudentProject.Application.Common.Exceptions;

/// <summary>Base exception mapped to the standard error envelope by the API.</summary>
public abstract class AppException : Exception
{
    protected AppException(int statusCode, string code, string message) : base(message)
    {
        StatusCode = statusCode;
        Code = code;
    }

    public int StatusCode { get; }
    public string Code { get; }
}

public sealed class ValidationAppException : AppException
{
    public ValidationAppException(IReadOnlyDictionary<string, string[]> errors)
        : base(400, "VALIDATION_ERROR", "البيانات المدخلة غير صحيحة")
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}

public sealed class UnauthorizedAppException : AppException
{
    public UnauthorizedAppException(string message = "غير مصرح بالدخول")
        : base(401, "UNAUTHORIZED", message) { }
}

public sealed class ForbiddenAppException : AppException
{
    public ForbiddenAppException(string message = "لا تملك صلاحية تنفيذ هذا الإجراء")
        : base(403, "FORBIDDEN", message) { }
}

public sealed class NotFoundException : AppException
{
    public NotFoundException(string message = "العنصر غير موجود")
        : base(404, "NOT_FOUND", message) { }
}

public sealed class ConflictException : AppException
{
    public ConflictException(string message, string code = "CONFLICT")
        : base(409, code, message) { }
}

public sealed class AccountLockedException : AppException
{
    public AccountLockedException(string message)
        : base(423, "ACCOUNT_LOCKED", message) { }
}

/// <summary>Errors originating from Google/YouTube APIs or local YouTube configuration.</summary>
public sealed class YouTubeApiException : AppException
{
    public YouTubeApiException(string code, string message, int statusCode = 502)
        : base(statusCode, code, message) { }

    public static YouTubeApiException NotConfigured() =>
        new("YOUTUBE_NOT_CONFIGURED", "خدمة يوتيوب غير مُعدّة على الخادم بعد", 503);

    public static YouTubeApiException NotConnected() =>
        new("YOUTUBE_NOT_CONNECTED", "لم يتم ربط قناة يوتيوب بعد. اربط قناتك أولاً من صفحة الفيديوهات", 409);

    public static YouTubeApiException ReauthRequired() =>
        new("YOUTUBE_REAUTH_REQUIRED", "انتهى ربط يوتيوب أو تم سحبه. أعد ربط القناة من فضلك", 409);

    public static YouTubeApiException QuotaExceeded() =>
        new("QUOTA_EXCEEDED", "تم الوصول إلى الحد اليومي لرفع الفيديوهات (100 رفع يومياً). حاول غداً", 429);
}
