namespace Shop;

public record Customer(string Name, string Email);

public class CustomerSearch
{
    public string FindEmail(List<Customer> customers, string name)
    {
        return customers.FirstOrDefault(c => c.Name == name).Email;
    }
}
