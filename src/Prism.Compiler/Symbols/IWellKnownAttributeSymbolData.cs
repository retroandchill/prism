// @file IWellKnownAttributeSymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Compiler.Semantic;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;

namespace Prism.Compiler.Symbols;

internal interface IWellKnownAttributeSymbolData : INamedTypeSymbolData
{
    WellKnownAttribute WellKnownAttribute { get; }
}

internal static class WellKnownAttributeSymbolExtensions
{
    extension(NamedTypeSymbol type)
    {
        public WellKnownAttribute WellKnownAttribute =>
            type.Data is IWellKnownAttributeSymbolData data ? data.WellKnownAttribute : WellKnownAttribute.None;
    }

    extension(FunctionSymbol function)
    {
        public IntrinsicFunction IntrinsicFunction =>
            function.Data is IAttributeHolderSymbolData<FunctionWellKnownAttributeData> data
                ? data.WellKnownAttributeData.IntrinsicKind
                : IntrinsicFunction.None;

        public bool IsIntrinsic => function.IntrinsicFunction != IntrinsicFunction.None;

        public Inlining? InliningMode =>
            function.Data is IAttributeHolderSymbolData<FunctionWellKnownAttributeData> data
                ? data.WellKnownAttributeData.Inlining
                : null;

        public string? LinkageName =>
            function.Data is IAttributeHolderSymbolData<FunctionWellKnownAttributeData> data
                ? data.WellKnownAttributeData.LinkageName
                : null;
    }

    extension(PropertySymbol property)
    {
        public IntrinsicProperty IntrinsicProperty =>
            property.Data is IAttributeHolderSymbolData<PropertyWellKnownAttributeData> data
                ? data.WellKnownAttributeData.IntrinsicKind
                : IntrinsicProperty.None;

        public bool IsIntrinsic => property.IntrinsicProperty != IntrinsicProperty.None;
    }
}
