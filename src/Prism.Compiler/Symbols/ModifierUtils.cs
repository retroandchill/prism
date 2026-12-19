// @file SymbolDeclarationHelpers.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Prism.Compiler.Binding;
using Prism.Compiler.Declarations;
using Prism.Compiler.Diagnostics;
using Prism.Diagnostics;
using Prism.Semantic.Symbols;
using Prism.Syntax;
using Singulink.Enums;

namespace Prism.Compiler.Symbols;

internal readonly record struct DeclarationModifierResult(
    DeclarationModifiers Result,
    bool ModifierErrors,
    bool HasExplicitAccessModifier
);

internal static class ModifierUtils
{
    extension(MemberContainerSymbol containingSymbol)
    {
        public DeclarationModifiers GetDefaultMemberVisibility()
        {
            var discarded = default(DeclarationModifiers);
            return containingSymbol.GetDefaultMemberVisibility(ref discarded);
        }

        public DeclarationModifiers GetDefaultMemberVisibility(ref DeclarationModifiers allowedModifiers)
        {
            if (containingSymbol is NamespaceSymbol)
            {
                return NamespaceSymbol.DefaultMemberVisibility;
            }

            var type = (NamedTypeSymbol)containingSymbol;
            return type.GetDefaultMemberVisibility(ref allowedModifiers);
        }
    }

    extension(NamespaceSymbol)
    {
        public static DeclarationModifiers DefaultMemberVisibility => DeclarationModifiers.Internal;
    }

    extension(NamedTypeSymbol type)
    {
        public DeclarationModifiers GetDefaultMemberVisibility()
        {
            var discarded = default(DeclarationModifiers);
            return type.GetDefaultMemberVisibility(ref discarded);
        }

        public DeclarationModifiers GetDefaultMemberVisibility(ref DeclarationModifiers allowedModifiers)
        {
            allowedModifiers |= DeclarationModifiers.New;
            return type.Kind is NamedTypeKind.Interface or NamedTypeKind.Concept
                ? DeclarationModifiers.Public
                : DeclarationModifiers.Private;
        }
    }

    extension(DeclarationModifiers mods)
    {
        public static DeclarationModifiers MakeModifiers(
            MemberContainerSymbol containingSymbol,
            SyntaxTokenList modifiers
        )
        {
            var defaultAccess = containingSymbol.GetDefaultMemberVisibility();
            return DeclarationModifiers.MakeModifiers(defaultAccess, modifiers);
        }

        public static DeclarationModifiers MakeModifiers(DeclarationModifiers defaultAccess, SyntaxTokenList modifiers)
        {
            var result = DeclarationModifiers.None;
            var accessModifierSeen = false;
            foreach (var modifier in modifiers)
            {
                switch (modifier.Kind)
                {
                    case SyntaxKind.ExternKeyword:
                        result |= DeclarationModifiers.Extern;
                        break;
                    case SyntaxKind.PublicKeyword:
                        accessModifierSeen = true;
                        result |= DeclarationModifiers.Public;
                        break;
                    case SyntaxKind.InternalKeyword:
                        accessModifierSeen = true;
                        if (result.HasFlag(DeclarationModifiers.Protected))
                        {
                            result &= ~DeclarationModifiers.Protected;
                            result |= DeclarationModifiers.ProtectedInternal;
                        }
                        else
                        {
                            result |= DeclarationModifiers.Internal;
                        }

                        break;
                    case SyntaxKind.ProtectedKeyword:
                        accessModifierSeen = true;
                        if (result.HasFlag(DeclarationModifiers.Internal))
                        {
                            result &= ~DeclarationModifiers.Internal;
                            result |= DeclarationModifiers.ProtectedInternal;
                        }
                        else if (result.HasFlag(DeclarationModifiers.Private))
                        {
                            result &= ~DeclarationModifiers.Private;
                            result |= DeclarationModifiers.PrivateProtected;
                        }
                        else
                        {
                            result |= DeclarationModifiers.Protected;
                        }

                        break;
                    case SyntaxKind.PrivateKeyword:
                        accessModifierSeen = true;
                        if (result.HasFlag(DeclarationModifiers.Protected))
                        {
                            result &= ~DeclarationModifiers.Protected;
                            result |= DeclarationModifiers.PrivateProtected;
                        }
                        else
                        {
                            result |= DeclarationModifiers.Private;
                        }

                        break;
                    case SyntaxKind.FileKeyword:
                        accessModifierSeen = true;
                        result |= DeclarationModifiers.File;
                        break;
                    case SyntaxKind.StaticKeyword:
                        result |= DeclarationModifiers.Static;
                        break;
                }
            }

            if (!accessModifierSeen)
            {
                result |= defaultAccess;
            }

            return result;
        }

        public static DeclarationModifierResult MakeWithDiagnostics(
            SyntaxTokenList modifiers,
            DeclarationModifiers defaultAccess,
            DeclarationModifiers allowedModifiers,
            Location errorLocation,
            BindingContext context
        )
        {
            var diagnosticBag = context.Diagnostics ?? [];
            var result = modifiers.ToDeclarationModifiers(diagnosticBag);
            (result, var modifierErrors) = CheckModifiers(result, allowedModifiers, errorLocation, context);

            var hasExplicitAccessModifier = result.HasAnyFlag(DeclarationModifiers.AccessibilityMask);
            if (!hasExplicitAccessModifier)
            {
                result |= defaultAccess;
            }

            return new DeclarationModifierResult(result, modifierErrors, hasExplicitAccessModifier);
        }
    }

    public static DeclarationModifiers ToDeclarationModifiers(this SyntaxTokenList modifiers, DiagnosticBag diagnostics)
    {
        var (result, reportedDiagnostic) = GetDeclarationModifiersWithDuplicateCheck(modifiers, diagnostics);

        _ = reportedDiagnostic || ReportMisplacedPartialModifier();

        switch (result & DeclarationModifiers.AccessibilityMask)
        {
            case DeclarationModifiers.Protected | DeclarationModifiers.Internal:
                result &= ~DeclarationModifiers.AccessibilityMask;
                result |= DeclarationModifiers.ProtectedInternal;
                break;
            case DeclarationModifiers.Protected | DeclarationModifiers.Private:
                result &= ~DeclarationModifiers.AccessibilityMask;
                result |= DeclarationModifiers.PrivateProtected;
                break;
        }

        return result;

        bool ReportMisplacedPartialModifier()
        {
            var partialIndex = modifiers.IndexOf(SyntaxKind.PartialKeyword);
            if (partialIndex < 0)
                return false;

            var partialToken = modifiers[partialIndex];

            var isLegalLocation = partialIndex == modifiers.Count - 1;
            if (isLegalLocation)
                return false;

            diagnostics.Add(Diagnostic.PartialMisplaced(partialToken.Location));
            return true;
        }
    }

    // ReSharper disable once UnusedTupleComponentInReturnValue
    private static (DeclarationModifiers, bool) GetDeclarationModifiersWithDuplicateCheck(
        SyntaxTokenList modifiers,
        DiagnosticBag diagnostics
    )
    {
        var allModifiers = DeclarationModifiers.None;

        var seenNoDuplicates = true;
        foreach (var modifierToken in modifiers)
        {
            var thisModifier = modifierToken.ContextualKind.ToDeclarationModifier();
            ReportDuplicateModifiers(modifierToken, thisModifier, allModifiers, ref seenNoDuplicates, diagnostics);

            allModifiers |= thisModifier;
        }

        return (allModifiers, !seenNoDuplicates);
    }

    private static DeclarationModifiers ToDeclarationModifier(this SyntaxKind kind)
    {
        return kind switch
        {
            SyntaxKind.ExternKeyword => DeclarationModifiers.Extern,
            SyntaxKind.StaticKeyword => DeclarationModifiers.Static,
            SyntaxKind.PublicKeyword => DeclarationModifiers.Public,
            SyntaxKind.InternalKeyword => DeclarationModifiers.Internal,
            SyntaxKind.ProtectedKeyword => DeclarationModifiers.Protected,
            SyntaxKind.PrivateKeyword => DeclarationModifiers.Private,
            SyntaxKind.FileKeyword => DeclarationModifiers.File,
            SyntaxKind.MutKeyword => DeclarationModifiers.Mutable,
            SyntaxKind.PartialKeyword => DeclarationModifiers.Partial,
            SyntaxKind.OpenKeyword => DeclarationModifiers.Open,
            SyntaxKind.VirtualKeyword => DeclarationModifiers.Virtual,
            SyntaxKind.AbstractKeyword => DeclarationModifiers.Abstract,
            SyntaxKind.OverrideKeyword => DeclarationModifiers.Override,
            SyntaxKind.FinalKeyword => DeclarationModifiers.Final,
            SyntaxKind.RequiredKeyword => DeclarationModifiers.Required,
            SyntaxKind.NewKeyword => DeclarationModifiers.New,
            SyntaxKind.ClosedKeyword => DeclarationModifiers.Closed,
            _ => throw new InvalidOperationException($"Unexpected syntax kind: {kind.DisplayText}"),
        };
    }

    private static void ReportDuplicateModifiers(
        SyntaxToken modifierToken,
        DeclarationModifiers modifierKind,
        DeclarationModifiers allModifiers,
        ref bool seenNoDuplicates,
        DiagnosticBag diagnostics
    )
    {
        if (!allModifiers.HasAnyFlag(modifierKind) || !seenNoDuplicates)
            return;

        diagnostics.Add(Diagnostic.DuplicateModifier(modifierToken.Location, modifierToken.Kind.DisplayText));
        seenNoDuplicates = false;
    }

    public static (DeclarationModifiers, bool) CheckModifiers(
        DeclarationModifiers modifiers,
        DeclarationModifiers allowedModifiers,
        Location errorLocation,
        BindingContext context
    )
    {
        var modifierErrors = false;

        var errorModifiers = modifiers & ~allowedModifiers;
        var result = modifiers & allowedModifiers;

        while (errorModifiers != DeclarationModifiers.None)
        {
            var oneError = errorModifiers & ~(errorModifiers - 1);
            Debug.Assert(oneError != DeclarationModifiers.None);
            errorModifiers &= ~oneError;

            context.ReportDiagnostic(Diagnostic.InvalidModifier(errorLocation, SingleModifierToString(oneError)));
            modifierErrors = true;
        }

        return (result, modifierErrors);
    }

    private static string SingleModifierToString(DeclarationModifiers modifier)
    {
        return modifier switch
        {
            DeclarationModifiers.Extern => SyntaxKind.ExternKeyword.DisplayText,
            DeclarationModifiers.Public => SyntaxKind.PublicKeyword.DisplayText,
            DeclarationModifiers.Internal => SyntaxKind.InternalKeyword.DisplayText,
            DeclarationModifiers.Protected => SyntaxKind.ProtectedKeyword.DisplayText,
            DeclarationModifiers.ProtectedInternal =>
                $"{SyntaxKind.ProtectedKeyword.DisplayText} {SyntaxKind.InternalKeyword.DisplayText}",
            DeclarationModifiers.Private => SyntaxKind.PrivateKeyword.DisplayText,
            DeclarationModifiers.PrivateProtected =>
                $"{SyntaxKind.PrivateKeyword.DisplayText} {SyntaxKind.ProtectedKeyword.DisplayText}",
            DeclarationModifiers.File => SyntaxKind.FileKeyword.DisplayText,
            DeclarationModifiers.Static => SyntaxKind.StaticKeyword.DisplayText,
            DeclarationModifiers.Mutable => SyntaxKind.MutKeyword.DisplayText,
            DeclarationModifiers.Open => SyntaxKind.OpenKeyword.DisplayText,
            DeclarationModifiers.Abstract => SyntaxKind.AbstractKeyword.DisplayText,
            DeclarationModifiers.Virtual => SyntaxKind.VirtualKeyword.DisplayText,
            DeclarationModifiers.Override => SyntaxKind.OverrideKeyword.DisplayText,
            DeclarationModifiers.Final => SyntaxKind.FinalKeyword.DisplayText,
            DeclarationModifiers.Flags => SyntaxKind.FlagsKeyword.DisplayText,
            DeclarationModifiers.Required => SyntaxKind.RequiredKeyword.DisplayText,
            _ => throw new ArgumentOutOfRangeException(nameof(modifier), modifier, null),
        };
    }

    public static bool CheckAccessibility(
        DeclarationModifiers modifiers,
        Symbol symbol,
        BindingContext context,
        Location errorLocation
    )
    {
        if (!IsValidAccessibility(modifiers))
        {
            context.ReportDiagnostic(Diagnostic.InvalidMemberProtection(errorLocation));
            return true;
        }

        if (!modifiers.HasFlag(DeclarationModifiers.Required))
            return false;

        var reportedError = false;
        var containingType = symbol.ContainingType;
        Debug.Assert(containingType is not null);

        switch (symbol)
        {
            case VariableSymbol when !symbol.IsAsRestrictive(containingType, context):
            case PropertySymbol { SetMethod: { } method } when !method.IsAsRestrictive(containingType, context):
                context.ReportDiagnostic(
                    Diagnostic.RequiredMemberCannotBeLessVisibleThanContainingType(
                        errorLocation,
                        symbol,
                        containingType
                    )
                );
                reportedError = true;
                break;
            case PropertySymbol { SetMethod: null }:
                context.ReportDiagnostic(Diagnostic.RequiredMemberMustBeSettable(errorLocation, symbol));
                reportedError = true;
                break;
        }

        return reportedError;
    }

    private static bool IsValidAccessibility(DeclarationModifiers modifiers)
    {
        return (modifiers & DeclarationModifiers.AccessibilityMask)
            is DeclarationModifiers.None
                or DeclarationModifiers.Public
                or DeclarationModifiers.Internal
                or DeclarationModifiers.Protected
                or DeclarationModifiers.ProtectedInternal
                or DeclarationModifiers.Private
                or DeclarationModifiers.PrivateProtected;
    }
}
