using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Projekt_Luksik_T4_PRG.Data;
using Projekt_Luksik_T4_PRG.Models;
using Projekt_Luksik_T4_PRG.Services;

namespace Projekt_Luksik_T4_PRG.Controllers
{
    [ApiController]
    [Route("api/orders")]
    [Authorize]
    public class OrdersController(OrderService order_service, IRepository repository) : ControllerBase
    {
        private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        [HttpPost("/api/cart/calculate")]
        [AllowAnonymous]
        public async Task<PriceResult> Calculate(CartData request) => await order_service.CalculateAsync(request);

        [HttpPost]
        public async Task<ActionResult<Order>> Create(OrderData request)
        {
            var order = await order_service.CreateAsync(UserId, request);
            return CreatedAtAction(nameof(Get), new { id = order.Id }, order);
        }

        [HttpGet]
        public async Task<List<Order>> GetMine() => await repository.GetOrdersAsync(UserId);

        [HttpGet("{id:int}")]
        public async Task<ActionResult<Order>> Get(int id)
        {
            var order = await repository.GetOrderAsync(id);

            return order is null || order.UserId != UserId ? NotFound() : order;
        }
    }
}
