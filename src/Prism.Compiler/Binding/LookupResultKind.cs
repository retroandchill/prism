namespace Prism.Compiler.Binding;

internal enum LookupResultKind : byte
{
    Empty,
    NotATypeOrNamespace,
    NotAnAttributeType,
    WrongArity,
    NotCreatable,
    Inaccessible,
    NotReferencable,
    NotAValue,
    NotAVariable,
    NotInvocable,
    NotLabel,
    StaticInstanceMismatch,
    OverloadResolutionFailure,
    MemberGroup,
    Viable,
}
