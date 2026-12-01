using System;
using Api.Contracts;
using FluentValidation;

namespace Api.Validation;

public sealed class SaveBookRequestValidator : AbstractValidator<SaveBookRequest>
{
    public SaveBookRequestValidator()
    {
        var maxYear = DateTime.UtcNow.Year + 1;

        RuleFor(x => x.Isbn)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("ISBN обов'язковий.")
            .MaximumLength(32)
            .WithMessage("ISBN не може перевищувати 32 символи.");

        RuleFor(x => x.Title)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("Назва книги обов'язкова.")
            .MaximumLength(200)
            .WithMessage("Назва книги не може перевищувати 200 символів.");

        RuleFor(x => x.Author)
            .Must(v => !string.IsNullOrWhiteSpace(v))
            .WithMessage("Автор обов'язковий.")
            .MaximumLength(120)
            .WithMessage("Ім'я автора не може перевищувати 120 символів.");

        RuleFor(x => x.Year)
            .InclusiveBetween(1450, maxYear)
            .WithMessage($"Рік видання має бути в межах 1450–{maxYear}.");

        RuleFor(x => x.Copies)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Кількість примірників не може бути від'ємною.");
    }
}
