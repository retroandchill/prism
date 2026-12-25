using Prism.BoundTree;
using Prism.Compiler.Symbols.Metadata;
using Prism.Metadata.BoundTree;
using Prism.Metadata.Symbols;
using Prism.Semantic;
using Prism.Semantic.Conversions;
using Prism.Semantic.Symbols;
using Prism.Text;
using Riok.Mapperly.Abstractions;

namespace Prism.Compiler.Mappers;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
internal sealed partial class MetadataBoundNodeMapper(MetadataAssemblySymbol assemblySymbol)
{
    [MapValue(nameof(BoundNode.SemanticContext), Use = nameof(GetSemanticContext))]
    [MapProperty(nameof(MetadataExpression.Location), nameof(BoundNode.Syntax))]
    [MapValue(nameof(BoundNode.HasErrors), false)]
    [MapValue(nameof(BoundNode.WasCompilerGenerated), false)]
    [MapperIgnoreTarget(nameof(BoundNode.Location))]
    [MapperIgnoreTarget(nameof(BoundNode.ContainsGenericParameters))]
    [MapDerivedType<MetadataBlock, BoundBlock>]
    [MapDerivedType<MetadataVariableDeclaration, BoundVariableDeclaration>]
    [MapDerivedType<MetadataExpressionStatement, BoundExpressionStatement>]
    [MapDerivedType<MetadataReturnStatement, BoundReturnStatement>]
    [MapDerivedType<MetadataIfStatement, BoundIfStatement>]
    [MapDerivedType<MetadataWhileStatement, BoundWhileStatement>]
    [MapDerivedType<MetadataLoopStatement, BoundLoopStatement>]
    [MapDerivedType<MetadataForStatement, BoundForStatement>]
    [MapDerivedType<MetadataBreakStatement, BoundBreakStatement>]
    [MapDerivedType<MetadataContinueStatement, BoundContinueStatement>]
    [MapDerivedType<MetadataInitStatement, BoundInitStatement>]
    public partial BoundStatement Map(MetadataStatement statement);

    [MapValue(nameof(BoundNode.SemanticContext), Use = nameof(GetSemanticContext))]
    [MapProperty(nameof(MetadataExpression.Location), nameof(BoundNode.Syntax))]
    [MapValue(nameof(BoundNode.HasErrors), false)]
    [MapValue(nameof(BoundNode.WasCompilerGenerated), false)]
    [MapperIgnoreTarget(nameof(BoundNode.Location))]
    [MapperIgnoreTarget(nameof(BoundNode.ContainsGenericParameters))]
    [MapDerivedType<MetadataConstantExpression, BoundLiteral>]
    [MapDerivedType<MetadataThisExpression, BoundThisExpression>]
    [MapDerivedType<MetadataVariableAccess, BoundVariableAccess>]
    [MapDerivedType<MetadataParameterAccess, BoundParameterAccess>]
    [MapDerivedType<MetadataPropertyAccess, BoundPropertyAccess>]
    [MapDerivedType<MetadataUnaryOperation, BoundUnaryOperation>]
    [MapDerivedType<MetadataBinaryOperation, BoundBinaryOperation>]
    [MapDerivedType<MetadataAssignmentOperation, BoundAssignmentOperation>]
    [MapDerivedType<MetadataConditional, BoundConditional>]
    [MapDerivedType<MetadataInvocation, BoundInvocation>]
    [MapDerivedType<MetadataConversion, BoundConversion>]
    [MapDerivedType<MetadataAddressOf, BoundAddressOf>]
    [MapDerivedType<MetadataDereference, BoundDereference>]
    [MapDerivedType<MetadataIndex, BoundIndex>]
    [MapDerivedType<MetadataCollectionExpression, BoundCollectionExpression>]
    [MapDerivedType<MetadataNewExpression, BoundNewExpression>]
    [MapDerivedType<MetadataDefaultExpression, BoundDefaultExpression>]
    [MapDerivedType<MetadataSequence, BoundSequence>]
    public partial BoundExpression Map(MetadataExpression expression);

    private partial BoundFieldInitializer Map(MetadataFieldInitializer expression);

#pragma warning disable CA1859
    private ISemanticContext GetSemanticContext() => assemblySymbol;

    private static IBoundSource CreateSource(SyntaxLocation location) => new BoundSource(location);
#pragma warning restore CA1859

    private TypeSymbol MapType(TypeDescriptor typeDescriptor)
    {
        return assemblySymbol.GetReferencedType(typeDescriptor);
    }

    private VariableSymbol MapVariable(VariableDescriptor variable)
    {
        return assemblySymbol.GetReferencedVariable(variable);
    }

    private VariableSymbol MapLocalVariable(LocalVariableDefinition variable)
    {
        return assemblySymbol.GetOrAddLocalVariable(variable);
    }

    private FunctionSymbol MapFunction(FunctionDescriptor function)
    {
        return assemblySymbol.GetReferencedFunction(function);
    }

    private FunctionSymbol? MapFunction(FunctionDescriptor? function)
    {
        return function is not null ? assemblySymbol.GetReferencedFunction(function.Value) : null;
    }

    private ParameterSymbol MapParameter(ParameterDefinition parameter)
    {
        return assemblySymbol.GetOrAddParameter(parameter);
    }

    private PropertySymbol MapProperty(PropertyDescriptor property)
    {
        return assemblySymbol.GetReferencedProperty(property);
    }

    private FieldOrPropertySymbol MapFieldOrProperty(FieldOrPropertyDescriptor fieldOrProperty)
    {
        return fieldOrProperty switch
        {
            VariableDefinition def => MapVariable(def),
            VariableReference @ref => MapVariable(@ref),
            PropertyDefinition def => MapProperty(def),
            PropertyReference @ref => MapProperty(@ref),
        };
    }

    private LabelSymbol MapLabel(LabelDefinition label)
    {
        return assemblySymbol.GetOrAddLabel(label);
    }

    private static Conversion MapConversion(ConversionInfo conversionInfo)
    {
        return conversionInfo.Kind switch
        {
            ConversionInfoKind.NoConversion => Conversion.None,
            ConversionInfoKind.Identity => Conversion.Identity,
            ConversionInfoKind.ImplicitNumeric => Conversion.ImplicitNumeric,
            ConversionInfoKind.ImplicitCharacter => Conversion.ImplicitCharacter,
            ConversionInfoKind.ImplicitReference => Conversion.ImplicitReference,
            ConversionInfoKind.ImplicitSpan => Conversion.ImplicitSpan,
            ConversionInfoKind.ImplicitNullable => Conversion.ImplicitNullable([
                .. conversionInfo.UnderlyingConversions.Select(MapConversion),
            ]),
            ConversionInfoKind.ExplicitNumeric => Conversion.ExplicitNumeric,
            ConversionInfoKind.ExplicitCharacter => Conversion.ExplicitCharacter,
            ConversionInfoKind.ExplicitReference => Conversion.ExplicitReference,
            ConversionInfoKind.UnwrapNullable => Conversion.UnwrapNullable([
                .. conversionInfo.UnderlyingConversions.Select(MapConversion),
            ]),
            ConversionInfoKind.NullToNullable => Conversion.NullToNullable,
            _ => throw new ArgumentOutOfRangeException(nameof(conversionInfo)),
        };
    }

    private sealed class BoundSource(SyntaxLocation location) : IBoundSource
    {
        public SourceLocation Location { get; } = new(new StubSourceDocument(location.File), location.SourceSpan);
        public bool HasErrors => false;
    }

    // TODO: Replace this with a real source document class that can load from PDB files or other sources to get the actual source code.
    private sealed class StubSourceDocument(string path) : ISourceDocument
    {
        public Guid Id { get; } = Guid.CreateVersion7();

        public string Path => path;

        public FileSourcePositionSpan GetPositionSpan(TextSpan span)
        {
            return new FileSourcePositionSpan(Path, new SourcePosition(1, 1), new SourcePosition(1, 1));
        }

        public ReadOnlySpan<char> GetText(TextSpan span)
        {
            return "";
        }
    }
}
