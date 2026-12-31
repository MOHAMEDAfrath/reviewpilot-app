using System.Collections.Generic;

namespace Shop;

public class PriceList
{
    public decimal GetPrice(Dictionary<string, decimal> prices, string sku)
    {
        if (prices.ContainsKey(sku))
        {
            return prices[sku];
        }

        return 0m;
    }
}
