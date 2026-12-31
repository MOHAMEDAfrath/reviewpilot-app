using System;

namespace Shop;

public class OrderService
{
    public void Save(string orderId)
    {
        try
        {
            Persist(orderId);
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
            throw ex;
        }
    }

    private void Persist(string orderId) { }
}
