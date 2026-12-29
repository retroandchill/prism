// @file MetadataBuilderMapper.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Metadata.Builders;
using Prism.Metadata.Symbols;
using Riok.Mapperly.Abstractions;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.BoundTree.Builders;

[Mapper(UseReferenceHandling = true)]
[UseStaticMapper(typeof(DescriptorMapper))]
[UseStaticMapper(typeof(ParameterDefinition.Mapper))]
[UseStaticMapper(typeof(LabelDefinition.Mapper))]
[UseStaticMapper(typeof(LocalVariableDefinition.Mapper))]
internal static partial class MetadataBuilderMapper
{
    [MapDerivedType<MetadataBlockBuilder, MetadataBlock>]
    [MapDerivedType<MetadataVariableDeclarationBuilder, MetadataVariableDeclaration>]
    [MapDerivedType<MetadataExpressionStatementBuilder, MetadataExpressionStatement>]
    [MapDerivedType<MetadataReturnStatementBuilder, MetadataReturnStatement>]
    [MapDerivedType<MetadataIfStatementBuilder, MetadataIfStatement>]
    [MapDerivedType<MetadataWhileStatementBuilder, MetadataWhileStatement>]
    [MapDerivedType<MetadataLoopStatementBuilder, MetadataLoopStatement>]
    [MapDerivedType<MetadataForStatementBuilder, MetadataForStatement>]
    [MapDerivedType<MetadataBreakStatementBuilder, MetadataBreakStatement>]
    [MapDerivedType<MetadataContinueStatementBuilder, MetadataContinueStatement>]
    [MapDerivedType<MetadataInitStatementBuilder, MetadataInitStatement>]
    public static partial MetadataStatement Map(
        MetadataStatementBuilder statement,
        [ReferenceHandler] IReferenceHandler referenceHandler
    );

    [MapDerivedType<MetadataConstantExpressionBuilder, MetadataConstantExpression>]
    [MapDerivedType<ThisMetadataExpressionBuilder, MetadataThisExpression>]
    [MapDerivedType<MetadataVariableAccessBuilder, MetadataVariableAccess>]
    [MapDerivedType<MetadataParameterAccessBuilder, MetadataParameterAccess>]
    [MapDerivedType<MetadataPropertyAccessBuilder, MetadataPropertyAccess>]
    [MapDerivedType<MetadataUnaryOperationBuilder, MetadataUnaryOperation>]
    [MapDerivedType<MetadataBinaryOperationBuilder, MetadataBinaryOperation>]
    [MapDerivedType<MetadataAssignmentOperationBuilder, MetadataAssignmentOperation>]
    [MapDerivedType<MetadataConditionalBuilder, MetadataConditional>]
    [MapDerivedType<MetadataInvocationBuilder, MetadataInvocation>]
    [MapDerivedType<MetadataConversionBuilder, MetadataConversion>]
    [MapDerivedType<MetadataAddressOfBuilder, MetadataAddressOf>]
    [MapDerivedType<MetadataDereferenceBuilder, MetadataDereference>]
    [MapDerivedType<MetadataIndexBuilder, MetadataIndex>]
    [MapDerivedType<MetadataCollectionExpressionBuilder, MetadataCollectionExpression>]
    [MapDerivedType<MetadataNewExpressionBuilder, MetadataNewExpression>]
    [MapDerivedType<MetadataDefaultExpressionBuilder, MetadataDefaultExpression>]
    [MapDerivedType<MetadataSequenceBuilder, MetadataSequence>]
    [MapDerivedType<MetadataSliceDataBuilder, MetadataSliceData>]
    [MapDerivedType<MetadataSliceLengthBuilder, MetadataSliceLength>]
    public static partial MetadataExpression Map(
        MetadataExpressionBuilder builder,
        [ReferenceHandler] IReferenceHandler referenceHandler
    );

    private static SyntaxLocation MapSyntaxLocation(SourceLocation location)
    {
        return new SyntaxLocation(location.SyntaxTree.Path ?? location.SyntaxTree.Id.ToString(), location.SourceSpan);
    }
}
