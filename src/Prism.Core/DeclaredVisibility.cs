namespace Prism;

public enum DeclaredVisibility
{
    NotApplicable,
    Public,
    Internal,
    Protected,
    ProtectedOrInternal,
    ProtectedAndInternal,
    Private,
}

public static class DeclaredVisibilityExtensions
{
    public static bool IsMoreRestrictiveThan(this DeclaredVisibility visibility, DeclaredVisibility other)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(visibility, DeclaredVisibility.NotApplicable);
        ArgumentOutOfRangeException.ThrowIfEqual(other, DeclaredVisibility.NotApplicable);

        return other switch
        {
            DeclaredVisibility.Public => visibility is not DeclaredVisibility.Public,
            DeclaredVisibility.Internal => visibility
                is not DeclaredVisibility.Public
                    and not DeclaredVisibility.Internal
                    and not DeclaredVisibility.Protected,
            DeclaredVisibility.Protected => visibility
                is DeclaredVisibility.ProtectedAndInternal
                    or DeclaredVisibility.Private,
            DeclaredVisibility.ProtectedOrInternal => visibility
                is DeclaredVisibility.Protected
                    or DeclaredVisibility.ProtectedAndInternal
                    or DeclaredVisibility.Private,
            DeclaredVisibility.ProtectedAndInternal => visibility is DeclaredVisibility.Private,
            _ => false,
        };
    }
}
