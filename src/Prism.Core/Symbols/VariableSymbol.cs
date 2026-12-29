// @file VariableSymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cysharp.Text;
using Prism.BoundTree;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;

namespace Prism.Symbols;

public abstract class VariableSymbol : ValueSymbol
{
    public virtual FunctionSymbol? ContainingFunction => null;

    public abstract VariableKind Kind { get; }

    public bool IsStaticStorage => Kind is VariableKind.Global or VariableKind.Class;

    public bool IsInstance => Kind is VariableKind.Instance;

    public bool IsLocal => Kind == VariableKind.Local;

    public abstract bool HasInitializer { get; }

    [MemberNotNullWhen(true, nameof(ConstantValue))]
    public bool IsConst => ConstantValue is not null;

    public abstract ConstantValue? ConstantValue { get; }

    public virtual Symbol? AssociatedSymbol => null;

    public new VariableSymbol OriginalDefinition => GetOriginalDefinition();

    protected override VariableSymbol GetOriginalDefinition() => this;

    internal virtual BoundVariableInitializer GetBoundInitializer(CancellationToken cancellationToken = default)
    {
        return new BoundVariableInitializer(this, null, []);
    }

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
