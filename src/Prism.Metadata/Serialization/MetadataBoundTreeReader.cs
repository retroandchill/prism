using Prism.Constants;
using Prism.Metadata.BoundTree;
using Prism.Metadata.BoundTree.Serialized;
using Prism.Metadata.Symbols;
using Riok.Mapperly.Abstractions;

namespace Prism.Metadata.Serialization;

[Mapper]
internal sealed partial class MetadataBoundTreeReader(MetadataReader reader)
{
    [MapDerivedType<MetadataBlockEntry, MetadataBlock>]
    [MapDerivedType<MetadataVariableDeclarationEntry, MetadataVariableDeclaration>]
    [MapDerivedType<MetadataExpressionStatementEntry, MetadataExpressionStatement>]
    [MapDerivedType<MetadataReturnStatementEntry, MetadataReturnStatement>]
    [MapDerivedType<MetadataIfStatementEntry, MetadataIfStatement>]
    [MapDerivedType<MetadataWhileStatementEntry, MetadataWhileStatement>]
    [MapDerivedType<MetadataLoopStatementEntry, MetadataLoopStatement>]
    [MapDerivedType<MetadataForStatementEntry, MetadataForStatement>]
    [MapDerivedType<MetadataBreakStatementEntry, MetadataBreakStatement>]
    [MapDerivedType<MetadataContinueStatementEntry, MetadataContinueStatement>]
    [MapDerivedType<MetadataInitStatementEntry, MetadataInitStatement>]
    public partial MetadataStatement Map(MetadataStatementEntry statement);

    [MapDerivedType<MetadataConstantExpressionEntry, MetadataConstantExpression>]
    [MapDerivedType<ThisMetadataExpressionEntry, MetadataThisExpression>]
    [MapDerivedType<MetadataVariableAccessEntry, MetadataVariableAccess>]
    [MapDerivedType<MetadataParameterAccessEntry, MetadataParameterAccess>]
    [MapDerivedType<MetadataPropertyAccessEntry, MetadataPropertyAccess>]
    [MapDerivedType<MetadataUnaryOperationEntry, MetadataUnaryOperation>]
    [MapDerivedType<MetadataBinaryOperationEntry, MetadataBinaryOperation>]
    [MapDerivedType<MetadataAssignmentOperationEntry, MetadataAssignmentOperation>]
    [MapDerivedType<MetadataConditionalEntry, MetadataConditional>]
    [MapDerivedType<MetadataInvocationEntry, MetadataInvocation>]
    [MapDerivedType<MetadataConversionEntry, MetadataConversion>]
    [MapDerivedType<MetadataAddressOfEntry, MetadataAddressOf>]
    [MapDerivedType<MetadataDereferenceEntry, MetadataDereference>]
    [MapDerivedType<MetadataIndexEntry, MetadataIndex>]
    [MapDerivedType<MetadataCollectionExpressionEntry, MetadataCollectionExpression>]
    [MapDerivedType<MetadataNewExpressionEntry, MetadataNewExpression>]
    [MapDerivedType<MetadataDefaultExpressionEntry, MetadataDefaultExpression>]
    [MapDerivedType<MetadataSequenceEntry, MetadataSequence>]
    public partial MetadataExpression Map(MetadataExpressionEntry entry);

    private ConstantValue GetConstantValue(ConstantHandle handle)
    {
        return reader.GetConstant(handle);
    }

    private TypeDescriptor GetTypeDescriptor(TypeHandle handle)
    {
        return reader.GetTypeDescriptor(handle);
    }

    private LabelDefinition GetLabel(LabelHandle handle)
    {
        return reader.GetLabel(handle);
    }

    private LocalVariableDefinition GetLocalVariable(LocalVariableHandle handle)
    {
        return reader.GetLocalVariable(handle);
    }

    private VariableDescriptor GetVariableDescriptor(VariableDescriptorHandle handle)
    {
        return reader.GetVariableDescriptor(handle);
    }

    private FunctionDescriptor GetFunctionDescriptor(FunctionDescriptorHandle handle)
    {
        return reader.GetFunctionDescriptor(handle);
    }

    private FunctionDescriptor? GetNullableFunctionDescriptor(FunctionDescriptorHandle handle)
    {
        return handle switch
        {
            null => null,
            FunctionHandle h => reader.GetFunction(h),
            FunctionRefHandle h => reader.GetFunctionRef(h),
        };
    }

    private PropertyDescriptor GetPropertyDescriptor(PropertyDescriptorHandle handle)
    {
        return reader.GetPropertyDescriptor(handle);
    }

    private FieldOrPropertyDescriptor GetFieldOrPropertyDescriptor(FieldOrPropertyDescriptorHandle handle)
    {
        return handle switch
        {
            VariableHandle h => reader.GetVariable(h),
            VariableRefHandle h => reader.GetVariableRef(h),
            PropertyHandle h => reader.GetProperty(h),
            PropertyRefHandle h => reader.GetPropertyRef(h),
        };
    }

    private ParameterDefinition GetParameter(ParameterHandle handle)
    {
        return reader.GetParameter(handle);
    }

    private partial ConversionInfo Map(ConversionInfoData info);

    [MapDerivedType<ConversionInfoData.NestedData, ConversionInfo.NestedData>]
    private partial ConversionInfo.SpecialData Map(ConversionInfoData.SpecialData data);
}
