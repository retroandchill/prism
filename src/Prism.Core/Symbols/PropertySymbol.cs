using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Cysharp.Text;
using Prism.Semantic;
using Prism.Utils;

namespace Prism.Symbols;

public abstract class PropertySymbol : ValueSymbol
{
    public abstract bool IsStatic { get; }

    public abstract bool IsReadOnly { get; }

    [MemberNotNullWhen(true, nameof(SetMethod))]
    public abstract bool IsWriteOnly { get; }

    [MemberNotNullWhen(true, nameof(BackingField))]
    public bool HasBackingField => BackingField is not null;

    public abstract bool IsIndexer { get; }

    public abstract bool HasInitializer { get; }

    public abstract ImmutableArray<ParameterSymbol> Parameters { get; }

    internal ImmutableArray<TypeSymbol> ParameterTypes
    {
        get
        {
            if (!field.IsDefault)
                return field;

            ImmutableInterlocked.InterlockedInitialize(ref field, [.. Parameters.Select(p => p.Type)]);
            return field;
        }
    }

    public new PropertySymbol OriginalDefinition => GetOriginalDefinition();

    protected override PropertySymbol GetOriginalDefinition() => this;

    public abstract ImmutableArray<FunctionSymbol> GetMethods { get; }

    public abstract FunctionSymbol? SetMethod { get; }

    public abstract VariableSymbol? BackingField { get; }

    internal PropertyWellKnownAttributeData WellKnownAttributeData =>
        LazyComputation.LazyCompute(ref field, this, WellKnownAttributeDataBuilder.BuildPropertyWellKnownAttributeData);

    internal IntrinsicProperty IntrinsicProperty => WellKnownAttributeData.IntrinsicKind;

    internal bool IsIntrinsic => IntrinsicProperty != IntrinsicProperty.None;

    public override void WriteDisplayString(ref Utf16ValueStringBuilder builder)
    {
        if (
            ContainingSymbol
            is not null
                and not AssemblySymbol
                and not FunctionSymbol
                and NamespaceSymbol { IsGlobal: false }
        )
        {
            ContainingSymbol.WriteDisplayString(ref builder);
            builder.Append("::");
        }

        builder.Append(Name);
        builder.Append(": ");
        Type.WriteDisplayString(ref builder);
    }
}
