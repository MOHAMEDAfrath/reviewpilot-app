using Microsoft.Extensions.Logging.Abstractions;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.GitHub;

namespace ReviewPilot.Tests;

/// <summary>
/// One planted bug (or more) for each rule, in a class without any "using" line, as in a modern
/// project. The rules run together, exactly as on a real pull request.
/// </summary>
public class RuleCoverageTests
{
    private static readonly RoslynReviewer Reviewer = RoslynReviewer.CreateDefault(NullLogger<RoslynReviewer>.Instance);

    private static async Task<IEnumerable<string>> AnalyzeAsync(string code)
    {
        string[] lines = ["using System.Text.RegularExpressions;", "public class Demo", "{", code, "}"];
        var findings = await Reviewer.AnalyzeAsync(
            [new SourceFile("Demo.cs", string.Join("\n", lines), new HashSet<int> { 4 })]);
        return findings.Select(f => f.RuleId);
    }

    public static readonly TheoryData<string, string> Bugs = new()
    {
        { "CA1065", """public override string ToString() { throw new InvalidOperationException(); }""" },
        { "CA1069", """enum E { A = 1, B = 1 }""" },
        { "CA1827", """bool M(IEnumerable<int> a) => a.Count() > 0;""" },
        { "CA1828", """async Task<bool> M(IQueryable<int> a) => await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(a) > 0;""" },
        { "CA1829", """int M(List<int> a) => a.Count();""" },
        { "CA1841", """bool M(Dictionary<int, int> a) => a.Values.Contains(1) || a.Keys.Contains(1);""" },
        { "CA1851", """void M(IEnumerable<int> a) { foreach (var x in a) { } foreach (var y in a) { } }""" },
        { "CA1853", """void M(Dictionary<int, int> a) { if (a.ContainsKey(1)) a.Remove(1); }""" },
        { "CA1864", """void M(Dictionary<int, int> a) { if (!a.ContainsKey(1)) a.Add(1, 2); }""" },
        { "CA1868", """void M(HashSet<int> a) { if (!a.Contains(1)) a.Add(1); }""" },
        { "CA1871", """void M(int? x) { ArgumentNullException.ThrowIfNull(x); }""" },
        { "CA2000", """void M(string p) { var s = new FileStream(p, FileMode.Open); s.ReadByte(); }""" },
        { "CA2000", """void M(string p) { var s = File.OpenRead(p); s.ReadByte(); }""" },
        { "CA2000", """void M(string p) { var s = new StreamReader(p); Console.WriteLine(s.ReadLine()); }""" },
        { "CA2002", """void M() { lock (typeof(string)) { } lock ("a") { } }""" },
        { "CA2002", """void M() { lock (this) { } }""" },
        { "CA2011", """int _x; public int X { get => _x; set { X = value; } }""" },
        { "CA2018", """void M(int[] a, int[] b) { Buffer.BlockCopy(a, 0, b, 0, a.Length); }""" },
        { "CA2019", """[ThreadStatic] static int _x = 5; int M() => _x;""" },
        { "CA2023", """void M(Microsoft.Extensions.Logging.ILogger l) { Microsoft.Extensions.Logging.LoggerExtensions.LogInformation(l, "a {b", 1); }""" },
        { "CA2024", """async Task M(StreamReader r) { while (!r.EndOfStream) { await r.ReadLineAsync(); } }""" },
        { "CA2025", """Task M() { using var s = new MemoryStream(); return N(s); } async Task N(Stream s) { await Task.Yield(); s.ReadByte(); }""" },
        { "CA2027", """async Task M(Task t) { await Task.WhenAny(t, Task.Delay(1000)); }""" },
        { "CA2028", """void M(string s) { if (Regex.IsMatch(s, "a")) { var m = Regex.Match(s, "a"); Console.WriteLine(m); } }""" },
        { "CA2213", """class D : IDisposable { FileStream _s = new FileStream("a", FileMode.Open); public void Dispose() { } }""" },
        { "CA2214", """public class B { public B() { V(); } protected virtual void V() { } }""" },
        { "CA2215", """class B1 : IDisposable { public virtual void Dispose() { } } class C1 : B1 { public override void Dispose() { } }""" },
        { "CA2244", """void M() { var d = new Dictionary<int, int> { [1] = 1, [1] = 2 }; Console.WriteLine(d); }""" },
        { "CA2246", """class N { public N Next; } void M(N a, N b) { a.Next = a = b; }""" },
        { "CA2248", """enum E1 { A } enum E2 { A } bool M(E1 e) => e.HasFlag(E2.A);""" },
        { "CA2259", """[ThreadStatic] int _x; int M() => _x++;""" },
        { "CA2261", """async Task M(Task<int> t) { await t.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing); }""" },
        { "CA2264", """void M(int x) { ArgumentNullException.ThrowIfNull(x); }""" },
        { "CA2265", """bool M(Span<int> s) => s == null;""" },
        { "CA2300", """object M(Stream s) => new System.Runtime.Serialization.Formatters.Binary.BinaryFormatter().Deserialize(s);""" },
        { "CA2350", """void M(System.Data.DataTable t, string p) { t.ReadXml(p); }""" },
        { "CA3006", """class C : Microsoft.AspNetCore.Mvc.Controller { public void G() { System.Diagnostics.Process.Start(Request.Query["p"].ToString()); } }""" },
        { "CA5358", """void M(System.Security.Cryptography.Aes a) { a.Mode = System.Security.Cryptography.CipherMode.ECB; }""" },
        { "CA5364", """void M() { System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Ssl3; }""" },
        { "CA5379", """byte[] M(string p, byte[] s) => new System.Security.Cryptography.Rfc2898DeriveBytes(p, s, 100000, System.Security.Cryptography.HashAlgorithmName.SHA1).GetBytes(32);""" },
        { "CA5380", """void M(System.Security.Cryptography.X509Certificates.X509Certificate2 c) { var s = new System.Security.Cryptography.X509Certificates.X509Store(System.Security.Cryptography.X509Certificates.StoreName.Root); s.Add(c); }""" },
        { "CA5387", """byte[] M(string p, byte[] s) => new System.Security.Cryptography.Rfc2898DeriveBytes(p, s, 1000, System.Security.Cryptography.HashAlgorithmName.SHA256).GetBytes(32);""" },
        { "CA5389", """void M(System.IO.Compression.ZipArchiveEntry e, string d) { System.IO.Compression.ZipFileExtensions.ExtractToFile(e, Path.Combine(d, e.FullName)); }""" },
        { "CA5390", """void M(System.Security.Cryptography.Aes a) { a.Key = System.Text.Encoding.UTF8.GetBytes("0123456789abcdef"); }""" },
        { "CA5397", """object M() => new System.Net.Security.SslClientAuthenticationOptions { EnabledSslProtocols = System.Security.Authentication.SslProtocols.Tls };""" },
        { "CA5404", """object M() => new Microsoft.IdentityModel.Tokens.TokenValidationParameters { ValidateLifetime = false };""" },
        { "CA5405", """object M() => new Microsoft.IdentityModel.Tokens.TokenValidationParameters { AudienceValidator = (a, b, c) => true };""" },
        { "CS0162", """int M() { return 1; Console.WriteLine(); }""" },
        { "CS0162", """int M(IFoo f) { f.X(); return 1; Console.WriteLine(); }""" },
        { "CS0251", """int M(int[] a) => a[-1];""" },
        { "CS0472", """bool M(int a) => a == null;""" },
        { "CS0642", """void M(bool a) { if (a); { Console.WriteLine(); } }""" },
        { "CS0652", """bool M(byte a) => a == 300;""" },
        { "CS0659", """class Point { public override bool Equals(object o) => true; }""" },
        { "CS0665", """void M(bool a) { if (a = true) { } }""" },
        { "CS1717", """int a; void M(int a) { a = a; }""" },
        { "CS1718", """bool M(int a) => a == a;""" },
        { "CS4014", """async Task M() { N(); await Task.Yield(); } Task N() => Task.CompletedTask;""" },
        { "CS8509", """int M(DayOfWeek d) => d switch { DayOfWeek.Monday => 1 };""" },
        { "RP0004", """async Task M(IOrders o) { o.SaveAsync(); await Task.Yield(); }""" },
        { "RP0005", """int M(Task<int> t) => t.Result;""" },
        { "RP0005", """void M(Task t) { t.Wait(); }""" },
        { "RP0005", """int M(Task<int> t) => t.GetAwaiter().GetResult();""" },
        { "RP0006", """int M(List<string> names) => names.FirstOrDefault().Length;""" },
        { "RP0006", """int M(object o) => (o as string).Length;""" },
        { "RP0006", """async Task<int> M(IOrders o) => (await o.Items.FirstOrDefaultAsync()).Length;""" },
        { "RP0006", """string M(Shop s) => s.Orders.FirstOrDefault().Name;""" }, // Orders is in another file
        { "RP0006", """string M(List<System.Security.Claims.Claim> c) => c.FirstOrDefault(x => x.Type == "a").Value;""" },
        { "RP0007", """double M(int a, int b) => a / b;""" },
        { "RP0007", """decimal M(int a, int b) => (decimal)(a / b);""" },
        { "RP0007", """double M(int done, int all) => Math.Round(done / all * 100.0);""" },
        { "RP0008", """void M(ILogger logger, string password) { logger.LogInformation("Sign-in with {Password}", password); }""" },
        { "RP0008", """void M(User user) { Console.WriteLine($"key: {user.ApiKey}"); }""" },
        { "RP0009", """void M(DbSet o, string name) { o.FromSqlRaw($"SELECT * FROM a WHERE n = '{name}'"); }""" },
        { "RP0009", """void M(IDb db, string name) { var sql = "SELECT * FROM a WHERE n = '" + name + "'"; db.QueryAsync(sql); }""" },
        { "RP0009", """void M(DbSet o, string name) { var sql = $"SELECT * FROM a WHERE n = '{name}'"; o.FromSql(sql); }""" },
        { "RP0009", """void M(DbSet o, string name) { o.FromSql("SELECT * FROM a WHERE n = '" + name + "'"); }""" },
        { "CA2100", """void M(Microsoft.Data.SqlClient.SqlConnection c, string n) { using var q = new Microsoft.Data.SqlClient.SqlCommand("SELECT * FROM a WHERE n = '" + n + "'", c); }""" },
        { "CA2100", """void M(System.Data.SqlClient.SqlConnection c, string n) { using var q = new System.Data.SqlClient.SqlCommand("SELECT * FROM a WHERE n = '" + n + "'", c); }""" },
        { "RP0010", """void M(HttpClientHandler h) { h.ServerCertificateCustomValidationCallback = (a, b, c, d) => true; }""" },
        { "RP0010", """void M(HttpClientHandler h) { h.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator; }""" },
        { "RP0011", """object M() => new CookieOptions { Secure = false };""" },
        { "RP0011", """void M(CookieBuilder c) { c.SecurePolicy = CookieSecurePolicy.None; }""" },
        { "RP0012", """static readonly Dictionary<int, string> Cache = new(); void M(int id) { Cache[id] = "a"; }""" },
        { "RP0012", """static List<int> _seen = new(); void M(int id) { _seen.Add(id); }""" },
        { "RP0013", """object M() => new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.All };""" },
    };

    public static readonly TheoryData<string, string> HarmlessCode = new()
    {
        { "RP0004", """async Task M(IOrders o) { await o.SaveAsync(); _ = o.SaveAsync(); }""" },
        { "RP0004", """void M(IOrders o) { o.SaveAsync(); }""" },
        { "RP0005", """int M(Order t) => t.Result;""" },
        { "RP0005", """async Task<int> M(Task<int> t) => await t;""" },
        { "RP0006", """int? M(List<string> names) => names.FirstOrDefault()?.Length;""" },
        { "RP0006", """string M(List<int> n) => n.FirstOrDefault().ToString();""" },
        { "RP0006", """int M(List<string> names) => names.FirstOrDefault("").Length;""" },
        { "RP0006", """object M(IQueryable<List<string>> q) => q.Select(x => x.FirstOrDefault().Length);""" },
        { "RP0006", """object M(IOrders o) => o.Items.Select(x => x.Lines.FirstOrDefault().Price);""" },
        { "RP0006", """string M(Dictionary<string, string> d) => d.FirstOrDefault(x => x.Key == "a").Value;""" },
        { "RP0006", """string M(Question q) => q.Choices.FirstOrDefault(x => x.Key == "a").Value;""" }, // Choices is a Dictionary in another file
        { "RP0006", """string M(Question q) => q.Choices.FirstOrDefault(x => x.Value == "a").Key;""" },
        { "RP0007", """double M(double a, int b) => a / b;""" },
        { "RP0007", """int M(int a, int b) => a / b;""" },
        { "RP0007", """double M(int a, int b) => (double)a / b;""" },
        { "RP0007", """double Half = 10 / 2;""" },
        { "RP0008", """void M(ILogger logger, bool hasPassword) { logger.LogInformation("{HasPassword}", hasPassword); }""" },
        { "RP0008", """void M(ILogger logger, string name) { logger.LogError("Wrong password for {Name}", name); }""" },
        { "RP0008", """void M(Store store, string password) { store.Log(password); }""" },
        { "RP0009", """void M(DbSet o, string name) { o.FromSqlRaw("SELECT * FROM a WHERE n = {0}", name); }""" },
        { "RP0009", """void M(DbSet o, string name) { o.FromSql($"SELECT * FROM a WHERE n = {name}"); }""" },
        { "RP0009", """void M(DbSet o, string name) { FormattableString sql = $"SELECT * FROM a WHERE n = {name}"; o.FromSql(sql); }""" },
        { "RP0009", """void M(DbSet o, string name) { var sql = "SELECT * FROM a WHERE n = {0}"; o.FromSql(sql, name); }""" },
        { "CA2100", """void M(Microsoft.Data.SqlClient.SqlConnection c, string n) { using var q = new Microsoft.Data.SqlClient.SqlCommand("SELECT * FROM a WHERE n = @n", c); q.Parameters.AddWithValue("@n", n); }""" },
        { "RP0009", """void M(IDb db, int id) { db.Query($"SELECT * FROM a WHERE id = {id}"); }""" },
        { "RP0009", """void M(ICommand c, string name) { c.Execute($"Hello {name}"); }""" },
        { "RP0010", """void M(HttpClientHandler h) { h.ServerCertificateCustomValidationCallback = (a, b, c, d) => d == 0; }""" },
        { "RP0011", """object M() => new CookieOptions { Secure = true };""" },
        { "RP0011", """void M(Car car) { car.Secure = false; }""" },
        { "RP0012", """static readonly Dictionary<int, string> Cache = new(); static readonly object Gate = new(); void M(int id) { lock (Gate) { Cache[id] = "a"; } }""" },
        { "RP0012", """readonly List<int> _seen = new(); void M(int id) { _seen.Add(id); }""" },
        { "RP0012", """static readonly System.Collections.Concurrent.ConcurrentDictionary<int, string> Cache = new(); void M(int id) { Cache[id] = "a"; }""" },
        { "RP0013", """object M() => new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.None };""" },
    };

    [Theory]
    [MemberData(nameof(Bugs))]
    public async Task Finds_the_planted_bug(string ruleId, string code)
    {
        Assert.Contains(ruleId, await AnalyzeAsync(code));
    }

    [Theory]
    [MemberData(nameof(HarmlessCode))]
    public async Task Leaves_harmless_code_alone(string ruleId, string code)
    {
        Assert.DoesNotContain(ruleId, await AnalyzeAsync(code));
    }

    [Theory] // older rules that found nothing here before the implicit usings were added
    [InlineData("CA2200", "void M() { try { M(); } catch (Exception e) { throw e; } }")]
    [InlineData("CA2201", "void M() { throw new Exception(\"x\"); }")]
    [InlineData("CA2016", "async Task M(HttpClient c, CancellationToken ct) { await c.GetStringAsync(\"http://a\"); }")]
    public async Task Works_in_a_project_with_implicit_usings(string ruleId, string code)
    {
        Assert.Contains(ruleId, await AnalyzeAsync(code));
    }

    [Fact]
    public async Task Correct_code_gets_no_findings()
    {
        Assert.Empty(await AnalyzeAsync(
            """public async Task<string> ReadAsync(string path, CancellationToken ct) { using var reader = new StreamReader(path); return await reader.ReadToEndAsync(ct); }"""));
    }
}
