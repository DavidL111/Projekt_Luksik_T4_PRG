using Microsoft.AspNetCore.Mvc;
using Moq;
using Projekt_Luksik_T4_PRG.Controllers;
using Projekt_Luksik_T4_PRG.Data;
using Projekt_Luksik_T4_PRG.Models;
using Projekt_Luksik_T4_PRG.Services;
using Xunit;

namespace Projekt_Luksik_T4_PRG.UnitTests
{
    public class Tests
    {
        private readonly Calculator _calculator = new();
        private readonly Mock<IRepository> _repository = new();
        private readonly OrderService _order_service;

        public Tests()
        {
            _order_service = new OrderService(_repository.Object, _calculator);
        }

        [Fact]
        public void CartTotal()
        {
            var price = _calculator.Calculate([Line(100, 2), Line(50, 3)], null);

            Assert.Equal(350, price.Subtotal);
            Assert.Equal(0, price.Discount);
        }

        [Fact]
        public void Coupon10()
        {
            var price = _calculator.Calculate([Line(2000, 1)], " sleva10 ");

            Assert.Equal(200, price.Discount);
            Assert.Equal(1800, price.Total);
        }

        [Fact]
        public void Coupon20TooLow()
        {
            var error = Assert.Throws<ShopError>(() => _calculator.Calculate([Line(1999, 1)], "SLEVA20"));

            Assert.Equal(400, error.StatusCode);
        }

        [Fact]
        public void UnknownCoupon()
        {
            var error = Assert.Throws<ShopError>(() => _calculator.Calculate([Line(100, 1)], "NEEXISTUJE"));

            Assert.Equal("Neplatný slevový kód.", error.Message);
        }

        [Fact]
        public void FreeShipping()
        {
            var price = _calculator.Calculate([Line(1500, 1)], null);

            Assert.Equal(0, price.Shipping);
            Assert.Equal(1500, price.Total);
        }

        [Fact]
        public void PaidShipping()
        {
            var price = _calculator.Calculate([Line(1600, 1)], "SLEVA10");

            Assert.Equal(99, price.Shipping);
            Assert.Equal(1539, price.Total);
        }

        [Fact]
        public void ValidProduct()
        {
            var errors = Validator.Validate(new ProductData("Lampa", null, 249, 0));

            Assert.Empty(errors);
        }

        [Fact]
        public void EmptyName()
        {
            var errors = Validator.Validate(new ProductData("   ", null, 249, 5));

            Assert.Equal("Název je povinný.", Assert.Single(errors));
        }

        [Fact]
        public void NegativeValues()
        {
            var errors = Validator.Validate(new ProductData("Lampa", null, -1, -1));

            Assert.Equal(2, errors.Count);
        }

        [Fact]
        public async Task CreateOrder()
        {
            var product = SetupProduct(1, 100, 5);

            var order = await _order_service.CreateAsync(7, new OrderData([new CartItem(1, 2)], null, "Praha 1"));

            Assert.Equal(3, product.Stock);
            Assert.Equal(7, order.UserId);
            Assert.Equal(299, order.Total);
            _repository.Verify(r => r.AddOrderAsync(order), Times.Once);
        }

        [Fact]
        public async Task NotEnoughStock()
        {
            var product = SetupProduct(1, 100, 5);
            var request = new OrderData([new CartItem(1, 3), new CartItem(1, 3)], null, "Praha 1");

            var error = await Assert.ThrowsAsync<ShopError>(() => _order_service.CreateAsync(7, request));

            Assert.Equal(409, error.StatusCode);
            Assert.Equal(5, product.Stock);
            _repository.Verify(r => r.AddOrderAsync(It.IsAny<Order>()), Times.Never);
        }

        [Fact]
        public async Task ZeroQuantity()
        {
            SetupProduct(1, 100, 5);
            var request = new CartData([new CartItem(1, 0)], null);

            var error = await Assert.ThrowsAsync<ShopError>(() => _order_service.CalculateAsync(request));

            Assert.Equal(400, error.StatusCode);
        }

        [Fact]
        public async Task MissingProduct()
        {
            var request = new CartData([new CartItem(999, 1)], null);

            var error = await Assert.ThrowsAsync<ShopError>(() => _order_service.CalculateAsync(request));

            Assert.Equal(404, error.StatusCode);
        }

        [Fact]
        public async Task PasswordHash()
        {
            var service = new UserService(_repository.Object);

            var user = await service.RegisterAsync(new LoginData(" Karel ", "TajneHeslo1"));

            Assert.Equal("karel", user.UserName);
            Assert.Equal(Roles.Customer, user.Role);
            Assert.NotEmpty(user.PasswordHash);
            Assert.DoesNotContain("TajneHeslo1", user.PasswordHash);
            _repository.Verify(r => r.AddUserAsync(user), Times.Once);
        }

        [Fact]
        public async Task DeleteMissingProduct()
        {
            var controller = new ProductsController(_repository.Object);

            var result = await controller.Delete(999);

            Assert.IsType<NotFoundResult>(result);
            _repository.Verify(r => r.DeleteProductAsync(It.IsAny<Product>()), Times.Never);
        }

        private static CartProduct Line(decimal price, int quantity)
        {
            return new CartProduct(new Product { Price = price }, quantity);
        }

        private Product SetupProduct(int id, decimal price, int stock)
        {
            var product = new Product { Id = id, Name = "Produkt", Price = price, Stock = stock };
            _repository.Setup(r => r.GetProductAsync(id)).ReturnsAsync(product);
            return product;
        }
    }
}
