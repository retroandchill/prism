using System.Collections.Immutable;
using Prism.Syntax;
using Prism.Text;
using TargetInfo = Prism.Configuration.TargetInfo;

namespace Prism.Symbols.Source;

internal sealed class SourceAssemblySymbol : AssemblySymbol
{
    private SymbolCompletionState _completionState;
    private readonly DeclaredSymbolLocator _declaredSymbolLocator;

    public SourceAssemblySymbol(Compilation compilation, AssemblyReferences? references = null)
    {
        DeclaringCompilation = compilation;
        References = references ?? AssemblyReferences.Empty;
        _declaredSymbolLocator = new DeclaredSymbolLocator(this);

        if (compilation.Settings.BuildingCoreLibrary)
        {
            StandardLibrary = this;
        }
        else
        {
            StandardLibrary = References
                .UnifiedAssemblies.Select(a => a.TargetAssembly)
                .FirstOrDefault(a => a.Name == CommonNames.StdLib)
                ?? new MissingAssemblySymbol(new AssemblyIdentity(CommonNames.StdLib), TargetInfo);
        }
    }

    internal override Compilation DeclaringCompilation { get; }

    public override ImmutableArray<Location> Locations
    {
        get
        {
            if (!field.IsDefault)
                return field;

            ImmutableInterlocked.InterlockedCompareExchange(
                ref field,
                [.. DeclaringCompilation.MergedRootDeclaration.Declarations.Select(Location (d) => d.Location)],
                default
            );
            return field;
        }
    }

    public override AssemblySymbol? ContainingAssembly => null;

    public override Symbol? ContainingSymbol => null;
    public override ImmutableArray<SyntaxReference> DeclaringSyntaxReferences => [];

    public override bool IsDefinedInSourceTree(ISourceDocument tree, TextSpan? definedWithin)
    {
        return false;
    }

    public override AssemblyIdentity Identity
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, new AssemblyIdentity(DeclaringCompilation.AssemblyName), null);
            return field;
        }
    }

    public override TargetInfo TargetInfo => DeclaringCompilation.TargetInfo;
    internal override AssemblySymbol StandardLibrary { get; }
    private protected override AssemblyReferences References { get; }

    public override NamespaceSymbol GlobalNamespace
    {
        get
        {
            return LazySymbols.LazyCompute(
                ref field,
                this,
                static (@this, context) =>
                    new SourceNamespaceSymbol(
                        @this.DeclaringCompilation,
                        @this.DeclaringCompilation.MergedRootDeclaration,
                        @this,
                        context
                    ),
                static (@this, context) =>
                {
                    @this.AddDeclarationDiagnostics(context);
                }
            );
        }
    }

    protected override NamedTypeSymbol GetDeclaredSpecialType(SpecialType specialType)
    {
        return _declaredSymbolLocator.GetDeclaredSpecialType(specialType);
    }

    internal override NamedTypeSymbol? GetDeclaredWellKnownAttributeType(WellKnownAttribute attribute)
    {
        return _declaredSymbolLocator.GetWellKnownAttribute(attribute);
    }

    public override string Name => Identity.Name;

    private protected override bool IsCompletable => true;

    internal override void ForceComplete(
        SourceLocation? location,
        Predicate<Symbol>? filter,
        CancellationToken cancellationToken
    )
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var incompletePart = _completionState.NextIncompletePart;
            switch (incompletePart)
            {
                case CompletionPart.Members:
                    GlobalNamespace.ForceComplete(location, filter, cancellationToken);
                    if (!IsComplete(CompletionPart.Members))
                    {
                        _completionState.MarkPartComplete(CompletionPart.Members);
                    }
                    break;
                case CompletionPart.None:
                    return;
                default:
                    // Any other values are for other kinds of symbols
                    _completionState.MarkPartComplete(CompletionPart.All & ~CompletionPart.AssemblyAll);
                    break;
            }

            _completionState.WaitPartComplete(incompletePart, cancellationToken);
        }
    }

    internal override bool IsComplete(CompletionPart part)
    {
        return _completionState.IsComplete(part);
    }
}
