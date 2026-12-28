using Prism.Configuration;
using Prism.Metadata;
using Prism.Metadata.Builders;
using Prism.Semantic;
using Prism.Symbols;
using IntegerConstant = Prism.Semantic.Constants.IntegerConstant;

namespace Prism.Tests.Helpers;

public sealed class TestAssemblyLoader : IAssemblyLoader
{
    private static readonly AssemblyDefinition StandardLibraryStub = CreateStandardLibraryStub();

    public AssemblyDefinition? LoadAssembly(string filePath, CancellationToken cancellationToken = default)
    {
        return filePath == "prism-std" ? StandardLibraryStub : null;
    }

    private static AssemblyDefinition CreateStandardLibraryStub()
    {
        var builder = new AssemblyDefinitionBuilder(new AssemblyIdentity("prism-std"), TargetInfo.CurrentPlatform);

        var stdNamespace = builder.GlobalNamespace.AddNestedNamespace("std");
        foreach (var type in SpecialTypes.GetValues())
        {
            if (type == SpecialType.None)
                continue;

            AddSpecialType(stdNamespace, type, builder.TargetInfo.PointerWidth);
        }
        return builder.Build();
    }

    private static void AddSpecialType(
        NamespaceDefinitionBuilder stdNamespace,
        SpecialType specialType,
        PointerWidth pointerWidth
    )
    {
        var type = stdNamespace.AddType(specialType.BuiltInTypeName);
        type.SpecialType = specialType;
        switch (specialType)
        {
            case SpecialType.None:
                break;
            case SpecialType.Void:
                break;
            case SpecialType.Bool:
                break;
            case SpecialType.I8:
            case SpecialType.I16:
            case SpecialType.I32:
            case SpecialType.I64:
            case SpecialType.I128:
            case SpecialType.ISize:
            case SpecialType.U8:
            case SpecialType.U16:
            case SpecialType.U32:
            case SpecialType.U64:
            case SpecialType.U128:
            case SpecialType.USize:
            {
                var integerKind = specialType.ToIntegerKind(pointerWidth);
                var min = type.AddVariable("MIN_VALUE", type);
                min.ConstantValue = IntegerConstant.Min(integerKind);
                var max = type.AddVariable("MAX_VALUE", type);
                max.ConstantValue = IntegerConstant.Max(integerKind);
                break;
            }
            case SpecialType.F32:
                break;
            case SpecialType.F64:
                break;
            case SpecialType.Char:
                break;
            case SpecialType.Char16:
                break;
            case SpecialType.Rune:
                break;
            case SpecialType.Str:
                break;
            case SpecialType.Ordering:
                type.Kind = NamedTypeKind.Enum;
                type.BaseType = stdNamespace.Types.Single(t => t.SpecialType == SpecialType.I8);
                type.AddEnumOrdinal("Less", GetI8Bits(-1));
                type.AddEnumOrdinal("Equal", GetI8Bits(0));
                type.AddEnumOrdinal("Greater", GetI8Bits(1));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(specialType), specialType, null);
        }

        static ulong GetI8Bits(sbyte value)
        {
            return unchecked((byte)value);
        }
    }
}
