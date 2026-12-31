using System.Data.Common;

namespace Shop;

public class CustomerSearch
{
    public void Prepare(DbCommand command, string name)
    {
        command.CommandText = "SELECT * FROM Customers WHERE Name = '" + name + "'";
    }
}
