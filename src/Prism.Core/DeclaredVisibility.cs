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

        return visibility switch
        {
            DeclaredVisibility.Public => other is not DeclaredVisibility.Public,
            DeclaredVisibility.Internal => other
                is not DeclaredVisibility.Public
                    and not DeclaredVisibility.Internal
                    and not DeclaredVisibility.Protected,
            DeclaredVisibility.Protected => other
                is DeclaredVisibility.ProtectedAndInternal
                    or DeclaredVisibility.Private,
            DeclaredVisibility.ProtectedOrInternal => other
                is DeclaredVisibility.Protected
                    or DeclaredVisibility.ProtectedAndInternal
                    or DeclaredVisibility.Private,
            DeclaredVisibility.ProtectedAndInternal => other is DeclaredVisibility.Private,
            _ => false,
        };
    }
}
