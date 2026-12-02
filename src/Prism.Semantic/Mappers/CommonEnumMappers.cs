using Prism.Configuration;
using Prism.Constants;
using Riok.Mapperly.Abstractions;

namespace Prism.Semantic.Mappers;

[Mapper(EnumMappingStrategy = EnumMappingStrategy.ByName, RequiredMappingStrategy = RequiredMappingStrategy.Source)]
internal static partial class CommonEnumMappers
{
    public static partial ConstantBinaryOperation ToConstantOperation(this BinaryOperation op);

    [MapperIgnoreSourceValue(BinaryOperation.Equality)]
    [MapperIgnoreSourceValue(BinaryOperation.NotEquals)]
    [MapperIgnoreSourceValue(BinaryOperation.LessThan)]
    [MapperIgnoreSourceValue(BinaryOperation.LessThanOrEquals)]
    [MapperIgnoreSourceValue(BinaryOperation.GreaterThan)]
    [MapperIgnoreSourceValue(BinaryOperation.GreaterThanOrEquals)]
    [MapperIgnoreSourceValue(BinaryOperation.ThreeWayComparison)]
    public static partial AssignmentOperation ToAssignmentOperation(this BinaryOperation kind);

    [MapperIgnoreSourceValue(AssignmentOperation.Simple)]
    public static partial BinaryOperation ToBinaryOperation(this AssignmentOperation operation);
}
