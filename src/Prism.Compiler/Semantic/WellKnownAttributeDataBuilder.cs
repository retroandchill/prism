// @file WellKnownAttributeDataBuilder.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Prism.Symbols;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;
using IntegerConstant = Prism.Semantic.Constants.IntegerConstant;

namespace Prism.Semantic;

internal static class WellKnownAttributeDataBuilder
{
    public static WellKnownAttribute GetWellKnownAttributeKind(NamedTypeSymbol type)
    {
        if (!type.IsAttribute)
            return WellKnownAttribute.None;

        return type.Name switch
        {
            CommonNames.CLinkage when ValidateCLinkage() => WellKnownAttribute.CLinkage,
            CommonNames.Intrinsic when ValidateIntrinsic() => WellKnownAttribute.Intrinsic,
            CommonNames.Inline when ValidateInline() => WellKnownAttribute.Inline,
            _ => WellKnownAttribute.None,
        };

        bool ValidateCLinkage()
        {
            return type.AttributeParameters
                    is [{ Type: ReferenceTypeSymbol { ReferencedType.SpecialType: SpecialType.Str, IsMutable: false } }]
                && ValidateNamespaceChain(type, CommonNames.Std, CommonNames.Native);
        }

        bool ValidateIntrinsic()
        {
            return type.AttributeParameters.IsEmpty && ValidateNamespaceChain(type, CommonNames.Std);
        }

        bool ValidateInline()
        {
            return ValidateEnum(type, "Inlining", SpecialType.U8, CommonNames.Std);
        }
    }

    private static bool ValidateNamespaceChain(NamedTypeSymbol type, params ReadOnlySpan<string> namespaces)
    {
        if (type.ContainingType is not null)
            return false;

        var currentNamespace = type.ContainingNamespace;
        Debug.Assert(currentNamespace is not null);
        var currentIndex = namespaces.Length - 1;
        while (!currentNamespace.IsGlobal)
        {
            if (currentNamespace.Name != namespaces[currentIndex])
                return false;

            if (currentIndex < 0)
                return false;

            currentIndex--;
            currentNamespace = currentNamespace.ContainingNamespace;
            Debug.Assert(currentNamespace is not null);
        }

        return true;
    }

    private static bool ValidateEnum(
        NamedTypeSymbol type,
        string name,
        SpecialType underlyingType,
        params ReadOnlySpan<string> namespaces
    )
    {
        return type.Name == name
            && type.IsEnum
            && type.EnumUnderlyingType.SpecialType == underlyingType
            && ValidateNamespaceChain(type, namespaces);
    }

    public static FunctionWellKnownAttributeData BuildFunctionWellKnownAttributeData(FunctionSymbol function)
    {
        Inlining? inlineMode = null;
        var intrinsicKind = IntrinsicFunction.None;
        string? linkageName = null;
        var linkage = AbiKind.Internal;

        foreach (var attribute in function.GetAttributes())
        {
            var attributeType = (NamedTypeSymbol)attribute.Attribute.UnwrapTypeAlias();
            switch (attributeType.WellKnownAttribute)
            {
                case WellKnownAttribute.None:
                    // Normal attribute, keep going
                    break;
                case WellKnownAttribute.CLinkage:
                {
                    linkage = AbiKind.C;
                    linkageName = (string)attribute.Arguments[0].Value;
                    break;
                }
                case WellKnownAttribute.Intrinsic:
                    intrinsicKind = GetIntrinsicKind(function);
                    break;
                case WellKnownAttribute.Inline:
                    inlineMode = GetInlining(attribute.Arguments[0].Value);
                    break;
                default:
                    throw new InvalidOperationException("Invalid well known attribute kind");
            }
        }

        return new FunctionWellKnownAttributeData
        {
            Abi = linkage,
            LinkageName = linkageName,
            Inlining = inlineMode,
            IntrinsicKind = intrinsicKind,
        };
    }

    private static IntrinsicFunction GetIntrinsicKind(FunctionSymbol function)
    {
        // This is a naive implementation, but it should work for now.
        return function switch
        {
            {
                Name: "get_data",
                Parameters: [not null],
                ContainingNamespace:
                { Name: "memory", ContainingNamespace: { Name: "std", ContainingNamespace.IsGlobal: true } }
            } => IntrinsicFunction.GetSliceData,
            _ => throw new InvalidOperationException("Unknown intrinsic function"),
        };
    }

    private static Inlining GetInlining(in ConstantValue inlineMode)
    {
        var integerConstant = (IntegerConstant)inlineMode;
        var asByte = integerConstant.GetAs<byte>();
        var inlining = (Inlining)asByte;
        return Enum.IsDefined(inlining) ? inlining : throw new InvalidOperationException("Invalid inline mode");
    }

    public static PropertyWellKnownAttributeData BuildPropertyWellKnownAttributeData(PropertySymbol property)
    {
        var intrinsicKind = IntrinsicProperty.None;

        foreach (var attribute in property.GetAttributes())
        {
            var attributeType = (NamedTypeSymbol)attribute.Attribute.UnwrapTypeAlias();
            switch (attributeType.WellKnownAttribute)
            {
                case WellKnownAttribute.None:
                    // Normal attribute, keep going
                    break;
                case WellKnownAttribute.CLinkage:
                case WellKnownAttribute.Inline:
                    // Irrelevant to properties
                    break;
                case WellKnownAttribute.Intrinsic:
                    intrinsicKind = GetIntrinsicKind(property);
                    break;
                default:
                    throw new InvalidOperationException("Invalid well known attribute kind");
            }
        }

        return new PropertyWellKnownAttributeData { IntrinsicKind = intrinsicKind };
    }

    private static IntrinsicProperty GetIntrinsicKind(PropertySymbol function)
    {
        // This is a naive implementation, but it should work for now.
        return function switch
        {
            { Name: "length", Parameters: [], ContainingType.SpecialType: SpecialType.Str } =>
                IntrinsicProperty.SliceLength,
            _ => throw new InvalidOperationException("Unknown intrinsic function"),
        };
    }
}
