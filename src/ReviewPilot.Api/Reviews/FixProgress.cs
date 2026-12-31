namespace ReviewPilot.Api.Reviews;

/// <summary>How many of the issues reported on a pull request are gone now.</summary>
public sealed record FixProgress(int Fixed, int Reported)
{
    /// <summary>
    /// Compares two lists of rule ids, counted per rule: line numbers move with every push,
    /// so they can't tell whether an issue is still the same one.
    /// </summary>
    /// <param name="reported">Every issue reported so far. A rule can be in the list several times.</param>
    /// <param name="foundNow">Every issue Roslyn finds now. It can have more than were reported.</param>
    public static FixProgress Compare(IReadOnlyList<string> reported, IReadOnlyList<string> foundNow)
    {
        var gone = reported
            .GroupBy(id => id)
            .Sum(group => Math.Max(0, group.Count() - foundNow.Count(id => id == group.Key)));

        return new FixProgress(gone, reported.Count);
    }
}
