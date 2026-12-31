using System.Threading;
using System.Threading.Tasks;

namespace Shop;

public class EmailSender
{
    public async Task SendAsync(string to, CancellationToken cancellationToken)
    {
        await Task.Delay(500);
        await Task.Yield();
    }
}
