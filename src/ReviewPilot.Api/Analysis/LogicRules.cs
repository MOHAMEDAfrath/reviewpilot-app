using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReviewPilot.Api.Analysis;

/// <summary>RP0006: using the result of FirstOrDefault() or "as" at once, although it can be null.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NullResultAnalyzer() : CustomRule(Id,
    "Possible null reference", "'{0}' can give null, and using the result directly then throws a NullReferenceException")
{
    public const string Id = "RP0006";

    private static readonly string[] CanBeNull = ["FirstOrDefault", "LastOrDefault", "SingleOrDefault", "ElementAtOrDefault"];

    protected override ImmutableArray<SyntaxKind> Kinds => [SyntaxKind.SimpleMemberAccessExpression];

    protected override void Check(SyntaxNodeAnalysisContext context)
    {
        var member = (MemberAccessExpressionSyntax)context.Node;
        var value = WithoutParentheses(member.Expression);
        var source = value is AwaitExpressionSyntax wait ? WithoutParentheses(wait.Expression) : value;

        var name = source switch
        {
            BinaryExpressionSyntax cast when cast.IsKind(SyntaxKind.AsExpression) => "as",
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax } call => NameOf(call),
            _ => null,
        };
        if (name is null) return;

        var isAwaited = value is AwaitExpressionSyntax;
        var plainName = isAwaited && name.EndsWith("Async", StringComparison.Ordinal) ? name[..^"Async".Length] : name;
        if (name != "as" && !CanBeNull.Contains(plainName)) return;

        // Pairs of a dictionary are structs, so they are never null. When the dictionary is in a file
        // we can't see, Key and Value are the only sign of one.
        if (member.Name.Identifier.ValueText is "Key" or "Value" && KnownType(context, value) is null) return;

        // A number or date is never null, and a call on the result may be an extension method that allows null.
        if (KnownType(context, value) is { IsValueType: true }) return;
        if (context.SemanticModel.GetSymbolInfo(member, context.CancellationToken).Symbol is IMethodSymbol { IsExtensionMethod: true }) return;
        if (source is InvocationExpressionSyntax withDefault
            && context.SemanticModel.GetSymbolInfo(withDefault, context.CancellationToken).Symbol is IMethodSymbol method
            && method.Parameters.Any(p => p.Name == "defaultValue")) return;

        // Entity Framework turns such code into SQL, where null does no harm.
        if (IsPartOfQuery(context, member)) return;

        Report(context, member, name);
    }

    private static bool IsPartOfQuery(SyntaxNodeAnalysisContext context, SyntaxNode node) =>
        node.Ancestors().Any(a => a is QueryExpressionSyntax
            || a is AnonymousFunctionExpressionSyntax lambda
                && context.SemanticModel.GetTypeInfo(lambda, context.CancellationToken).ConvertedType
                    is null or { TypeKind: not TypeKind.Delegate });
}

/// <summary>RP0007: double x = 1 / 2; gives 0, because both numbers are whole.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class IntegerDivisionAnalyzer() : CustomRule(Id,
    "Whole-number division", "'{0}' divides two whole numbers, so the part after the decimal point is lost before the result is converted")
{
    public const string Id = "RP0007";

    protected override ImmutableArray<SyntaxKind> Kinds => [SyntaxKind.DivideExpression];

    protected override void Check(SyntaxNodeAnalysisContext context)
    {
        var division = (BinaryExpressionSyntax)context.Node;
        if (!IsWhole(KnownType(context, division)) || context.SemanticModel.GetConstantValue(division).HasValue) return;

        ExpressionSyntax outer = division;
        while (outer.Parent is ParenthesizedExpressionSyntax parentheses)
            outer = parentheses;

        var target = outer.Parent is CastExpressionSyntax cast
            ? KnownType(context, cast)
            : context.SemanticModel.GetTypeInfo(outer, context.CancellationToken).ConvertedType;

        if (target?.SpecialType is SpecialType.System_Double or SpecialType.System_Single or SpecialType.System_Decimal)
            Report(context, division, division.ToString());
    }

    private static bool IsWhole(ITypeSymbol? type) => type?.SpecialType is
        SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64;
}

/// <summary>RP0012: a static List or Dictionary changed without a lock: requests run at the same time.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SharedCollectionAnalyzer() : CustomRule(Id,
    "Shared collection without a lock", "'{0}' is static, so several threads can change it at the same time and corrupt it; use a lock or a concurrent collection")
{
    public const string Id = "RP0012";

    private static readonly string[] Collections =
        ["Dictionary", "List", "HashSet", "Queue", "Stack", "SortedDictionary", "SortedList", "SortedSet", "LinkedList"];

    private static readonly string[] Changes =
        ["Add", "AddRange", "TryAdd", "Insert", "Remove", "RemoveAt", "RemoveAll", "Clear", "Enqueue", "Dequeue", "Push", "Pop"];

    protected override ImmutableArray<SyntaxKind> Kinds =>
        [SyntaxKind.InvocationExpression, SyntaxKind.SimpleAssignmentExpression];

    protected override void Check(SyntaxNodeAnalysisContext context)
    {
        var collection = context.Node switch
        {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member }
                when Changes.Contains(member.Name.Identifier.ValueText) => member.Expression,      // _cache.Add(...)
            AssignmentExpressionSyntax { Left: ElementAccessExpressionSyntax element } => element.Expression, // _cache[id] = ...
            _ => null,
        };
        if (collection is null) return;

        if (context.SemanticModel.GetSymbolInfo(collection, context.CancellationToken).Symbol is not IFieldSymbol { IsStatic: true } field
            || !Collections.Contains(field.Type.Name)
            || field.Type.ContainingNamespace?.ToDisplayString() != "System.Collections.Generic"
            || field.GetAttributes().Any(a => a.AttributeClass?.Name == "ThreadStaticAttribute")) return;

        if (IsProtected(context.Node)) return;

        Report(context, context.Node, field.Name);
    }

    private static bool IsProtected(SyntaxNode node)
    {
        if (node.Ancestors().Any(a => a is LockStatementSyntax)) return true;

        var member = node.FirstAncestorOrSelf<MemberDeclarationSyntax>();
        // A static constructor runs only once, and Main runs before anything else.
        if (member is ConstructorDeclarationSyntax constructor && constructor.Modifiers.Any(SyntaxKind.StaticKeyword)) return true;
        if (member is MethodDeclarationSyntax { Identifier.ValueText: "Main" }) return true;

        // Other ways to lock: SemaphoreSlim, ReaderWriterLockSlim, Monitor.
        return member?.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Any(call => NameOf(call) is "Wait" or "WaitAsync" or "EnterWriteLock" or "Enter" or "TryEnter" or "EnterScope") == true;
    }
}
