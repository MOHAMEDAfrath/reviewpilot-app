namespace Shop;

public class ProductSearch(ShopDb db)
{
    public object Find(string name)
    {
        return db.Products.FromSqlRaw($"SELECT * FROM products WHERE name = '{name}'");
    }
}
