using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Projekt_Luksik_T4_PRG.Models;

namespace Projekt_Luksik_T4_PRG.Data
{
    public class ShopDb(DbContextOptions<ShopDb> options) : DbContext(options)
    {
        public DbSet<User> Users => Set<User>();
        public DbSet<Product> Products => Set<Product>();
        public DbSet<Order> Orders => Set<Order>();

        protected override void OnModelCreating(ModelBuilder model_builder)
        {
            model_builder.Entity<User>().HasIndex(u => u.UserName).IsUnique();

            model_builder.Entity<Product>().Property(p => p.Stock).IsConcurrencyToken();
        }

        public void CreateAndSeed()
        {
            Database.EnsureCreated();
            if (Users.Any())
            {
                return;
            }

            Users.AddRange(
                CreateUser("admin", "Admin123!", Roles.Admin),
                CreateUser("zakaznik", "Zakaznik123!", Roles.Customer));

            Products.AddRange(
                new Product { Id = 1, Name = "Mechanická klávesnice", Description = "Česká, podsvícená, červené spínače", Price = 1299, Stock = 10 },
                new Product { Id = 2, Name = "Bezdrátová myš", Description = "Tichá, na jednu baterii", Price = 599, Stock = 25 },
                new Product { Id = 3, Name = "Monitor 27\"", Description = "QHD, IPS, 144 Hz", Price = 5490, Stock = 5 },
                new Product { Id = 4, Name = "Sluchátka", Description = "Uzavřená, s mikrofonem", Price = 1890, Stock = 8 },
                new Product { Id = 5, Name = "USB-C kabel", Description = "2 metry, 100 W", Price = 199, Stock = 50 },
                new Product { Id = 6, Name = "Webkamera", Description = "Full HD s krytkou", Price = 1099, Stock = 0 });

            SaveChanges();
        }

        private static User CreateUser(string user_name, string password, string role)
        {
            var user = new User { UserName = user_name, Role = role };
            user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
            return user;
        }
    }
}
