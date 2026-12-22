using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Projekt_Luksik_T4_PRG.Data;
using Projekt_Luksik_T4_PRG.Models;
using Projekt_Luksik_T4_PRG.Services;

namespace Projekt_Luksik_T4_PRG.Controllers
{
    [ApiController]
    [Route("api/products")]
    public class ProductsController(IRepository repository) : ControllerBase
    {
        [HttpGet]
        public async Task<List<Product>> GetAll(string? search) => await repository.GetProductsAsync(search);

        [HttpGet("{id:int}")]
        public async Task<ActionResult<Product>> Get(int id)
        {
            var product = await repository.GetProductAsync(id);
            return product is null ? NotFound() : product;
        }

        [HttpPost]
        [Authorize(Roles = Roles.Admin)]
        public async Task<ActionResult<Product>> Create(ProductData input)
        {
            var product = new Product();
            Apply(input, product);
            await repository.AddProductAsync(product);
            return CreatedAtAction(nameof(Get), new { id = product.Id }, product);
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<ActionResult<Product>> Update(int id, ProductData input)
        {
            var product = await repository.GetProductAsync(id);
            if (product is null)
            {
                return NotFound();
            }

            Apply(input, product);
            await repository.UpdateProductAsync(product);
            return product;
        }

        [HttpDelete("{id:int}")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> Delete(int id)
        {
            var product = await repository.GetProductAsync(id);
            if (product is null)
            {
                return NotFound();
            }

            await repository.DeleteProductAsync(product);
            return NoContent();
        }

        private static void Apply(ProductData input, Product product)
        {
            var errors = Validator.Validate(input);
            if (errors.Count > 0)
            {
                throw new ShopError(400, string.Join(" ", errors));
            }

            product.Name = input.Name!.Trim();
            product.Description = input.Description?.Trim() ?? "";
            product.Price = input.Price;
            product.Stock = input.Stock;
        }
    }
}
