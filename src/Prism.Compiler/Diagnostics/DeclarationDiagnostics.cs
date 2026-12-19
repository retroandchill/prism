// @file DeclarationDiagnostics.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Diagnostics;
using Prism.Semantic.Symbols;

namespace Prism.Compiler.Diagnostics;

[DiagnosticCategory("Declarations", Prefix = "DECL")]
internal static partial class DeclarationDiagnostics
{
    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Multiple file-scoped namespaces are not allowed"
    )]
    private static partial Diagnostic CreateMultipleFileScopedNamespaces(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot mix file-scoped and block-scoped namespaces"
    )]
    private static partial Diagnostic CreateFileScopedAndNormalNamespace(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "File-scoped namespace must be declared before all other members"
    )]
    private static partial Diagnostic CreateFileScopedNamespaceNotBeforeAllMembers(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Namespaces cannot have modifiers"
    )]
    private static partial Diagnostic CreateBadModifiersOnNamespace(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Modifier '{Modifier}' cannot be used more than once"
    )]
    private static partial Diagnostic CreateDuplicateModifier(Location location, string modifier);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Modifier '{Modifier}' cannot be used in this context"
    )]
    private static partial Diagnostic CreateInvalidModifier(Location location, string modifier);

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "MInvalid member protection")]
    private static partial Diagnostic CreateInvalidMemberProtection(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "'partial' modifier must appear last"
    )]
    private static partial Diagnostic CreatePartialMisplaced(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Parameter '{Name}' must specify a default value"
    )]
    private static partial Diagnostic CreateDefaultValueAfterNonDefaultValue(Location location, string name);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Duplicate declaration of '{Name}'"
    )]
    private static partial Diagnostic CreateDuplicateDeclaration(Location location, string name);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Duplicate declaration of '{Name}' in namespace '{Ns}'"
    )]
    private static partial Diagnostic CreateFileLocalDuplicateInNS(Location location, string name, NamespaceSymbol ns);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Duplicate declaration of '{Name}' in namespace '{Ns}'"
    )]
    private static partial Diagnostic CreateDuplicateDeclarationInNS(
        Location location,
        string name,
        NamespaceSymbol ns
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Duplicate declaration of '{Name}' in type '{Type}'\""
    )]
    private static partial Diagnostic CreateDuplicateDeclarationInType(Location location, string name, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Accessor with the same kind already declared"
    )]
    private static partial Diagnostic CreateDuplicateAccessorDeclaration(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot use both a get and get ref accessor"
    )]
    private static partial Diagnostic CreateGetAndGetRefAreMutuallyExclusive(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot use both a accessor in a static context"
    )]
    private static partial Diagnostic CreateGetMutAndTakeAreNotValidOnStatics(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot apply constraints to non-generic declaration"
    )]
    private static partial Diagnostic CreateConstraintsOnNonGenericDeclaration(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Extern function '{Function}' cannot have a body"
    )]
    private static partial Diagnostic CreateExternFunctionWithBody(Location location, FunctionSymbol function);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Function '{Function}' must either define a body or be marked 'extern' or 'abstract'"
    )]
    private static partial Diagnostic CreateFunctionWithoutBody(Location location, FunctionSymbol function);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Parts of partial {Kind} '{Type}' have different accessibility"
    )]
    private static partial Diagnostic CreateDifferentAccessibility(Location location, string kind, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "'{Type}': an abstract type cannot be marked open because it is always implicitly open"
    )]
    private static partial Diagnostic CreateAbstractExplicitlyOpen(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "'{Type}': a closed type cannot be marked open because it is always implicitly open"
    )]
    private static partial Diagnostic CreateClosedExplicitlyOpen(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "'{Type}': a closed type cannot be marked abstract because it is always implicitly abstract"
    )]
    private static partial Diagnostic CreateClosedExplicitlyAbstract(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot use the file modifier with another accessibility modifier"
    )]
    private static partial Diagnostic CreateFileNoExplicitAccessibility(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "The first ordinal of a partial enum declaration must be explicit"
    )]
    private static partial Diagnostic CreatePartialEnumOrdinalMustBeExplicit(Location location);

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Enum field must be static")]
    private static partial Diagnostic CreateEnumFieldMustBeStatic(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "{Type} cannot have constructors"
    )]
    private static partial Diagnostic CreateCannotHaveConstructors(Location location, string type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Property accessor must be less visible than the property"
    )]
    private static partial Diagnostic CreatePropertyAccessorMustBeLessVisible(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Type alias '{Type}' must specify a type"
    )]
    private static partial Diagnostic CreateTypeAliasMustSpecifyType(Location location, TypeAliasSymbol type);

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Type specifier expected")]
    private static partial Diagnostic CreateExpectedTypeSpecifier(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "'{Member}' cannot be less visible or have a setter less visible than the containing type '{ContainingType}'"
    )]
    private static partial Diagnostic CreateRequiredMemberCannotBeLessVisibleThanContainingType(
        Location location,
        Symbol member,
        TypeSymbol containingType
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Required member '{Member}' must be settable"
    )]
    private static partial Diagnostic CreateRequiredMemberMustBeSettable(Location location, Symbol member);
}
