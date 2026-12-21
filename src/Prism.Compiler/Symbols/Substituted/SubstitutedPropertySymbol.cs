// @file SubstitutedPropertySymbol.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Prism.Compiler.Symbols.Wrapped;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Utils;
using ZLinq;

namespace Prism.Compiler.Symbols.Substituted;

internal sealed class SubstitutedPropertySymbol(
    NamedTypeSymbol containingType,
    PropertySymbol originalDefinition,
    ISpecializationContext specializationContext
) : WrappedPropertySymbol(originalDefinition)
{
    public SubstitutionMap SubstitutionMap { get; } = containingType.SubstitutionMap.RequireNonNull();
    private PublicationOnlyValue<FunctionSymbol?> _setter;
    private PublicationOnlyValue<VariableSymbol?> _backingField;
    private readonly ISpecializationContext _specializationContext = specializationContext;

    public override Symbol ContainingSymbol => ContainingType;
    public override MemberContainerSymbol ContainingMemberContainer => ContainingType;
    public override NamedTypeSymbol ContainingType { get; } = containingType;

    public override TypeSymbol Type
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, this, static @this =>
                @this.SubstitutionMap.SubstituteType(@this.OriginalDefinition.Type, @this._specializationContext)
            );
        }
    }

    public override ImmutableArray<ParameterSymbol> Parameters
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.SubstituteParameters()); }
    }

    private ImmutableArray<ParameterSymbol> SubstituteParameters()
    {
        var originalParameters = UnderlyingSymbol.Parameters;
        if (originalParameters.IsEmpty)
            return [];

        var newParameters = new ParameterSymbol[originalParameters.Length];
        foreach (var (i, param) in originalParameters.AsValueEnumerable().Index())
        {
            newParameters[i] = param.Substitute(PublicSymbol, _specializationContext);
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(newParameters);
    }

    public override ImmutableArray<FunctionSymbol> GetMethods
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => @this.SubstituteGetters()); }
    }

    private ImmutableArray<FunctionSymbol> SubstituteGetters()
    {
        return [.. UnderlyingSymbol.GetMethods.Select(x => x.Substitute(ContainingType, _specializationContext))];
    }

    public override FunctionSymbol? SetMethod
    {
        get
        {
            return _setter.GetOrInitialize(this, static @this =>
                @this.UnderlyingSymbol.SetMethod?.Substitute(@this.ContainingType, @this._specializationContext)
            );
        }
    }

    public override VariableSymbol? BackingField
    {
        get
        {
            return _backingField.GetOrInitialize(this, static @this =>
                @this.UnderlyingSymbol.BackingField?.Substitute(@this.ContainingType, @this._specializationContext)
            );
        }
    }

    protected override PropertySymbol GetOriginalDefinition() => UnderlyingSymbol;
}
