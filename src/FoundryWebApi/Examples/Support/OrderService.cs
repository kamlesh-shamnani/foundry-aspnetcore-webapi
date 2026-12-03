using System.ComponentModel;

namespace FoundryWebApi.Examples.Support;

public record Order(string OrderId, string CustomerEmail, string Product, string Status, DateOnly? DeliveryDate);

/// <summary>
/// A fake order system with a few hard-coded orders.
/// In a real business this would call your database or another API.
/// The [Description] text tells the AI model WHEN and HOW to use each method.
/// </summary>
public class OrderService
{
    private static readonly List<Order> Orders =
    [
        new("1001", "asha@example.com",  "Wireless Mouse",      "Delivered",  new DateOnly(2026, 11, 28)),
        new("1002", "asha@example.com",  "USB-C Charger",       "Shipped",    new DateOnly(2026, 12, 6)),
        new("1003", "ravi@example.com",  "Laptop Stand",        "Processing", null),
        new("1004", "maria@example.com", "Noise-Cancelling Headphones", "Cancelled", null),
    ];

    [Description("Gets the status and delivery date of one order by its order ID, for example 1002.")]
    public string GetOrderStatus(
        [Description("The order ID, for example 1002")] string orderId)
    {
        var order = Orders.FirstOrDefault(o => o.OrderId == orderId.Trim());
        if (order is null)
        {
            return $"No order found with ID {orderId}.";
        }

        var delivery = order.DeliveryDate is null ? "no delivery date yet" : $"delivery date {order.DeliveryDate:dd MMM yyyy}";
        return $"Order {order.OrderId}: {order.Product}, status {order.Status}, {delivery}.";
    }

    [Description("Lists all orders for a customer, found by the customer's email address.")]
    public string GetOrdersForCustomer(
        [Description("The customer's email address")] string email)
    {
        var orders = Orders.Where(o => o.CustomerEmail.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (orders.Count == 0)
        {
            return $"No orders found for {email}.";
        }

        return string.Join("\n", orders.Select(o => $"Order {o.OrderId}: {o.Product}, status {o.Status}"));
    }
}
