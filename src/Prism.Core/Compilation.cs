using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Prism.Abi;
using Prism.Binding;
using Prism.Binding.Semantics;
using Prism.Codegen;
using Prism.Configuration;
using Prism.Declarations;
using Prism.Diagnostics;
using Prism.References;
using Prism.Semantic;
using Prism.Symbols;
using Prism.Symbols.Source;
using Prism.Syntax;
using Prism.Text;
using Prism.Utils;
using ZLinq;

namespace Prism;

internal sealed record EntryPoint(FunctionSymbol? Function, ImmutableArray<Diagnostic> Diagnostics)
{
    public static readonly EntryPoint Empty = new(null, []);
}

public class Compilation : IAbiLookup, ISemanticContext
{
    private readonly record struct FunctionBodyDiagnostics(
        SyntaxTree Tree,
        TextSpan? Span,
        ImmutableArray<Diagnostic> Diagnostics
    );

    private readonly CompilationContext _context;
    private readonly SyntaxAndDeclarationManager _syntaxAndDeclarationManager;
    private readonly ReferenceManager _referenceManager;
    private EntryPoint? _entryPoint;
    private ImmutableArray<FunctionBodyDiagnostics> _functionBodyDiagnostics = [];

    private Compilation(
        CompilationContext context,
        string assemblyName,
        CompilationSettings settings,
        SyntaxAndDeclarationManager manager,
        ImmutableArray<MetadataReference> references
    )
    {
        _context = context;
        AssemblyName = assemblyName;
        Settings = settings;
        _syntaxAndDeclarationManager = manager;
        References = references;
        _referenceManager = new ReferenceManager(
            _context.AssemblyLoader,
            _context.ReferenceResolver,
            _context.FileSystem,
            Settings.TargetInfo,
            Settings.AdditionalReferencePaths
        );
    }

    public static Compilation Create(
        CompilationContext context,
        string assemblyName,
        ImmutableArray<SyntaxTree> trees,
        IEnumerable<MetadataReference>? references = null,
        CompilationSettings? settings = null
    )
    {
        if (trees.IsDefaultOrEmpty)
            throw new InvalidOperationException("Cannot create compilation with no syntax trees");

        var validatedReferences = ValidateReferences(references);

        return new Compilation(
            context,
            assemblyName,
            settings ?? CompilationSettings.CurrentPlatform,
            new SyntaxAndDeclarationManager(trees),
            validatedReferences
        );
    }

    public CompilationSettings Settings { get; }

    public PointerWidth PointerWidth => Settings.PointerWidth;

    internal TargetInfo TargetInfo => Settings.TargetInfo;

    public string AssemblyName { get; }

    public AssemblySymbol Assembly
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(
                ref field,
                new SourceAssemblySymbol(this, _referenceManager.ResolveAssemblyReferences(References)),
                null
            );
            return field;
        }
    }

    public NamespaceSymbol GlobalNamespace
    {
        get
        {
            if (field is not null)
                return field;

            var additionalNamespaces = Assembly.GetAllReferencedAssemblies().Select(a => a.GlobalNamespace);

            var mergedNamespace = MergedNamespaceSymbol.Create(
                this,
                null,
                [Assembly.GlobalNamespace, .. additionalNamespaces]
            );
            Interlocked.CompareExchange(ref field, mergedNamespace, null);
            return field;
        }
    }

    public ImmutableArray<MetadataReference> References { get; }

    private static ImmutableArray<MetadataReference> ValidateReferences(IEnumerable<MetadataReference>? references)
    {
        return references is not null ? references.AsValueEnumerable().Distinct().ToImmutableArray() : [];
    }

    public AssemblySymbol GetAssemblySymbol(MetadataReference reference)
    {
        return _referenceManager.GetReferencedAssembly(reference);
    }

    public NamespaceSymbol? GetCompilationNamespace(NamespaceSymbol assemblyNamespace)
    {
        return Cache.GetCompilationNamespace(assemblyNamespace);
    }

    public ImmutableArray<SyntaxTree> SyntaxTrees => _syntaxAndDeclarationManager.State.SyntaxTrees;

    public bool ContainsSyntaxTree(ISourceDocument tree)
    {
        return _syntaxAndDeclarationManager.State.RootNamespaceDeclarations.ContainsKey(tree);
    }

    public SemanticModel GetSemanticModel(SyntaxTree tree)
    {
        return Cache.GetSemanticModel(tree);
    }

    public NamedTypeSymbol GetSpecialType(SpecialType specialType)
    {
        return Assembly.GetSpecialType(specialType);
    }

    internal NamedTypeSymbol? GetWellKnownAttribute(WellKnownAttribute attribute)
    {
        var sourceSymbol = Assembly.GetStdLibWellKnownAttributeType(attribute);
        return IsAttributeAccessible(sourceSymbol) ? sourceSymbol : null;

        bool IsAttributeAccessible([NotNullWhen(true)] NamedTypeSymbol? type)
        {
            return type is not null && AccessCheck.IsSymbolAccessible(type, Assembly);
        }
    }

    public ArrayTypeSymbol CreateArrayTypeSymbol(TypeSymbol elementType, ulong? size = null)
    {
        return CreateArrayTypeSymbol(elementType, new ArraySize(size));
    }

    internal ArrayTypeSymbol CreateArrayTypeSymbol(TypeSymbol elementType, ArraySize size)
    {
        return new ArrayTypeSymbol(elementType, size);
    }

    public ReferenceTypeSymbol CreateReferenceTypeSymbol(TypeSymbol elementType, bool isMutable = false)
    {
        return new ReferenceTypeSymbol(Assembly, elementType, isMutable);
    }

    public NullableTypeSymbol CreateNullableTypeSymbol(TypeSymbol elementType)
    {
        return new NullableTypeSymbol(elementType);
    }

    public NamedTypeSymbol CreateErrorTypeSymbol(Symbol? containingSymbol, string name)
    {
        return Cache.CreateErrorTypeSymbol(containingSymbol, name);
    }

    public NamespaceSymbol CreateErrorNamespaceSymbol(NamespaceSymbol? containingNamespace, string name)
    {
        return Cache.CreateErrorNamespaceSymbol(containingNamespace, name);
    }

    internal VariableSymbol CreateErrorFieldSymbol(NamedTypeSymbol containingType, string name)
    {
        return Cache.CreateErrorFieldSymbol(containingType, name);
    }

    public async Task<EmitResult> EmitAsync(CodeGenOptions options, CancellationToken cancellationToken = default)
    {
        var emitter = _context.MirEmitterFactory.CreateEmitter(this);
        using var context = BindingContext.Create();
        GetAllDiagnostics(CompilationStage.Declare, true, context, null, cancellationToken);
        FunctionCompiler.CompileFunctions(this, emitter, context, null, cancellationToken);

        if (context.HasErrors)
            return new EmitResult(false, context.CollectDiagnostics());

        var module = emitter.BuildModule(cancellationToken);

        using var codeEmitter = _context.EmitterFactory.CreateEmitter(this, options);
        var codeEmitTask = codeEmitter.EmitAsync(module, context, cancellationToken);
        if (!Settings.IsLibrary)
            return await codeEmitTask;

        await GeneratedMembers.WriteMetadataFileAsync(this, options.OutputDirectory, cancellationToken);
        return await codeEmitTask;
    }

    public FunctionSymbol? GetEntryPoint()
    {
        return GetEntryPointAndDiagnostics().Function;
    }

    internal DeclarationTable Declarations => _syntaxAndDeclarationManager.State.Declarations;

    internal MergedNamespaceDeclaration MergedRootDeclaration => Declarations.GetMergedRoot(this);

    internal int CompareSourceLocations(Location x, Location y)
    {
        if (x is not SourceLocation sourceX || y is not SourceLocation sourceY)
        {
            throw new ArgumentException("Arguments must be a SourceLocation");
        }

        return CompareSourceLocations(sourceX, sourceY);
    }

    internal int CompareSourceLocations(SourceLocation x, SourceLocation y)
    {
        var comparison = CompareSyntaxTreeOrdering(x.SyntaxTree, y.SyntaxTree);
        return comparison != 0 ? comparison : x.SourceSpan.Start.CompareTo(y.SourceSpan.Start);
    }

    internal int CompareSourceLocations(SyntaxReference x, SyntaxReference y)
    {
        var comparison = CompareSyntaxTreeOrdering(x.SyntaxTree, y.SyntaxTree);
        return comparison != 0 ? comparison : x.SourceSpan.Start.CompareTo(y.SourceSpan.Start);
    }

    internal int CompareSourceLocations(SyntaxNode x, SyntaxNode y)
    {
        var comparison = CompareSyntaxTreeOrdering(x.SyntaxTree, y.SyntaxTree);
        return comparison != 0 ? comparison : x.Span.Start.CompareTo(y.Span.Start);
    }

    internal int CompareSyntaxTreeOrdering(ISourceDocument x, ISourceDocument y)
    {
        if (ReferenceEquals(x, y))
            return 0;

        Debug.Assert(ContainsSyntaxTree(x));
        Debug.Assert(ContainsSyntaxTree(y));
        return GetSyntaxTreeOrdinal(x).CompareTo(GetSyntaxTreeOrdinal(y));
    }

    internal int GetSyntaxTreeOrdinal(ISourceDocument tree)
    {
        Debug.Assert(ContainsSyntaxTree(tree));
        return _syntaxAndDeclarationManager.State.SyntaxTreeIndices[tree];
    }

    internal BinderFactory GetBinderFactory(SyntaxTree tree)
    {
        return Cache.GetBinderFactory(tree);
    }

    public FunctionAbi GetFunctionAbi(FunctionSymbol function)
    {
        return Cache.GetFunctionAbi(function);
    }

    internal FunctionAbi ClassifyFunctionAbi(FunctionSymbol function)
    {
        var classifier = AbiClassifierFactory.Get(function.AbiKind, TargetInfo);
        return classifier.Classify(function);
    }

    internal ImmutableArray<VariableSymbol> GetGlobalVariables()
    {
        return Cache.GetGlobalVariables();
    }

    internal EntryPoint GetEntryPointAndDiagnostics()
    {
        if (_entryPoint is not null)
            return _entryPoint;

        Interlocked.CompareExchange(ref _entryPoint, ComputeEntryPoint(), null);
        return _entryPoint;
    }

    private EntryPoint ComputeEntryPoint()
    {
        if (!Settings.IsApplication)
            return EntryPoint.Empty;

        using var diagnostics = DiagnosticBag.Create();
        var function = FindEntryPoint(diagnostics);
        return new EntryPoint(function, diagnostics.ToImmutableAndClear());
    }

    private FunctionSymbol? FindEntryPoint(DiagnosticBag diagnostics)
    {
        var globalNamespace = Assembly.GlobalNamespace;

        var candidates = new List<FunctionSymbol>();
        AppendEntryPoints(globalNamespace, candidates, diagnostics);
        if (candidates.Count == 0)
        {
            diagnostics.Add(Diagnostic.NoEntryPointDefined(Location.None));
            return null;
        }

        if (candidates.Count == 1)
            return candidates[0];

        var locations = new List<Location>();
        foreach (var candidate in candidates)
        {
            locations.AddRange(candidate.Locations.AsSpan());
        }

        diagnostics.Add(Diagnostic.AmbiguousEntryPoint(locations[0], locations.Skip(1), [.. candidates]));

        return null;
    }

    private static void AppendEntryPoints(
        NamespaceSymbol ns,
        List<FunctionSymbol> entryPoints,
        DiagnosticBag diagnostics
    )
    {
        foreach (var member in ns.GetMembers())
        {
            switch (member)
            {
                case NamespaceSymbol n:
                    AppendEntryPoints(n, entryPoints, diagnostics);
                    break;
                case FunctionSymbol f:
                    if (IsValidEntryPoint(f, diagnostics))
                        entryPoints.Add(f);
                    break;
            }
        }
    }

    private static bool IsValidEntryPoint(FunctionSymbol function, DiagnosticBag diagnostics)
    {
        if (function.Name != CommonNames.Main)
            return false;

        var declaration = (FunctionDeclarationSyntax)function.DeclaringSyntaxReferences[0].Syntax;

        var returnType = function.ReturnType;
        if (!returnType.IsVoid && returnType.SpecialType != SpecialType.I32)
        {
            diagnostics.Add(
                Diagnostic.InvalidEntryPointReturnType(
                    declaration.ReturnType!.Type.Location,
                    function.ReturnType,
                    function
                )
            );
            return false;
        }

        // TODO: For now we're going to take in no arguments, but eventually we'll allow one with a span of strings.
        if (function.Parameters.IsEmpty)
            return true;

        diagnostics.Add(
            Diagnostic.InvalidEntryPointParameters(declaration.Parameters.Location, function.ParameterTypes, function)
        );
        return false;
    }

    public ImmutableArray<Diagnostic> GetDiagnostics(CancellationToken cancellationToken = default)
    {
        return GetDiagnostics(CompilationStage.Compile, true, null, cancellationToken);
    }

    public ImmutableArray<Diagnostic> GetParseDiagnostics(CancellationToken cancellationToken = default)
    {
        return GetDiagnostics(CompilationStage.Parse, false, null, cancellationToken);
    }

    public ImmutableArray<Diagnostic> GetDeclarationDiagnostics(CancellationToken cancellationToken = default)
    {
        return GetDiagnostics(CompilationStage.Declare, false, null, cancellationToken);
    }

    public ImmutableArray<Diagnostic> GetFunctionBodyDiagnostics(CancellationToken cancellationToken = default)
    {
        return GetDiagnostics(CompilationStage.Compile, false, null, cancellationToken);
    }

    private ImmutableArray<Diagnostic> GetDiagnostics(
        CompilationStage stage,
        bool includeEarlierStages,
        Predicate<Symbol>? symbolFilter,
        CancellationToken cancellationToken
    )
    {
        using var diagnostics = DiagnosticBag.Create();
        GetDiagnostics(stage, includeEarlierStages, diagnostics, symbolFilter, cancellationToken);
        return diagnostics.ToImmutableAndClear();
    }

    private void GetDiagnostics(
        CompilationStage stage,
        bool includeEarlierStages,
        DiagnosticBag diagnostics,
        Predicate<Symbol>? symbolFilter,
        CancellationToken cancellationToken
    )
    {
        using var context = BindingContext.Create();
        GetAllDiagnostics(stage, includeEarlierStages, context, symbolFilter, cancellationToken);
        diagnostics.AddRange(context.AccumulatedDiagnostics);
    }

    private void GetAllDiagnostics(
        CompilationStage stage,
        bool includeEarlierStages,
        BindingContext context,
        Predicate<Symbol>? symbolFilter,
        CancellationToken cancellationToken
    )
    {
        if (stage == CompilationStage.Parse || (stage > CompilationStage.Parse && includeEarlierStages))
        {
            foreach (var syntaxTree in SyntaxTrees)
            {
                cancellationToken.ThrowIfCancellationRequested();
                context.Diagnostics?.AddRange(syntaxTree.GetDiagnostics());
            }
        }

        if (stage == CompilationStage.Declare || (stage > CompilationStage.Declare && includeEarlierStages))
        {
            cancellationToken.ThrowIfCancellationRequested();

            context.Diagnostics?.AddRange(
                GetSourceDeclarationDiagnostics(symbolFilter: symbolFilter, cancellationToken: cancellationToken)
            );
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (stage != CompilationStage.Compile && (stage <= CompilationStage.Compile || !includeEarlierStages))
            return;

        cancellationToken.ThrowIfCancellationRequested();
        GetDiagnosticsForAllFunctionBodies(context, cancellationToken);
    }

    private static IEnumerable<Diagnostic> FilterDiagnosticsByLocation(
        IEnumerable<Diagnostic> diagnostics,
        SyntaxTree syntaxTree,
        TextSpan? filterSpanWithinTree
    )
    {
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.HasIntersectingLocation(syntaxTree, filterSpanWithinTree))
            {
                yield return diagnostic;
            }
        }
    }

    internal ImmutableArray<Diagnostic> GetDiagnosticsForSyntaxTree(
        CompilationStage stage,
        SyntaxTree tree,
        TextSpan? filterSpanWithinTree,
        bool includeEarlierStages,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var diagnosticBag = DiagnosticBag.Create();
        if (stage == CompilationStage.Parse || (stage > CompilationStage.Parse && includeEarlierStages))
        {
            var syntaxDiagnostics = tree.GetDiagnostics();
            syntaxDiagnostics = FilterDiagnosticsByLocation(syntaxDiagnostics, tree, filterSpanWithinTree);
            diagnosticBag.AddRange(syntaxDiagnostics);
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (stage == CompilationStage.Declare || (stage > CompilationStage.Declare && includeEarlierStages))
        {
            var declarationDiagnostics = GetSourceDeclarationDiagnostics(
                tree,
                filterSpanWithinTree,
                FilterDiagnosticsByLocation,
                null,
                cancellationToken
            );
            diagnosticBag.AddRange(declarationDiagnostics);
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (stage == CompilationStage.Compile || (stage > CompilationStage.Compile && includeEarlierStages))
        {
            IEnumerable<Diagnostic> functionBodyDiagnostics = ImmutableCollectionsMarshal.AsArray(
                GetDiagnosticsForFunctionBodiesInTree(tree, filterSpanWithinTree, cancellationToken)
            )!;

            functionBodyDiagnostics = FilterDiagnosticsByLocation(functionBodyDiagnostics, tree, filterSpanWithinTree);
            diagnosticBag.AddRange(functionBodyDiagnostics);
        }

        return diagnosticBag.ToImmutableAndClear();
    }

    private ImmutableArray<Diagnostic> GetSourceDeclarationDiagnostics(
        SyntaxTree? syntaxTree = null,
        TextSpan? filterSpanWithinTree = null,
        Func<IEnumerable<Diagnostic>, SyntaxTree, TextSpan?, IEnumerable<Diagnostic>>? locationFilterOpt = null,
        Predicate<Symbol>? symbolFilter = null,
        CancellationToken cancellationToken = default
    )
    {
        SourceLocation? location = null;
        if (syntaxTree is not null)
        {
            var root = syntaxTree.Root;
            location = filterSpanWithinTree is not null
                ? new SourceLocation(syntaxTree, filterSpanWithinTree.Value)
                : SourceLocation.Create(root);
        }

        Assembly.ForceComplete(location, symbolFilter, cancellationToken);

        var result = DeclarationDiagnostics.AsEnumerable();
        if (locationFilterOpt is null)
            return [.. result];

        Debug.Assert(syntaxTree is not null);
        result = locationFilterOpt(result, syntaxTree, filterSpanWithinTree);

        return [.. result];
    }

    private ImmutableArray<Diagnostic> GetDiagnosticsForFunctionBodiesInTree(
        SyntaxTree tree,
        TextSpan? span,
        CancellationToken cancellationToken
    )
    {
        const int maxCached = 10;

        Debug.Assert(ContainsSyntaxTree(tree));

        var cachedDiagnostics = _functionBodyDiagnostics;
        foreach (var (targetTree, targetSpan, diagnostics) in cachedDiagnostics)
        {
            if (targetTree == tree && targetSpan == span)
                return diagnostics;
        }

        using var bindingContext = BindingContext.Create(withDiagnostics: true, withDependencies: false);

        FunctionCompiler.CompileFunctions(
            this,
            null,
            bindingContext,
            s => IsDefinedOrImplementedInSourceTree(s, tree, span),
            cancellationToken
        );

        var result = bindingContext.CollectDiagnostics();

        UpdateCachedDiagnostics();

        return result;

        void UpdateCachedDiagnostics()
        {
            var needsUpdate = true;
            while (needsUpdate)
            {
                cachedDiagnostics = _functionBodyDiagnostics;
                foreach (var (targetTree, targetSpan, diagnostics) in cachedDiagnostics)
                {
                    if (targetTree != tree || targetSpan != span)
                        continue;
                    Debug.Assert(diagnostics.SequenceEqual(result));
                    return;
                }

                var newDiagnostics = cachedDiagnostics;
                if (newDiagnostics.Length >= maxCached)
                {
                    const int halfSize = maxCached / 2;
                    newDiagnostics = newDiagnostics[^halfSize..];
                }

                newDiagnostics = newDiagnostics.Add(new FunctionBodyDiagnostics(tree, span, result));

                var originalDiagnostics = ImmutableInterlocked.InterlockedCompareExchange(
                    ref _functionBodyDiagnostics,
                    newDiagnostics,
                    cachedDiagnostics
                );

                needsUpdate = originalDiagnostics != cachedDiagnostics;
            }
        }
    }

    private static bool IsDefinedOrImplementedInSourceTree(Symbol symbol, SyntaxTree tree, TextSpan? span)
    {
        if (symbol.IsDefinedInSourceTree(tree, span))
            return true;

        return symbol is FunctionSymbol { IsImplicitlyDeclared: true, Kind: FunctionKind.Constructor }
            && IsDefinedOrImplementedInSourceTree(symbol.ContainingType.RequireNonNull(), tree, span);
    }

    private void GetDiagnosticsForAllFunctionBodies(BindingContext context, CancellationToken cancellationToken)
    {
        FunctionCompiler.CompileFunctions(this, null, context, null, cancellationToken);
    }

    internal DiagnosticBag DeclarationDiagnostics { get; } = [];

    private CompilationCache Cache
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, new CompilationCache(this), null);
            return field;
        }
    }
}
