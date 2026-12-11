using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace RequestRulesApi;

#region request-rules-types
public sealed class CreateOrder
{
    [Required]
    public Customer? Customer { get; set; }

    [MinLength(1), MaxLength(10)]
    public List<OrderLine> Lines { get; set; } = [];

    [StringLength(200)]
    public string? Note { get; set; }
}

public sealed class Customer
{
    [Required, StringLength(50)]
    public string Name { get; set; } = "";

    [Required, EmailAddress]
    public string Email { get; set; } = "";
}

public sealed class OrderLine
{
    [Required, RegularExpression("^[A-Z]{3}-[0-9]{4}$")]
    public string Sku { get; set; } = "";

    [Range(1, 100)]
    public int Quantity { get; set; }
}
#endregion

/// <summary>Returns 400 with the errors of each rule that a request breaks, as every <c>[ApiController]</c> does.</summary>
[ApiController]
[Route("orders")]
public sealed class OrdersController(OrderBook book) : ControllerBase
{
    [HttpPost]
    public ActionResult<int> Create(CreateOrder order) => book.Add(order);
}

public sealed class OrderBook
{
    private readonly List<CreateOrder> _orders = [];

    public int Add(CreateOrder order)
    {
        lock (_orders)
        {
            _orders.Add(order);
            return _orders.Count;
        }
    }
}
