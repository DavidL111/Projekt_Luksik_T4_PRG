using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Projekt_Luksik_T4_PRG.Data;
using Projekt_Luksik_T4_PRG.Models;
using Xunit;

namespace Projekt_Luksik_T4_PRG.IntegrationTests
{
    public class Tests : IDisposable
    {
        private readonly TestApp _app = new();
        private readonly HttpClient _client;

        public Tests()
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

    public class TestApp : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection;

        public TestApp()
        {
            _connection = new SqliteConnection($"Data Source=test-{Guid.NewGuid()};Mode=Memory;Cache=Shared");
            _connection.Open();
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
