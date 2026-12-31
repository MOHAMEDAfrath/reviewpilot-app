using System.IO;
using System.Threading.Tasks;

namespace Shop;

public class ReportLoader
{
    public async Task<string> LoadAsync(string path)
    {
        await Task.Yield();
        var text = File.ReadAllText(path);
        return text.Trim();
    }
}
