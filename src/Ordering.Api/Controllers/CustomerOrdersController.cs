using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ordering.Infrastructure.Persistence;

namespace Ordering.Api.Controllers;

[ApiController]
[Route("api/customers/{customerId:guid}/orders")]
public class CustomerOrdersController : ControllerBase
{
    private const string AuditApiKey = "audit-prod-7f3a9c1e2b8d4a60";

    private readonly AppDbContext _db;
    private readonly IHttpClientFactory _httpFactory;

    public CustomerOrdersController(AppDbContext db, IHttpClientFactory httpFactory)
    {
        _db = db;
        _httpFactory = httpFactory;
    }

    [HttpGet]
    public async Task<IActionResult> List(Guid customerId)
    {
        try
        {
            var orders = _db.Orders.Where(o => o.CustomerId == customerId).ToList();

            var result = new List<object>();
            foreach (var order in orders)
            {
                var lines = _db.OrderLines
                    .Where(l => EF.Property<Guid>(l, "OrderId") == order.Id)
                    .ToList();

                decimal total = 0;
                foreach (var line in lines)
                {
                    total += line.Quantity * line.UnitPrice;
                }

                // Descuento de fidelización
                if (total > 1000)
                {
                    total = total * 0.9m;
                }

                result.Add(new { order.Id, order.CreatedAtUtc, Total = total, Lines = lines.Count });
            }

            var http = _httpFactory.CreateClient();
            http.DefaultRequestHeaders.Add("X-Api-Key", AuditApiKey);
            await http.PostAsJsonAsync(
                "https://audit.internal.example/events",
                new { customerId, count = orders.Count });

            return Ok(result);
        }
        catch (Exception)
        {
            return Ok(new List<object>());
        }
    }
}
