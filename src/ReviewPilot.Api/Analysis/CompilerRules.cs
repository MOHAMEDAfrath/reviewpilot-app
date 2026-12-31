namespace ReviewPilot.Api.Analysis;

/// <summary>
/// Warnings of the C# compiler itself that point to real bugs. The others are left out: many
/// only appear because we see the changed files and not the whole project.
/// </summary>
public static class CompilerRules
{
    public static readonly IReadOnlySet<string> RuleIds = new HashSet<string>
    {
        "CS0162", // code that can never run
        "CS0251", // negative array index
        "CS0472", // comparing a value type with null: always the same answer
        "CS0642", // a stray ; ends the if or loop early
        "CS0652", // comparing with a number the type can never hold
        "CS0659", // Equals without GetHashCode
        "CS0665", // = instead of == in a condition
        "CS1717", // variable assigned to itself
        "CS1718", // variable compared with itself
        "CS4014", // async call that is not awaited
        "CS8509", // switch that misses a value
    };
}
