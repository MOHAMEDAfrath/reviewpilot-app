using System.Collections.Generic;

namespace Shop;

public class OrderService
{
    private readonly Dictionary<int, decimal> _subtotals = new();

    public void Add(int orderId, decimal subtotal)
    {
        _subtotals[orderId] = subtotal;
    }

    public decimal GetTotal(int orderId)
    {
        if (!_subtotals.TryGetValue(orderId, out var subtotal))
        {
            return 0;
        }

        return subtotal + 5;
    }
}
