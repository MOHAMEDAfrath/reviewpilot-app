using System.IO;

namespace Shop;

public class InvoiceReader
{
    public byte[] ReadHeader(Stream stream)
    {
        var header = new byte[16];
        stream.Read(header, 0, header.Length);
        return header;
    }
}
