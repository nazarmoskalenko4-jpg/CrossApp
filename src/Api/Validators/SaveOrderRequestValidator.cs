using Api.Contracts;
using FluentValidation;

namespace Api.Validators;

public sealed class SaveOrderLineRequestValidator : AbstractValidator<SaveOrderLineRequest>
{
    public SaveOrderLineRequestValidator()
    {
        RuleFor(x => x.ProductName)
            .NotEmpty().WithMessage("Назва товару обов'язкова.")
            .MaximumLength(200).WithMessage("Назва товару не може перевищувати 200 символів.");

        RuleFor(x => x.Price)
            .GreaterThan(0).WithMessage("Ціна має бути більшою за 0.")
            .LessThanOrEqualTo(1_000_000).WithMessage("Ціна занадто велика.");

        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("Кількість має бути більшою за 0.")
            .LessThanOrEqualTo(10_000).WithMessage("Кількість не може перевищувати 10 000.");
    }
}

public sealed class SaveOrderRequestValidator : AbstractValidator<SaveOrderRequest>
{
    public SaveOrderRequestValidator()
    {
        RuleFor(x => x.Customer)
            .NotEmpty().WithMessage("Ім'я клієнта обов'язкове.")
            .MaximumLength(150).WithMessage("Ім'я клієнта не може перевищувати 150 символів.");

        RuleFor(x => x.Note)
            .MaximumLength(500).WithMessage("Примітка не може перевищувати 500 символів.")
            .When(x => x.Note is not null);

        RuleFor(x => x.Lines)
            .NotNull().WithMessage("Список позицій обов'язковий.")
            .NotEmpty().WithMessage("Замовлення має містити щонайменше одну позицію.");

        RuleForEach(x => x.Lines)
            .SetValidator(new SaveOrderLineRequestValidator());
    }
}