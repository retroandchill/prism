namespace Prism.Binding;

internal enum LookupResultKind : byte
{
    Empty,
    WrongKind,
    NotAnAttributeType,
    WrongArity,
    NotCreatable,
    Inaccessible,
    NotReferencable,
    NotInvocable,
    StaticInstanceMismatch,
    OverloadResolutionFailure,
    MemberGroup,
    Viable,
}
