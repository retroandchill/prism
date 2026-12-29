namespace Prism;

public enum Accessibility
{
    NotApplicable,
    Public,
    Internal,
    Protected,
    ProtectedOrInternal,
    ProtectedAndInternal,
    Private,
}

public static class AccessibilityExtensions
{
    public static bool IsMoreRestrictiveThan(this Accessibility accessibility, Accessibility other)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(accessibility, Accessibility.NotApplicable);
        ArgumentOutOfRangeException.ThrowIfEqual(other, Accessibility.NotApplicable);

        return other switch
        {
            Accessibility.Public => accessibility is not Accessibility.Public,
            Accessibility.Internal => accessibility
                is not Accessibility.Public
                    and not Accessibility.Internal
                    and not Accessibility.Protected,
            Accessibility.Protected => accessibility is Accessibility.ProtectedAndInternal or Accessibility.Private,
            Accessibility.ProtectedOrInternal => accessibility
                is Accessibility.Protected
                    or Accessibility.ProtectedAndInternal
                    or Accessibility.Private,
            Accessibility.ProtectedAndInternal => accessibility is Accessibility.Private,
            _ => false,
        };
    }
}
