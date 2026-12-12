using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Cysharp.Text;
using Prism.Semantic.Symbols.Data;

namespace Prism.Semantic.Symbols;

public sealed class PropertySymbol : ValueSymbol
{
    internal PropertySymbol(IPropertySymbolData data)
        : base(data) { }

    internal new IPropertySymbolData Data => Unsafe.As<IPropertySymbolData>(base.Data);

    public bool IsStatic => Data.IsStatic;

    public bool IsReadOnly => Data.IsReadOnly;

    [MemberNotNullWhen(true, nameof(SetMethod))]
    public bool IsWriteOnly => Data.IsWriteOnly;

    [MemberNotNullWhen(true, nameof(BackingField))]
    public bool HasBackingField => BackingField is not null;

    public bool IsIndexer => Data.IsIndexer;

    public bool HasInitializer => Data.HasInitializer;

    public ImmutableArray<ParameterSymbol> Parameters => Data.Parameters;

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

    public ImmutableArray<FunctionSymbol> GetMethods => Data.GetMethods;

    public FunctionSymbol? SetMethod => Data.SetMethod;

    public VariableSymbol? BackingField => Data.BackingField;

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
