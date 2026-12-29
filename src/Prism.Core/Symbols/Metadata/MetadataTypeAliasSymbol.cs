using System.Collections.Immutable;
using Prism.Utils;
using TypeAlias = Prism.Metadata.Symbols.TypeAlias;

namespace Prism.Symbols.Metadata;

internal sealed class MetadataTypeAliasSymbol : TypeAliasSymbol
{
    private readonly TypeAlias _definition;
    private readonly MetadataAssemblySymbol _containingAssembly;

    public MetadataTypeAliasSymbol(TypeAlias definition, MetadataAssemblySymbol containingAssembly)
    {
        _definition = definition;
        _containingAssembly = containingAssembly;
    }

    public override ImmutableArray<Location> Locations => _containingAssembly.Locations;

    public override string Name => _definition.Name;

    public override Symbol ContainingSymbol => ContainingMemberContainer;

    public override MemberContainerSymbol ContainingMemberContainer
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(
                ref field,
                _containingAssembly.GetOrAddMemberContainer(_definition.Parent),
                null
            );
            return field;
        }
    }

    public override AssemblySymbol ContainingAssembly => _containingAssembly;

    public override TypeSymbol AliasedType
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this._containingAssembly.GetReferencedType(@this._definition.AliasedType)
            );
        }
    }

    public override Accessibility DeclaredAccessibility => _definition.Accessibility;
    public override bool IsFileLocal => _definition.IsFileLocal;
}
