using System.Text.RegularExpressions;

namespace ReviewPilot.Api.GitHub;

public static class PatchLines
{
    public static IReadOnlySet<int> ChangedLines(string patch)
    {
        var changed = new HashSet<int>();
        int counter = 0;
        var lines = patch.Split('\n');
        foreach (var line in lines)
        {
            if (line.StartsWith("@@"))
            {
                string pattern = @"\+([0-9]+)";
                var match = Regex.Match(line, pattern);
                if (match.Success)
                {
                    counter = int.Parse(match.Groups[1].Value);
                }
            }
            else if (line.StartsWith(' '))
            {
                counter++;
            }
            else if (line.StartsWith('+'))
            {
                changed.Add(counter);
                counter++;
            }
        }

        return changed;
    }
}
