namespace Prism.Compiler.Binding;

internal enum LookupResultKind : byte
{
    Empty,
    WrongKind,
    NotAValue,
    NotInvocable,
    NotCreatable,
    StaticInstanceMismatch,
    WrongArity,
    Inaccessible,
    Ambiguous,
    MemberGroup,
    Viable,
}
