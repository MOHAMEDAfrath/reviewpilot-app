using System;

namespace Shop;

public class PaymentGateway
{
    public void Charge(decimal amount)
    {
        if (amount <= 0)
        {
            throw new Exception("Amount must be positive");
        }
    }
}
