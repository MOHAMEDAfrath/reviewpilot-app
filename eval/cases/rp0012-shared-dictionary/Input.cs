namespace Shop;

public class PriceCache
{
    private static readonly Dictionary<int, decimal> Prices = new();

    public void Remember(int id, decimal price)
    {
        Prices[id] = price;
    }
}
