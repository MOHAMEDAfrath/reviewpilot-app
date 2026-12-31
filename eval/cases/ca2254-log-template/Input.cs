using Microsoft.Extensions.Logging;

namespace Shop;

public class CheckoutService(ILogger<CheckoutService> logger)
{
    public void Complete(int orderId)
    {
        logger.LogInformation($"Order {orderId} completed");
    }
}
