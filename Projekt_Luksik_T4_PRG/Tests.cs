using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;
using Projekt_Luksik_T4_PRG.Controllers;
using Projekt_Luksik_T4_PRG.Data;
using Projekt_Luksik_T4_PRG.Models;
using Projekt_Luksik_T4_PRG.Services;
using Xunit;

namespace Projekt_Luksik_T4_PRG
{
    public class UnitTests
    {
        private readonly Calculator _calculator = new();
        private readonly Mock<IRepository> _repository = new();
        private readonly OrderService _order_service;

        public UnitTests()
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

    public class IntegrationTests : IDisposable
    {
        private readonly TestApp _app = new();
        private readonly HttpClient _client;

        public IntegrationTests()
        {
            _client = _app.CreateClient();
        }

        public void Dispose()
        {
            _client.Dispose();
            _app.Dispose();
        }

        [Fact]
        public async Task GetProducts()
        {
            var response = await _client.GetAsync("/api/products");
            var products = await response.Content.ReadFromJsonAsync<List<Product>>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(6, products!.Count);
        }

        [Fact]
        public async Task SearchProducts()
        {
            var products = await _client.GetFromJsonAsync<List<Product>>("/api/products?search=MYŠ");

            Assert.Equal("Bezdrátová myš", Assert.Single(products!).Name);
        }

        [Fact]
        public async Task GetProduct()
        {
            var response = await _client.GetAsync("/api/products/1");
            var product = await response.Content.ReadFromJsonAsync<Product>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Mechanická klávesnice", product!.Name);
            Assert.Equal(1299, product.Price);
        }

        [Fact]
        public async Task GetMissingProduct()
        {
            var response = await _client.GetAsync("/api/products/999");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task AddProduct()
        {
            await Login("admin", "Admin123!");

            var response = await _client.PostAsJsonAsync("/api/products", new ProductData("Lampa", "Stolní", 249.90m, 3));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var created = await response.Content.ReadFromJsonAsync<Product>();
            var saved = _app.Query(db => db.Products.Single(p => p.Id == created!.Id));
            Assert.Equal("Lampa", saved.Name);
            Assert.Equal(249.90m, saved.Price);
        }

        [Fact]
        public async Task AddInvalidProduct()
        {
            await Login("admin", "Admin123!");

            var response = await _client.PostAsJsonAsync("/api/products", new ProductData("Lampa", null, -5, 3));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
            Assert.Equal("Cena musí být větší než nula.", problem!.Detail);
            Assert.Equal(6, _app.Query(db => db.Products.Count()));
        }

        [Fact]
        public async Task AddProductWithoutLogin()
        {
            var response = await _client.PostAsJsonAsync("/api/products", new ProductData("Lampa", null, 249, 3));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal(6, _app.Query(db => db.Products.Count()));
        }

        [Fact]
        public async Task AddProductAsCustomer()
        {
            await Login("zakaznik", "Zakaznik123!");

            var response = await _client.PostAsJsonAsync("/api/products", new ProductData("Lampa", null, 249, 3));

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal(6, _app.Query(db => db.Products.Count()));
        }

        [Fact]
        public async Task EditProduct()
        {
            await Login("admin", "Admin123!");

            var response = await _client.PutAsJsonAsync("/api/products/2", new ProductData("Herní myš", "Nová", 799, 12));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var saved = _app.Query(db => db.Products.Single(p => p.Id == 2));
            Assert.Equal("Herní myš", saved.Name);
            Assert.Equal(799, saved.Price);
            Assert.Equal(12, saved.Stock);
        }

        [Fact]
        public async Task DeleteProduct()
        {
            await Login("admin", "Admin123!");

            var response = await _client.DeleteAsync("/api/products/2");

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.False(_app.Query(db => db.Products.Any(p => p.Id == 2)));
        }

        [Fact]
        public async Task WrongPassword()
        {
            var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginData("admin", "spatneheslo"));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.False(response.Headers.Contains("Set-Cookie"));
        }

        [Fact]
        public async Task DuplicateUser()
        {
            var response = await _client.PostAsJsonAsync("/api/auth/register", new LoginData("Zakaznik", "NoveHeslo1"));

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal(2, _app.Query(db => db.Users.Count()));
        }

        [Fact]
        public async Task CreateOrder()
        {
            await Login("zakaznik", "Zakaznik123!");
            var request = new OrderData([new CartItem(1, 2)], "SLEVA10", "Dlouhá 1, Praha");

            var response = await _client.PostAsJsonAsync("/api/orders", request);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var order = await response.Content.ReadFromJsonAsync<Order>();
            Assert.Equal(2338.20m, order!.Total);

            var saved = _app.Query(db => db.Orders.Include(o => o.Items).Single());
            Assert.Equal(order.Id, saved.Id);
            Assert.Equal(2, Assert.Single(saved.Items).Quantity);
            Assert.Equal(8, _app.Query(db => db.Products.Single(p => p.Id == 1).Stock));
        }

        [Fact]
        public async Task OrderSoldOut()
        {
            await Login("zakaznik", "Zakaznik123!");
            var request = new OrderData([new CartItem(1, 1), new CartItem(6, 1)], null, "Dlouhá 1, Praha");

            var response = await _client.PostAsJsonAsync("/api/orders", request);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal(0, _app.Query(db => db.Orders.Count()));
            Assert.Equal(10, _app.Query(db => db.Products.Single(p => p.Id == 1).Stock));
        }

        [Fact]
        public async Task OtherUserOrder()
        {
            await Login("zakaznik", "Zakaznik123!");
            var request = new OrderData([new CartItem(1, 1)], null, "Dlouhá 1, Praha");
            var created = await _client.PostAsJsonAsync("/api/orders", request);
            var order = await created.Content.ReadFromJsonAsync<Order>();
            var my_response = await _client.GetAsync($"/api/orders/{order!.Id}");

            using var other_client = _app.CreateClient();
            var register = await other_client.PostAsJsonAsync("/api/auth/register", new LoginData("jiny", "JineHeslo1"));
            register.EnsureSuccessStatusCode();
            var other_response = await other_client.GetAsync($"/api/orders/{order.Id}");

            Assert.Equal(HttpStatusCode.OK, my_response.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, other_response.StatusCode);
        }

        private async Task Login(string user_name, string password)
        {
            var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginData(user_name, password));
            response.EnsureSuccessStatusCode();
        }
    }

    public class SeleniumTests : IDisposable
    {
        private readonly TestApp _app = new();
        private readonly ChromeDriver _driver;
        private readonly WebDriverWait _wait;

        public SeleniumTests()
        {
            var address = _app.StartOnRealPort();

            var options = new ChromeOptions();
            options.AddArgument("--window-size=1280,900");
            options.AddUserProfilePreference("credentials_enable_service", false);
            options.AddUserProfilePreference("profile.password_manager_leak_detection", false);
            if (Environment.GetEnvironmentVariable("SELENIUM_HEADED") != "1")
            {
                options.AddArgument("--headless=new");
            }

            _driver = new ChromeDriver(options);
            _wait = new WebDriverWait(_driver, TimeSpan.FromSeconds(10));
            _wait.IgnoreExceptionTypes(typeof(NoSuchElementException), typeof(StaleElementReferenceException));

            _driver.Navigate().GoToUrl(address);
            WaitForProductCount(6);
        }

        public void Dispose()
        {
            _driver.Quit();
            _app.Dispose();
        }

        [Fact]
        public void HomePage()
        {
            var sold_out = _driver.FindElement(By.CssSelector("[data-product-id='6'] .add-to-cart"));

            Assert.Equal("Shop", _driver.Title);
            Assert.Equal("Vyprodáno", sold_out.Text);
            Assert.False(sold_out.Enabled);
        }

        [Fact]
        public void SearchProduct()
        {
            Search("monitor");

            WaitForProductCount(1);
            WaitForText(".product-card h2", "Monitor 27\"");
        }

        [Fact]
        public void SearchNothing()
        {
            Search("neexistující věc");

            WaitForText("#no-products", "Nic jsme nenašli.");
            WaitForProductCount(0);
        }

        [Fact]
        public void WrongPassword()
        {
            FillLogin("zakaznik", "spatneheslo");

            WaitForText("#message", "Nesprávné jméno nebo heslo.");
            Assert.False(IsDisplayed("user-name"));
        }

        [Fact]
        public void LoginLogout()
        {
            Login("zakaznik", "Zakaznik123!");
            Assert.True(IsDisplayed("nav-orders"));
            Assert.False(IsDisplayed("nav-admin"));

            Click("#logout");

            WaitForText("#nav-login", "Přihlásit se");
            Assert.False(IsDisplayed("nav-orders"));
        }

        [Fact]
        public void CartPrice()
        {
            AddToCart(2, 1);
            AddToCart(5, 2);
            Click("#nav-cart");

            WaitForText("#subtotal", "798,00 Kč");
            WaitForText("#shipping", "99,00 Kč");
            WaitForText("#total", "897,00 Kč");
        }

        [Fact]
        public void WrongCoupon()
        {
            AddToCart(2, 1);
            Click("#nav-cart");
            WaitForText("#total", "698,00 Kč");

            Fill("#coupon", "NEPLATNY");
            Click("#apply-coupon");

            WaitForText("#message", "Neplatný slevový kód.");
            WaitForText("#total", "698,00 Kč");
        }

        [Fact]
        public void OrderScenario()
        {
            Login("zakaznik", "Zakaznik123!");

            Search("klávesnice");
            WaitForProductCount(1);
            AddToCart(1, 1);

            Click("#nav-cart");
            WaitForText("#total", "1 398,00 Kč");
            Fill("#address", "Dlouhá 1, Praha");
            Click("#place-order");

            WaitForText("#confirmation h1", "Děkujeme za objednávku");
            WaitForText("#confirmation-total", "1 398,00 Kč");
            WaitForText("#cart-count", "0");

            Assert.Equal("Dlouhá 1, Praha", _app.Query(db => db.Orders.Single().Address));
            Assert.Equal(9, _app.Query(db => db.Products.Single(p => p.Id == 1).Stock));
        }

        [Fact]
        public void RegisterScenario()
        {
            AddToCart(2, 1);
            AddToCart(2, 2);
            Click("#nav-cart");
            WaitForText("#total", "1 297,00 Kč");

            Fill("#coupon", "SLEVA10");
            Click("#apply-coupon");
            WaitForText("#total", "1 177,20 Kč");

            Fill("#address", "Krátká 2, Brno");
            Click("#place-order");
            WaitForText("#message", "Pro dokončení objednávky se přihlaste.");

            Fill("#register-name", "novacek");
            Fill("#register-password", "NoveHeslo1");
            Click("#register-button");
            WaitForText("#user-name", "novacek");
            WaitForText("#total", "1 177,20 Kč");

            Fill("#address", "Krátká 2, Brno");
            Click("#place-order");
            WaitForText("#confirmation-total", "1 177,20 Kč");

            Click("#nav-orders");
            WaitForText(".order li", "2× Bezdrátová myš");
            WaitForText(".order .order-total", "1 177,20 Kč");
        }

        [Fact]
        public void AdminScenario()
        {
            Login("admin", "Admin123!");
            Click("#nav-admin");

            Fill("#product-name", "Stolní lampa");
            Fill("#product-description", "LED");
            Fill("#product-price", "249");
            Fill("#product-stock", "3");
            Click("#save-product");
            WaitForText("#message", "Stolní lampa: produkt byl uložen.");

            Click("#nav-shop");
            WaitForProductCount(7);
            Search("lampa");
            WaitForProductCount(1);
            WaitForText(".product-card .price", "249,00 Kč");

            Click("#nav-admin");
            Click("#admin-products tr:last-child .delete-product");
            _wait.Until(d => d.SwitchTo().Alert()).Accept();
            WaitForText("#message", "Stolní lampa: produkt byl smazán.");

            Click("#nav-shop");
            WaitForText("#no-products", "Nic jsme nenašli.");
            Assert.False(_app.Query(db => db.Products.Any(p => p.Name == "Stolní lampa")));
        }

        private void Login(string user_name, string password)
        {
            FillLogin(user_name, password);
            WaitForText("#user-name", user_name);
        }

        private void FillLogin(string user_name, string password)
        {
            Click("#nav-login");
            Fill("#login-name", user_name);
            Fill("#login-password", password);
            Click("#login-button");
        }

        private void Search(string text)
        {
            Fill("#search", text);
            Click("#search-button");
        }

        private void AddToCart(int product_id, int expected_count)
        {
            Click($"[data-product-id='{product_id}'] .add-to-cart");
            WaitForText("#cart-count", expected_count.ToString());
        }

        private bool IsDisplayed(string id)
        {
            return _driver.FindElement(By.Id(id)).Displayed;
        }

        private void Click(string selector)
        {
            _wait.Message = "Nejde kliknout na " + selector;
            _wait.Until(d =>
            {
                var element = d.FindElement(By.CssSelector(selector));
                if (!element.Displayed || !element.Enabled)
                {
                    return false;
                }
                element.Click();
                return true;
            });
        }

        private void Fill(string selector, string text)
        {
            _wait.Message = "Nejde vyplnit " + selector;
            _wait.Until(d => d.FindElement(By.CssSelector(selector)).Displayed);

            var element = _driver.FindElement(By.CssSelector(selector));
            element.Clear();
            element.SendKeys(text);
        }

        private void WaitForText(string selector, string expected)
        {
            _wait.Message = selector + " neobsahuje text " + expected;
            _wait.Until(d =>
            {
                var element = d.FindElement(By.CssSelector(selector));
                return element.Displayed && Regex.Replace(element.Text, @"\s+", " ") == expected;
            });
        }

        private void WaitForProductCount(int count)
        {
            _wait.Message = "Počet produktů není " + count;
            _wait.Until(d => d.FindElements(By.ClassName("product-card")).Count == count);
        }
    }

    public class TestApp : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection;

        public TestApp()
        {
            _connection = new SqliteConnection($"Data Source=test-{Guid.NewGuid()};Mode=Memory;Cache=Shared");
            _connection.Open();
        }

        public string StartOnRealPort()
        {
            UseKestrel(0);
            StartServer();
            var server = Services.GetRequiredService<IServer>();
            return server.Features.Get<IServerAddressesFeature>()!.Addresses.First();
        }

        public T Query<T>(Func<ShopDb, T> query)
        {
            using var scope = Services.CreateScope();
            return query(scope.ServiceProvider.GetRequiredService<ShopDb>());
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Shop", _connection.ConnectionString);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            _connection.Dispose();
        }
    }
}
