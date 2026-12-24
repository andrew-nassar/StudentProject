using System;
using FluentValidation;

namespace StudentProject.Domain.ValueObjects;

public record GradeName(string Value)
{
    public static implicit operator string(GradeName? name) => name?.Value;

    public static explicit operator GradeName?(string? value) => value is not null ? new GradeName(value) : null;
}

public class GradeNameValidator : AbstractValidator<GradeName>
{
    public GradeNameValidator()
    {
        RuleFor(x => x.Value)
            .NotEmpty()
            .MaximumLength(20)
            .Matches("^Primary[1-6]|Prep[1-3]|Secondary[1-3]$");
    }
}