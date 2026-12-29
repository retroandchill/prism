using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Prism.Symbols.Synthesized;

internal sealed class SynthesizedEnumUnderlyingType(Compilation declaringCompilation, NamedTypeSymbol containingType)
    : TypeAliasSymbol
{
    internal override Compilation DeclaringCompilation { get; } = declaringCompilation;

    public override string Name => "UnderlyingType";
    public override Symbol ContainingSymbol => ContainingType;

    public override MemberContainerSymbol ContainingMemberContainer => ContainingType;
    public override NamedTypeSymbol ContainingType { get; } = containingType;

    public override TypeSymbol AliasedType
    {
        get
        {
            var underlyingType = ContainingType.EnumUnderlyingType;
            Debug.Assert(underlyingType is not null);
            return underlyingType;
        }
    }
}
