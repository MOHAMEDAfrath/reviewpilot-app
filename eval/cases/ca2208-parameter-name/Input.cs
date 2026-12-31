using System;

namespace Shop;

public class Customer
{
    public Customer(string email)
    {
        Email = email ?? throw new ArgumentNullException("mail");
    }

    public string Email { get; }
}
