using FluentValidation;
using StudentProject.Domain.ValueObjects;

namespace StudentProject.Application.Common;

public static class ValidationRules
{
    public const int MinPasswordLength = 8;

    public static IRuleBuilderOptions<T, string> Username<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("اسم المستخدم مطلوب")
            .MinimumLength(3).WithMessage("اسم المستخدم يجب أن يكون 3 أحرف على الأقل")
            .MaximumLength(50).WithMessage("اسم المستخدم طويل جداً")
            .Matches("^[A-Za-z0-9._-]+$").WithMessage("اسم المستخدم يحتوي على أحرف غير مسموحة");

    public static IRuleBuilderOptions<T, string> Password<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("كلمة السر مطلوبة")
            .MinimumLength(MinPasswordLength).WithMessage($"كلمة السر يجب أن تكون {MinPasswordLength} أحرف على الأقل")
            .MaximumLength(200).WithMessage("كلمة السر طويلة جداً");

    public static IRuleBuilderOptions<T, string> FullName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("الاسم مطلوب")
            .MinimumLength(2).WithMessage("الاسم قصير جداً")
            .MaximumLength(100).WithMessage("الاسم طويل جداً");

    public static IRuleBuilderOptions<T, string> GradeName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("الصف مطلوب")
            .Must(GradeCatalog.IsValid).WithMessage("صف غير معروف");
}
