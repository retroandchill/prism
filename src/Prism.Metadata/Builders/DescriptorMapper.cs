// @file TypeMapper.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Metadata.BoundTree.Builders;
using Prism.Metadata.Symbols;
using Riok.Mapperly.Abstractions;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.Builders;

[Mapper(UseReferenceHandling = true)]
internal static partial class DescriptorMapper
{
    [MapDerivedType<ArrayTypeBuilder, ArrayTypeSpecification>]
    [MapDerivedType<ReferenceTypeBuilder, ReferenceTypeSpecification>]
    [MapDerivedType<NullableTypeBuilder, NullableTypeSpecification>]
    public static partial TypeSpecification ToDefinition(
        TypeSpecBuilder builder,
        [ReferenceHandler] IReferenceHandler handler
    );

    private static partial ArrayTypeSpecification ToDefinition(
        this ArrayTypeBuilder builder,
        [ReferenceHandler] IReferenceHandler handler
    );

    private static ArraySizeSpec ToDefinition(
        this ArraySizeSpecBuilder builder,
        [ReferenceHandler] IReferenceHandler handler
    )
    {
        return builder switch
        {
            null => default,
            ulong resolved => resolved,
            ConstantParameterDefinitionBuilder param => param.ToDefinition(handler),
            MetadataExpressionBuilder expr => MetadataBuilderMapper.Map(expr, handler),
        };
    }

    private static partial ReferenceTypeSpecification ToDefinition(
        this ReferenceTypeBuilder builder,
        [ReferenceHandler] IReferenceHandler handler
    );

    private static partial NullableTypeSpecification ToDefinition(
        this NullableTypeBuilder builder,
        [ReferenceHandler] IReferenceHandler handler
    );

    public static TypeDescriptor ToDefinition(
        this TypeDescriptorBuilder builder,
        [ReferenceHandler] IReferenceHandler handler
    )
    {
        return builder switch
        {
            TypeDefinitionBuilder b => b.ToDefinition(handler),
            TypeReference r => r,
            NullableTypeBuilder b => b.ToDefinition(handler),
            ReferenceTypeBuilder b => b.ToDefinition(handler),
            ArrayTypeBuilder b => b.ToDefinition(handler),
            TypeAliasBuilder b => b.ToDefinition(handler),
            TypeParameterDefinitionBuilder b => b.ToDefinition(handler),
        };
    }

    public static VariableDescriptor ToDefinition(
        this VariableDescriptorBuilder builder,
        [ReferenceHandler] IReferenceHandler handler
    )
    {
        return builder switch
        {
            VariableDefinitionBuilder b => b.ToDefinition(handler),
            VariableReference r => r,
            LocalVariableDefinitionBuilder b => b.ToDefinition(handler),
        };
    }

    public static FieldOrPropertyDescriptor ToDefinition(
        this FieldOrPropertyDescriptorBuilder builder,
        [ReferenceHandler] IReferenceHandler handler
    )
    {
        return builder switch
        {
            VariableDefinitionBuilder b => b.ToDefinition(handler),
            VariableReference r => r,
            PropertyDefinitionBuilder b => b.ToDefinition(handler),
            PropertyReference r => r,
        };
    }

    public static FunctionDescriptor ToDefinition(
        this FunctionDescriptorBuilder builder,
        [ReferenceHandler] IReferenceHandler handler
    )
    {
        return builder switch
        {
            FunctionDefinitionBuilder b => b.ToDefinition(handler),
            FunctionReferenceBuilder r => r.ToReference(handler),
        };
    }

    public static PropertyDescriptor ToDefinition(
        this PropertyDescriptorBuilder builder,
        [ReferenceHandler] IReferenceHandler handler
    )
    {
        return builder switch
        {
            PropertyDefinitionBuilder b => b.ToDefinition(handler),
            PropertyReference r => r,
        };
    }
}
