namespace Shop;

public class PriceFile
{
    public string? ReadFirstLine(string path)
    {
        var reader = new StreamReader(path);
        return reader.ReadLine();
    }
}
