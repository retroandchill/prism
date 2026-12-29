// @file BoundNodeMetadataMapper.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.BoundTree;
using Prism.Codegen;
using Prism.Metadata.BoundTree;
using Prism.Metadata.BoundTree.Builders;
using Prism.Metadata.Builders;
using Prism.Metadata.Symbols;
using Prism.Semantic.Conversions;
using Prism.Symbols;
using Riok.Mapperly.Abstractions;

namespace Prism.Mappers;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
internal sealed partial class BoundNodeMetadataMapper(MetadataEmitter emitter)
{
    [MapDerivedType<BoundBlock, MetadataBlockBuilder>]
    [MapDerivedType<BoundVariableDeclaration, MetadataVariableDeclarationBuilder>]
    [MapDerivedType<BoundExpressionStatement, MetadataExpressionStatementBuilder>]
    [MapDerivedType<BoundReturnStatement, MetadataReturnStatementBuilder>]
    [MapDerivedType<BoundIfStatement, MetadataIfStatementBuilder>]
    [MapDerivedType<BoundWhileStatement, MetadataWhileStatementBuilder>]
    [MapDerivedType<BoundLoopStatement, MetadataLoopStatementBuilder>]
    [MapDerivedType<BoundForStatement, MetadataForStatementBuilder>]
    [MapDerivedType<BoundBreakStatement, MetadataBreakStatementBuilder>]
    [MapDerivedType<BoundContinueStatement, MetadataContinueStatementBuilder>]
    [MapDerivedType<BoundInitStatement, MetadataInitStatementBuilder>]
    public partial MetadataStatementBuilder Map(BoundStatement statement);

    [UserMapping(Default = true)]
    public MetadataExpressionBuilder Map(BoundExpression expression)
    {
        if (expression.ConstantValue is { } constantValue)
        {
            return new MetadataConstantExpressionBuilder(expression.Location, MapType(expression.Type), constantValue);
        }

        return MapInternal(expression);
    }

    [MapDerivedType<BoundThisExpression, ThisMetadataExpressionBuilder>]
    [MapDerivedType<BoundVariableAccess, MetadataVariableAccessBuilder>]
    [MapDerivedType<BoundParameterAccess, MetadataParameterAccessBuilder>]
    [MapDerivedType<BoundPropertyAccess, MetadataPropertyAccessBuilder>]
    [MapDerivedType<BoundUnaryOperation, MetadataUnaryOperationBuilder>]
    [MapDerivedType<BoundBinaryOperation, MetadataBinaryOperationBuilder>]
    [MapDerivedType<BoundAssignmentOperation, MetadataAssignmentOperationBuilder>]
    [MapDerivedType<BoundConditional, MetadataConditionalBuilder>]
    [MapDerivedType<BoundInvocation, MetadataInvocationBuilder>]
    [MapDerivedType<BoundConversion, MetadataConversionBuilder>]
    [MapDerivedType<BoundAddressOf, MetadataAddressOfBuilder>]
    [MapDerivedType<BoundDereference, MetadataDereferenceBuilder>]
    [MapDerivedType<BoundIndex, MetadataIndexBuilder>]
    [MapDerivedType<BoundCollectionExpression, MetadataCollectionExpressionBuilder>]
    [MapDerivedType<BoundNewExpression, MetadataNewExpressionBuilder>]
    [MapDerivedType<BoundDefaultExpression, MetadataDefaultExpressionBuilder>]
    [MapDerivedType<BoundSequence, MetadataSequenceBuilder>]
    [MapDerivedType<BoundSliceData, MetadataSliceDataBuilder>]
    [MapDerivedType<BoundSliceLength, MetadataSliceLengthBuilder>]
    private partial MetadataExpressionBuilder MapInternal(BoundExpression expression);

    private TypeDescriptorBuilder MapType(TypeSymbol typeSymbol)
    {
        return emitter.GetOrAddType(typeSymbol).Value;
    }

    private VariableDescriptorBuilder MapVariable(VariableSymbol variable)
    {
        return emitter.GetOrAddVariable(variable);
    }

    private FunctionDescriptorBuilder MapFunction(FunctionSymbol function)
    {
        return emitter.GetOrAddFunction(function);
    }

    private ParameterDefinitionBuilder MapParameter(ParameterSymbol parameter)
    {
        return emitter.GetParameter(parameter);
    }

    private PropertyDescriptorBuilder MapProperty(PropertySymbol property)
    {
        return emitter.GetOrAddProperty(property);
    }

    private FieldOrPropertyDescriptorBuilder MapFieldOrProperty(FieldOrPropertySymbol fieldOrProperty)
    {
        return fieldOrProperty switch
        {
            VariableSymbol variable => MapVariable(variable) switch
            {
                VariableDefinitionBuilder def => def,
                VariableReference @ref => @ref,
                LocalVariableDefinitionBuilder => throw new InvalidOperationException(
                    $"Unexpected field or property symbol: {fieldOrProperty}"
                ),
            },
            PropertySymbol property => MapProperty(property),
        };
    }

    private LabelDefinitionBuilder MapLabel(LabelSymbol label)
    {
        return emitter.GetOrAddLabel(label);
    }

    private LocalVariableDefinitionBuilder MapLocalVariable(VariableSymbol variable)
    {
        return emitter.GetOrAddLocalVariable(variable);
    }

    private static ConversionInfo MapConversion(Conversion conversion)
    {
        return conversion.Kind switch
        {
            ConversionKind.NoConversion => ConversionInfo.None,
            ConversionKind.Identity => ConversionInfo.Identity,
            ConversionKind.ImplicitNumeric => ConversionInfo.ImplicitNumeric,
            ConversionKind.ImplicitCharacter => ConversionInfo.ImplicitCharacter,
            ConversionKind.ImplicitReference => ConversionInfo.ImplicitReference,
            ConversionKind.ImplicitSpan => ConversionInfo.ImplicitSpan,
            ConversionKind.ImplicitNullable => ConversionInfo.ImplicitNullable([
                .. conversion.UnderlyingConversions.Select(MapConversion),
            ]),
            ConversionKind.ExplicitNumeric => ConversionInfo.ExplicitNumeric,
            ConversionKind.ExplicitCharacter => ConversionInfo.ExplicitCharacter,
            ConversionKind.ExplicitReference => ConversionInfo.ExplicitReference,
            ConversionKind.UnwrapNullable => ConversionInfo.UnwrapNullable([
                .. conversion.UnderlyingConversions.Select(MapConversion),
            ]),
            ConversionKind.NullToNullable => ConversionInfo.NullToNullable,
            _ => throw new ArgumentOutOfRangeException(nameof(conversion)),
        };
    }
}
