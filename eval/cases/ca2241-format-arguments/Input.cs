namespace Shop;

public class OrderLabel
{
    public string Create(int orderId)
    {
        return string.Format("Order {0} for {1}", orderId);
    }
}
