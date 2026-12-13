using NetEscapades.EnumGenerators;

namespace Prism.Semantic.Symbols;

[Flags]
[EnumExtensions]
internal enum CompletionPart : uint
{
    None = 0,

    // common
    Attributes = 1 << 0,
    Parameters = 1 << 1,
    Type = 1 << 2,
    TypeParameters = 1 << 3,

    // explicit staged graph work
    BaseTypeStarted = 1 << 5,
    BaseTypeCompleted = 1 << 6,

    // optional later if/when needed
    InterfacesStarted = 1 << 7,
    InterfacesCompleted = 1 << 8,

    // single-shot published/computed phases
    EnumUnderlyingType = 1 << 9,
    GenericParameters = 1 << 10,
    GenericConstraints = 1 << 11,
    Members = 1 << 12,
    ConstantValue = 1 << 13,
    StartChecks = 1 << 14,
    FinishChecks = 1 << 15,

    // terminal bit
    MembersCompleted = 1 << 16,

    All = (1 << 17) - 1,

#pragma warning disable NEEG003
#pragma warning disable CA1069
    AssemblyAll = Members,
    NamespaceAll = Members | StartChecks | FinishChecks | MembersCompleted,
    VariableAll = Attributes | Type | ConstantValue,
    FunctionAll = Attributes | GenericParameters | Parameters | Type | StartChecks | FinishChecks,
    ParameterAll = Attributes | Type | ConstantValue,
    PropertyAll = Attributes | Type | Members | StartChecks | FinishChecks | MembersCompleted,
    TypeParameterAll = Attributes | GenericConstraints,
    ConstantParameterAll = Attributes | Type,
    TypeAliasAll = Type,
    TypeAll =
        Attributes
        | BaseTypeStarted
        | BaseTypeCompleted
        | InterfacesStarted
        | InterfacesCompleted
        | EnumUnderlyingType
        | Members
        | StartChecks
        | FinishChecks
        | MembersCompleted,
#pragma warning restore CA1069
#pragma warning restore NEEG003
}
