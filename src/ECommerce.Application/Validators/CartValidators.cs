using ECommerce.Application.DTOs.Cart;
using ECommerce.Domain.Entities;
using FluentValidation;

namespace ECommerce.Application.Validators;

public sealed class AddCartItemRequestValidator : AbstractValidator<AddCartItemRequest>
{
    public AddCartItemRequestValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).InclusiveBetween(1, CartItem.MaxQuantity);
    }
}

public sealed class UpdateCartItemRequestValidator : AbstractValidator<UpdateCartItemRequest>
{
    public UpdateCartItemRequestValidator()
    {
        RuleFor(x => x.Quantity).GreaterThan(0)
            .WithMessage("Quantity must be greater than 0. Use DELETE to remove an item.");
        RuleFor(x => x.Quantity).LessThanOrEqualTo(CartItem.MaxQuantity);
    }
}
