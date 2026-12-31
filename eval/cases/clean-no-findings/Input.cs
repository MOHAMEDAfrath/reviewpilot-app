using System;
using System.Threading;
using System.Threading.Tasks;

namespace Shop;

public class InventoryService
{
    public async Task<int> CountAsync(string sku, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(sku);
        await Task.Delay(10, cancellationToken);
        return sku.Length;
    }
}
