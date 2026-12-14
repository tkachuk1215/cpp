using CrossApp.Contracts;
using FluentValidation;

namespace Api.Contracts;

public sealed class SaveProductRequestValidator : AbstractValidator<SaveProductRequest>
{
    public SaveProductRequestValidator()
    {
        // Довжини узгоджені зі схемою БД (Products.Sku — до 32 символів) і з моделлю форми Web
        RuleFor(x => x.Sku)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Артикул обов'язковий, до 32 символів.")
            .MaximumLength(32).WithMessage("Артикул обов'язковий, до 32 символів.");

        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Назва обов'язкова, до 200 символів.")
            .MaximumLength(200).WithMessage("Назва обов'язкова, до 200 символів.");

        RuleFor(x => x.Unit)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Одиниця виміру обов'язкова, до 20 символів.")
            .MaximumLength(20).WithMessage("Одиниця виміру обов'язкова, до 20 символів.");

        RuleFor(x => x.Quantity)
            .GreaterThanOrEqualTo(0).WithMessage("Кількість не може бути від'ємною.");
    }
}
