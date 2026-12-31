namespace Shop;

public class NameCleaner
{
    public string Clean(string name)
    {
        name.Trim();
        return name.ToUpperInvariant();
    }
}
