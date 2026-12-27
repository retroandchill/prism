using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Compiler.Binding;
using Prism.Compiler.Declarations;
using Prism.Compiler.Symbols.Synthesized;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;
using Prism.Text;
using Prism.Utils;
using ZLinq;

namespace Prism.Compiler.Symbols.Source;

internal sealed class SourceNamespaceSymbol : SourceMemberContainerSymbol, INamespaceSymbolData, ICompletableSymbolData
{
    private readonly MergedNamespaceDeclaration _mergedDeclaration;
    private readonly Lock _memberChecksLock = new();
    private DeclaredMembers? _declaredMembers;
    private readonly NamespaceMemberCache _memberCache;

    private sealed class DeclaredMembers
    {
        public required ImmutableArray<NamespaceSymbol> NestedNamespaces { get; init; }

        public required ImmutableArray<NamedTypeSymbol> NamedTypes { get; init; }

        public required ImmutableArray<VariableSymbol> GlobalVariables { get; init; }

        public required ImmutableArray<FunctionSymbol> Functions { get; init; }

        public required ImmutableArray<TypeAliasSymbol> TypeAliases { get; init; }
    }

    public SourceNamespaceSymbol(
        Compilation compilation,
        MergedNamespaceDeclaration declaration,
        AssemblySymbol assembly,
        BindingContext context,
        NamespaceSymbol? containingSymbol = null
    )
        : base(compilation)
    {
        _mergedDeclaration = declaration;
        ContainingAssembly = assembly;
        ContainingNamespace = containingSymbol;

        PublicSymbol = new NamespaceSymbol(this);
        _memberCache = new NamespaceMemberCache(PublicSymbol);
        foreach (var decl in _mergedDeclaration.Declarations)
        {
            context.Diagnostics?.AddRange(decl.Diagnostics);
            DeclaringCompilation.CacheSymbol(decl.SyntaxReference.Syntax, PublicSymbol);
        }
    }

    public new NamespaceSymbol PublicSymbol
    {
        get => Unsafe.As<NamespaceSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }

    public ImmutableArray<NamespaceSymbol> NestedNamespaces => GetDeclaredMembers().NestedNamespaces;
    public ImmutableArray<NamedTypeSymbol> Types => GetDeclaredMembers().NamedTypes;

    public ImmutableArray<TypeAliasSymbol> TypeAliases => GetDeclaredMembers().TypeAliases;
    public ImmutableArray<VariableSymbol> GlobalVariables => GetDeclaredMembers().GlobalVariables;
    public ImmutableArray<FunctionSymbol> Functions
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.ComputeFunctions()); }
    }

    private ImmutableArray<FunctionSymbol> ComputeFunctions()
    {
        var baseFunctions = GetDeclaredMembers().Functions;

        if (!PublicSymbol.IsGlobal)
            return baseFunctions;

        var globalCtor = new SynthesizedGlobalConstructor(DeclaringCompilation, PublicSymbol).PublicSymbol;
        return baseFunctions.Add(globalCtor);
    }

    public override string Name => _mergedDeclaration.Name;

    public override Symbol ContainingSymbol => (Symbol?)ContainingNamespace ?? ContainingAssembly;

    public override NamespaceSymbol? ContainingNamespace { get; }

    public override MemberContainerSymbol? ContainingMemberContainer => ContainingNamespace;

    public override ImmutableArray<Location> Locations => _mergedDeclaration.NameLocations;

    public override AssemblySymbol ContainingAssembly { get; }

    public override ImmutableArray<SyntaxReference> DeclaringSyntaxReferences
    {
        get
        {
            if (!field.IsDefault)
                return field;

            ImmutableInterlocked.InterlockedCompareExchange(
                ref field,
                [.. _mergedDeclaration.Declarations.Select(d => d.SyntaxReference)],
                default
            );
            return field;
        }
    }

    public override bool IsDefinedInSourceTree(ISourceDocument tree, TextSpan? definedWithin)
    {
        if (PublicSymbol.IsGlobal)
            return true;

        foreach (
            var reference in _mergedDeclaration
                .Declarations.AsValueEnumerable()
                .Select(declaration => declaration.SyntaxReference)
                .Where(reference => ReferenceEquals(reference.SyntaxTree, tree))
        )
        {
            if (definedWithin is null)
                return true;

            var syntax = SymbolHelpers.GetNamespaceDeclarationSyntax(reference);
            if (syntax.FullSpan.IntersectsWith(definedWithin.Value))
                return true;
        }

        return false;
    }

    public override void ForceComplete(
        SourceLocation? location,
        Predicate<Symbol>? filter,
        CancellationToken cancellationToken
    )
    {
        if (filter?.Invoke(PublicSymbol) == false)
            return;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var incompletePart = CompletionState.NextIncompletePart;
            switch (incompletePart)
            {
                case CompletionPart.Members:
                    _ = GetNameToMembersMap();
                    break;
                case CompletionPart.MembersCompleted:
                {
                    var allCompleted = true;

                    foreach (var member in GetMembers())
                    {
                        ForceCompleteMemberConditionally(location, filter, member, cancellationToken);
                        allCompleted &= member.IsComplete(CompletionPart.Members);
                    }

                    if (allCompleted)
                    {
                        CompletionState.MarkPartComplete(CompletionPart.MembersCompleted);
                        break;
                    }
                    var allParts =
                        location is null && filter is null
                            ? CompletionPart.NamespaceAll
                            : CompletionPart.NamespaceAll & ~CompletionPart.MembersCompleted;
                    CompletionState.MarkPartComplete(allParts);
                    return;
                }
                case CompletionPart.StartChecks or CompletionPart.FinishChecks:
                    LazyMemberChecks();
                    break;
                case CompletionPart.None:
                    return;
                default:
                    // Any other values are for other kinds of symbols
                    CompletionState.MarkPartComplete(CompletionPart.All & ~CompletionPart.NamespaceAll);
                    break;
            }

            CompletionState.WaitPartComplete(incompletePart, cancellationToken);
        }
    }

    private void LazyMemberChecks()
    {
        if (CompletionState.IsComplete(CompletionPart.FinishChecks))
            return;

        using var scope = _memberChecksLock.EnterScope();
        if (!CompletionState.MarkPartComplete(CompletionPart.StartChecks))
            return;

        using var context = BindingContext.Create();
        try
        {
            foreach (var (name, members) in GetNameToMembersMap())
            {
                ValidateMembers(name, members, context);
            }
            AddDeclarationDiagnostics(context);
        }
        finally
        {
            CompletionState.MarkPartComplete(CompletionPart.FinishChecks);
        }
    }

    public override ImmutableArray<TSymbol> GetMembers<TSymbol>()
    {
        return _memberCache.GetMembers<TSymbol>();
    }

    public override ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
    {
        return _memberCache.GetMembersByName<TSymbol>(name);
    }

    protected override FrozenDictionary<string, ImmutableArray<Symbol>> MakeNameToMembersMap()
    {
        var result = new Dictionary<string, ImmutableArray<Symbol>.Builder>();

        foreach (var symbol in NestedNamespaces)
        {
            result.GetOrAdd(symbol.Name, ImmutableArray.CreateBuilder<Symbol>).Add(symbol);
        }

        foreach (var symbol in Types)
        {
            result.GetOrAdd(symbol.Name, ImmutableArray.CreateBuilder<Symbol>).Add(symbol);
        }

        foreach (var symbol in TypeAliases)
        {
            result.GetOrAdd(symbol.Name, ImmutableArray.CreateBuilder<Symbol>).Add(symbol);
        }

        foreach (var symbol in GlobalVariables)
        {
            result.GetOrAdd(symbol.Name, ImmutableArray.CreateBuilder<Symbol>).Add(symbol);
        }

        foreach (var symbol in Functions)
        {
            result.GetOrAdd(symbol.Name, ImmutableArray.CreateBuilder<Symbol>).Add(symbol);
        }

        return result.ToFrozenDictionary(x => x.Key, x => x.Value.DrainToImmutable());
    }

    private static SyntaxList<DeclarationSyntax> GetSyntaxMembers(SingleNamespaceDeclaration x)
    {
        return x.SyntaxReference.Syntax switch
        {
            CompilationUnitSyntax cu => cu.Members,
            NamespaceDeclarationSyntax ns => ns.Members,
            _ => new SyntaxList<DeclarationSyntax>(),
        };
    }

    private DeclaredMembers GetDeclaredMembers()
    {
        return LazySymbols.LazyCompute(
            ref _declaredMembers,
            this,
            static (@this, context) => @this.CreateDeclaredMembers(context),
            static (@this, context) => @this.AddDeclarationDiagnostics(context)
        );
    }

    private DeclaredMembers CreateDeclaredMembers(BindingContext context)
    {
        var namespaces = ImmutableArray.CreateBuilder<NamespaceSymbol>();
        var namedTypes = ImmutableArray.CreateBuilder<NamedTypeSymbol>();
        foreach (var declaration in _mergedDeclaration.Members)
        {
            switch (declaration)
            {
                case MergedTypeDeclaration type:
                    namedTypes.Add(BuildSymbol(type, context));
                    break;
                case MergedNamespaceDeclaration ns:
                    namespaces.Add(BuildSymbol(ns, context));
                    break;
            }
        }

        var globalVariables = ImmutableArray.CreateBuilder<VariableSymbol>();
        var functions = ImmutableArray.CreateBuilder<FunctionSymbol>();
        var typeAliases = ImmutableArray.CreateBuilder<TypeAliasSymbol>();
        foreach (
            var syntax in _mergedDeclaration
                .Declarations.AsValueEnumerable()
                .SelectMany(x => GetSyntaxMembers(x).AsValueEnumerable())
        )
        {
            switch (syntax)
            {
                case GlobalVariableDeclarationSyntax global:
                    globalVariables.Add(BuildSymbol(global, context));
                    break;
                case FunctionDeclarationSyntax function:
                    functions.Add(BuildSymbol(function, context));
                    break;
                case TypeAliasDeclarationSyntax typeAliasDeclaration:
                    typeAliases.Add(BuildSymbol(typeAliasDeclaration, context));
                    break;
            }
        }

        return new DeclaredMembers
        {
            NestedNamespaces = namespaces.DrainToImmutable(),
            NamedTypes = namedTypes.DrainToImmutable(),
            GlobalVariables = globalVariables.DrainToImmutable(),
            Functions = functions.DrainToImmutable(),
            TypeAliases = typeAliases.DrainToImmutable(),
        };
    }

    private NamespaceSymbol BuildSymbol(MergedNamespaceDeclaration declaration, BindingContext context)
    {
        return new SourceNamespaceSymbol(
            DeclaringCompilation,
            declaration,
            ContainingAssembly,
            context,
            PublicSymbol
        ).PublicSymbol;
    }

    private NamedTypeSymbol BuildSymbol(MergedTypeDeclaration declaration, BindingContext context)
    {
        return new SourceNamedTypeSymbol(DeclaringCompilation, declaration, PublicSymbol, context).PublicSymbol;
    }

    private VariableSymbol BuildSymbol(GlobalVariableDeclarationSyntax variableDeclaration, BindingContext context)
    {
        return new SourceGlobalVariableSymbol(
            DeclaringCompilation,
            PublicSymbol,
            variableDeclaration,
            context
        ).PublicSymbol;
    }

    private FunctionSymbol BuildSymbol(FunctionDeclarationSyntax functionDeclaration, BindingContext context)
    {
        var location = functionDeclaration.Identifier.Location;
        return new SourceFunctionSymbol(
            DeclaringCompilation,
            PublicSymbol,
            FunctionKind.Ordinary,
            location,
            functionDeclaration,
            context
        ).PublicSymbol;
    }

    private TypeAliasSymbol BuildSymbol(TypeAliasDeclarationSyntax typeAliasDeclaration, BindingContext context)
    {
        var location = typeAliasDeclaration.Identifier.Location;
        return new SourceTypeAliasSymbol(
            DeclaringCompilation,
            PublicSymbol,
            typeAliasDeclaration,
            location,
            context
        ).PublicSymbol;
    }

    public NamespaceKind NamespaceKind => NamespaceKind.Assembly;
}
