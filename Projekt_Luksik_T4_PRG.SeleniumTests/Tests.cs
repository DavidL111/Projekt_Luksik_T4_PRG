using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;
using Projekt_Luksik_T4_PRG.Data;
using Xunit;

namespace Projekt_Luksik_T4_PRG.SeleniumTests
{
    public class Tests : IDisposable
    {
        private readonly TestApp _app = new();
        private readonly ChromeDriver _driver;
        private readonly WebDriverWait _wait;

        public Tests()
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
