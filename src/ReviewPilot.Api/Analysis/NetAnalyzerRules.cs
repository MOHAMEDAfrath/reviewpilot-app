using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReviewPilot.Api.Analysis;

/// <summary>
/// The built-in .NET analyzer rules (CA...) that ReviewPilot runs, loaded from the
/// Microsoft.CodeAnalysis.NetAnalyzers DLLs copied to "analyzers/" at build time.
/// </summary>
public static class NetAnalyzerRules
{
    /// <summary>
    /// Hand-picked rules that find real bugs and work on the changed files alone.
    /// Each one has a test in NetAnalyzerRulesTests.
    /// </summary>
    public static readonly IReadOnlySet<string> RuleIds = new HashSet<string>
    {
        "CA2200", // throw ex; loses the stack trace
        "CA2016", // forward the CancellationToken
        "CA1806", // result of a call is ignored
        "CA2201", // throwing a reserved exception type, like Exception
        "CA2208", // wrong parameter name in an ArgumentException
        "CA1849", // blocking call inside an async method
        "CA1854", // ContainsKey then indexer: use TryGetValue
        "CA2017", // logging template and argument count don't match
        "CA2254", // logging template isn't a constant
        "CA2012", // ValueTask awaited twice
        "CA2013", // ReferenceEquals on value types is always false
        "CA2014", // stackalloc in a loop can overflow the stack
        "CA2021", // Cast/OfType to a type the items can never be
        "CA2022", // Stream.Read may read fewer bytes than asked
        "CA2219", // throwing in finally hides the first exception
        "CA2241", // string.Format placeholders and arguments don't match
        "CA2242", // comparing with NaN is always false
        "CA2245", // property assigned to itself
        "CA2247", // wrong options enum for TaskCompletionSource
        "CA1001", // owns a disposable field but isn't disposable
        "CA1869", // new JsonSerializerOptions for every call is slow
        "CA2100", // SQL built from text: possible SQL injection
        "CA5350", // weak cryptography, like SHA1
        "CA5351", // broken cryptography, like MD5
        "CA1065", // exception thrown where nobody expects one, like a property or ToString
        "CA1069", // two enum members with the same value
        "CA1827", // Count() > 0: use Any()
        "CA1828", // CountAsync() > 0: use AnyAsync()
        "CA1829", // Count() on a list: use its Count property
        "CA1841", // Keys.Contains: use ContainsKey
        "CA1851", // an IEnumerable read twice may run its query twice
        "CA1853", // ContainsKey before Remove is not needed
        "CA1864", // ContainsKey then Add: use TryAdd
        "CA1868", // Contains before a set's Add or Remove is not needed
        "CA1871", // ThrowIfNull boxes a nullable struct
        "CA2000", // disposable object that is never disposed
        "CA2002", // lock on this, a type or a string, which other code can lock too
        "CA2011", // property that sets itself forever
        "CA2018", // Buffer.BlockCopy counts bytes, not items
        "CA2019", // ThreadStatic field with an initial value only one thread sees
        "CA2023", // broken braces in a logging template
        "CA2024", // EndOfStream blocks in async code
        "CA2025", // object disposed while a task still uses it
        "CA2027", // Task.Delay keeps running after WhenAny
        "CA2028", // Regex.IsMatch before Regex.Match is not needed
        "CA2213", // disposable field that Dispose forgets
        "CA2214", // virtual method called in a constructor
        "CA2215", // Dispose does not call the base class
        "CA2244", // same key twice in an initializer: the first value is lost
        "CA2246", // object and its member assigned in one statement
        "CA2248", // HasFlag with another enum always throws
        "CA2259", // ThreadStatic on a non-static field does nothing
        "CA2261", // SuppressThrowing on a Task with a result throws
        "CA2264", // null check on a value that can never be null
        "CA2265", // Span compared with null
        "CA2300", // BinaryFormatter: attackers can run code
        "CA2350", // DataTable.ReadXml with untrusted data
        "CA3006", // user input used to start a program
        "CA5358", // unsafe cipher mode, like ECB
        "CA5364", // outdated security protocol, like SSL 3
        "CA5379", // password hashing with a weak algorithm
        "CA5380", // certificate added to the trusted root store
        "CA5387", // password hashing with too few rounds
        "CA5389", // zip entry can write outside its folder
        "CA5390", // encryption key in the code
        "CA5397", // outdated TLS version
        "CA5404", // token check switched off, like expiry
        "CA5405", // token check that always passes
    };

    private static readonly Lazy<IReadOnlyList<DiagnosticAnalyzer>> Analyzers = new(LoadAnalyzers);

    /// <summary>The analyzers that report at least one rule in <see cref="RuleIds"/>.</summary>
    public static IReadOnlyList<DiagnosticAnalyzer> Load() => Analyzers.Value;

    private static IReadOnlyList<DiagnosticAnalyzer> LoadAnalyzers()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "analyzers");
        var paths = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.dll") : [];
        if (paths.Length == 0)
            throw new InvalidOperationException($"No analyzer DLLs found in {folder}. Check the build copies them.");

        // Load all first: the C# DLL depends on the shared one.
        var assemblies = paths.Select(AssemblyLoadContext.Default.LoadFromAssemblyPath).ToList();

        return assemblies
            .SelectMany(LoadableTypes)
            .Where(t => !t.IsAbstract
                && typeof(DiagnosticAnalyzer).IsAssignableFrom(t)
                && t.GetCustomAttribute<DiagnosticAnalyzerAttribute>()?.Languages.Contains(LanguageNames.CSharp) == true)
            .Select(t => (DiagnosticAnalyzer)Activator.CreateInstance(t)!)
            .Where(a => a.SupportedDiagnostics.Any(d => RuleIds.Contains(d.Id)))
            .ToList();
    }

    /// <summary>
    /// The DLLs also hold code fixes (Visual Studio's light-bulb actions), which need
    /// Microsoft.CodeAnalysis.Workspaces. We don't ship it, so those types fail to load;
    /// the analyzers don't need it, so keep every type that did load.
    /// </summary>
    private static IEnumerable<Type> LoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.OfType<Type>();
        }
    }
}
