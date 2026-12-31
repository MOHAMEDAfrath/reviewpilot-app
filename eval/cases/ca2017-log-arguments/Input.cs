using Microsoft.Extensions.Logging;

namespace Shop;

public class ShippingService(ILogger<ShippingService> logger)
{
    public void Ship(int orderId, string city)
    {
        logger.LogInformation("Order {OrderId} shipped to {City}", orderId);
    }
}
