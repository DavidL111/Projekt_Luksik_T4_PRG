using Projekt_Luksik_T4_PRG.Data;
using Projekt_Luksik_T4_PRG.Models;

namespace Projekt_Luksik_T4_PRG.Services
{
    public class OrderService(IRepository repository, Calculator calculator)
    {
        public async Task<PriceResult> CalculateAsync(CartData request)
        {
            var lines = await LoadLinesAsync(request.Items);
            return calculator.Calculate(lines, request.Coupon);
        }

        public async Task<Order> CreateAsync(int user_id, OrderData request)
        {
            if (string.IsNullOrWhiteSpace(request.Address))
            {
                throw new ShopError(400, "Vyplňte doručovací adresu.");
            }

            var lines = await LoadLinesAsync(request.Items);
            var price = calculator.Calculate(lines, request.Coupon);

            var order = new Order
            {
                UserId = user_id,
                CreatedAt = DateTimeOffset.UtcNow,
                Address = request.Address.Trim(),
                Subtotal = price.Subtotal,
                Discount = price.Discount,
                Shipping = price.Shipping,
                Total = price.Total
            };

            foreach (var (product, quantity) in lines)
            {
                product.Stock -= quantity;
                order.Items.Add(new OrderItem
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    UnitPrice = product.Price,
                    Quantity = quantity
                });
            }

            await repository.AddOrderAsync(order);
            return order;
        }

        private async Task<List<CartProduct>> LoadLinesAsync(List<CartItem>? items)
        {
            if (items is null || items.Count == 0)
            {
                throw new ShopError(400, "Košík je prázdný.");
            }

            if (items.Any(item => item is null || item.Quantity < 1))
            {
                throw new ShopError(400, "Množství musí být alespoň 1.");
            }

            var lines = new List<CartProduct>();

            foreach (var group in items.GroupBy(item => item.ProductId))
            {
                var product = await repository.GetProductAsync(group.Key)
                    ?? throw new ShopError(404, $"Produkt {group.Key} neexistuje.");

                var quantity = group.Sum(item => (long)item.Quantity);
                if (quantity > product.Stock)
                {
                    throw new ShopError(409, $"{product.Name}: skladem je jen {product.Stock} ks.");
                }

                lines.Add(new CartProduct(product, (int)quantity));
            }

            return lines;
        }
    }
}
