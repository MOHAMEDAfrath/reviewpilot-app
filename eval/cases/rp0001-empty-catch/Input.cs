using System;

namespace Shop;

public class CacheWarmer
{
    public void Warm()
    {
        try
        {
            LoadPrices();
        }
        catch (Exception)
        {
        }
    }

    private void LoadPrices() { }
}
