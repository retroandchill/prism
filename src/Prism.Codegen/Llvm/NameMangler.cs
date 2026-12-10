// @file NameMangler.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Cysharp.Text;
using Prism.Compiler.Symbols;
using Prism.Constants;
using Prism.Semantic.Symbols;

namespace Prism.Codegen.Llvm;

public static class NameMangler
{
    public static string Mangle(this VariableSymbol variable)
    {
        var builder = ZString.CreateStringBuilder();

        try
        {
            if (variable.ContainingAssembly is { Name: var assemblyName })
            {
                builder.Append(assemblyName);
            }

            builder.Append("_V_");
            MangleContainerPath(variable, ref builder);
            MangleName(variable.MetadataName, ref builder);
            return builder.ToString();
        }
        finally
        {
            builder.Dispose();
        }
    }

    public static string Mangle(this FunctionSymbol function)
    {
        if (function.AbiKind == AbiKind.C)
        {
            var name = function.LinkageName;
            return string.IsNullOrWhiteSpace(name) ? function.Name : name;
        }

        var builder = ZString.CreateStringBuilder();
        try
        {
            if (function.ContainingAssembly is { Name: var assemblyName })
            {
                builder.Append(assemblyName);
            }
            builder.Append("_F_");
            MangleContainerPath(function, ref builder);
            MangleName(function.MetadataName, ref builder);
            if (!function.GenericArguments.IsEmpty)
            {
                builder.Append("_T_");
                foreach (var arg in function.GenericArguments)
                {
                    MangleGenericArg(arg, ref builder);
                    builder.Append('_');
                }
            }
            builder.Append("E_");
            foreach (var param in function.Parameters)
            {
                MangleType(param.Type, ref builder);
                builder.Append('_');
            }
            builder.Append("R_");
            MangleType(function.ReturnType, ref builder);

            switch (function.ReceiverQualifier)
            {
                case ReceiverQualifier.None:
                    break;
                case ReceiverQualifier.Value:
                    builder.Append("__byval");
                    break;
                case ReceiverQualifier.Reference:
                    builder.Append("__byref");
                    break;
                case ReceiverQualifier.MutableReference:
                    builder.Append("__byref_mut");
                    break;
                default:
                    throw new InvalidOperationException("Invalid receiver qualifier");
            }

            return builder.ToString();
        }
        finally
        {
            builder.Dispose();
        }
    }

    private static void MangleGenericArg(GenericArgument argument, ref Utf16ValueStringBuilder builder)
    {
        switch (argument)
        {
            case TypeSymbol t:
                MangleType(t, ref builder);
                break;
            case ConstantValue value:
                builder.Append(value);
                break;
            case IUnevaluatedExpression:
                throw new InvalidOperationException("Generic arguments must be either types or constant values.");
        }
    }

    private static void MangleType(TypeSymbol type, ref Utf16ValueStringBuilder builder)
    {
        // We want to ensure stable symbol names in the ABI regardless of how a type is aliased.
        type = type.UnwrapTypeAlias();
        switch (type)
        {
            case ArrayTypeSymbol arrayType:
                MangleType(arrayType.ElementType, ref builder);
                if (arrayType.IsDynamicallySized)
                {
                    builder.Append("__slice");
                }
                else
                {
                    builder.Append("__arr_");
                    builder.Append(arrayType.Size.Value);
                }

                return;
            case ReferenceTypeSymbol referenceType:
                MangleType(referenceType.ReferencedType, ref builder);
                if (referenceType.IsMutable)
                {
                    builder.Append("__mut");
                }
                builder.Append("__ref");

                return;
            case NullableTypeSymbol nullableType:
                MangleType(nullableType.ElementType, ref builder);
                builder.Append("__nullable");
                return;
        }

        switch (type.SpecialType)
        {
            case SpecialType.Void:
                builder.Append('V');
                break;
            case SpecialType.Bool:
                builder.Append('B');
                break;
            case SpecialType.I8:
                builder.Append("I8");
                break;
            case SpecialType.I16:
                builder.Append("I16");
                break;
            case SpecialType.I32:
                builder.Append("I32");
                break;
            case SpecialType.I64:
                builder.Append("I64");
                break;
            case SpecialType.I128:
                builder.Append("I128");
                break;
            case SpecialType.ISize:
                builder.Append("IZ");
                break;
            case SpecialType.U8:
                builder.Append("U8");
                break;
            case SpecialType.U16:
                builder.Append("U16");
                break;
            case SpecialType.U32:
                builder.Append("U32");
                break;
            case SpecialType.U64:
                builder.Append("U64");
                break;
            case SpecialType.U128:
                builder.Append("U128");
                break;
            case SpecialType.USize:
                builder.Append("UZ");
                break;
            case SpecialType.F32:
                builder.Append("F32");
                break;
            case SpecialType.F64:
                builder.Append("F64");
                break;
            case SpecialType.Char:
                builder.Append('C');
                break;
            case SpecialType.Char16:
                builder.Append("C16");
                break;
            case SpecialType.Rune:
                builder.Append('R');
                break;
            case SpecialType.Str:
                builder.Append('S');
                break;
            default:
                MangleContainerPath(type, ref builder);
                MangleName(type.MetadataName, ref builder);
                break;
        }
    }

    private static void MangleContainerPath(Symbol symbol, ref Utf16ValueStringBuilder builder)
    {
        builder.Append('N');
        var names = new List<string>();
        var current = symbol.ContainingSymbol;
        while (current is not null and not AssemblySymbol and not NamespaceSymbol { IsGlobal: true })
        {
            names.Add(current.MetadataName);
            current = current.ContainingSymbol;
        }

        names.Reverse();
        foreach (var n in names)
        {
            MangleName(n, ref builder);
        }
    }

    private static void MangleName(string name, ref Utf16ValueStringBuilder builder)
    {
        builder.Append(name.Length);
        builder.Append(name);
    }
}
