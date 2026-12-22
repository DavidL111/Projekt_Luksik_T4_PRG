using Microsoft.EntityFrameworkCore;
using Projekt_Luksik_T4_PRG.Models;
using Projekt_Luksik_T4_PRG.Services;

namespace Projekt_Luksik_T4_PRG.Data
{
    public interface IRepository
    {
        Task<List<Product>> GetProductsAsync(string? search);
        Task<Product?> GetProductAsync(int id);
        Task AddProductAsync(Product product);
        Task UpdateProductAsync(Product product);
        Task DeleteProductAsync(Product product);

        Task<List<Order>> GetOrdersAsync(int user_id);
        Task<Order?> GetOrderAsync(int id);

        Task AddOrderAsync(Order order);

        Task<User?> FindUserAsync(string user_name);
        Task AddUserAsync(User user);
    }

    public class Repository(ShopDb db) : IRepository
    {
        public async Task<List<Product>> GetProductsAsync(string? search)
        {
            var products = await db.Products.AsNoTracking().OrderBy(p => p.Id).ToListAsync();
            if (string.IsNullOrWhiteSpace(search))
            {
                return products;
            }

            return products
                .Where(p => p.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        public async Task<Product?> GetProductAsync(int id) => await db.Products.FindAsync(id);

        public Task AddProductAsync(Product product)
        {
            db.Products.Add(product);
            return SaveAsync();
        }

        public Task UpdateProductAsync(Product product)
        {
            db.Products.Update(product);
            return SaveAsync();
        }

        public Task DeleteProductAsync(Product product)
        {
            db.Products.Remove(product);
            return SaveAsync();
        }

        public Task<List<Order>> GetOrdersAsync(int user_id) =>
            db.Orders.AsNoTracking()
                .Include(o => o.Items)
                .Where(o => o.UserId == user_id)
                .OrderByDescending(o => o.Id)
                .ToListAsync();

        public Task<Order?> GetOrderAsync(int id) =>
            db.Orders.AsNoTracking().Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id);

        public Task AddOrderAsync(Order order)
        {
            db.Orders.Add(order);
            return SaveAsync();
        }

        public Task<User?> FindUserAsync(string user_name) =>
            db.Users.FirstOrDefaultAsync(u => u.UserName == user_name);

        public Task AddUserAsync(User user)
        {
            db.Users.Add(user);
            return SaveAsync();
        }

        private async Task SaveAsync()
        {
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ShopError(409, "Zásoby se mezitím změnily, zkuste to prosím znovu.");
            }
        }
    }
}
