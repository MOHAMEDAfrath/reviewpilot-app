using System.Threading.Tasks;

namespace Shop;

public class ReceiptSender
{
    public async void Send(string email)
    {
        await Task.Delay(100);
        System.Console.WriteLine($"Receipt sent to {email}");
    }
}
