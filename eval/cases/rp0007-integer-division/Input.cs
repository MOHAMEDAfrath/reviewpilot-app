namespace Shop;

public class ProgressReport
{
    public double Percentage(int done, int total)
    {
        return done / total * 100.0;
    }
}
