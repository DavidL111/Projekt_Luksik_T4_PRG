using Projekt_Luksik_T4_PRG.Models;

namespace Projekt_Luksik_T4_PRG.Services
{
    public class Calculator
    {
        public const decimal ShippingPrice = 99;
        public const decimal FreeShippingFrom = 1500;
        public const decimal Sleva20Minimum = 2000;

        public PriceResult Calculate(IEnumerable<CartProduct> lines, string? coupon)
        {
            var subtotal = lines.Sum(line => line.Product.Price * line.Quantity);
            var discount = Math.Round(subtotal * GetDiscountRate(coupon, subtotal), 2, MidpointRounding.AwayFromZero);
            var after_discount = subtotal - discount;

            var shipping = after_discount >= FreeShippingFrom ? 0 : ShippingPrice;

            return new PriceResult(subtotal, discount, shipping, after_discount + shipping);
        }

        private static decimal GetDiscountRate(string? coupon, decimal subtotal)
        {
            if (string.IsNullOrWhiteSpace(coupon))
            {
                return 0;
            }

            switch (coupon.Trim().ToUpperInvariant())
            {
                case "SLEVA10":
                    return 0.10m;
                case "SLEVA20" when subtotal >= Sleva20Minimum:
                    return 0.20m;
                case "SLEVA20":
                    throw new ShopError(400, $"Kód SLEVA20 platí pro nákup od {Sleva20Minimum:0} Kč.");
                default:
                    throw new ShopError(400, "Neplatný slevový kód.");
            }
        }
    }
}
