namespace Projekt_Luksik_T4_PRG.Models
{
    public record LoginData(string? UserName, string? Password);

    public record UserInfo(string UserName, string Role);

    public record ProductData(string? Name, string? Description, decimal Price, int Stock);

    public record CartItem(int ProductId, int Quantity);

    public record CartData(List<CartItem>? Items, string? Coupon);

    public record OrderData(List<CartItem>? Items, string? Coupon, string? Address);

    public record CartProduct(Product Product, int Quantity);

    public record PriceResult(decimal Subtotal, decimal Discount, decimal Shipping, decimal Total);
}
