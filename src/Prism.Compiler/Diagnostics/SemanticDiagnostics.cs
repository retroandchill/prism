// @file SemanticDiagnostics.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Constants;
using Prism.Diagnostics;
using Prism.Semantic.Symbols;
using Prism.Syntax;

namespace Prism.Compiler.Diagnostics;

[DiagnosticCategory("Semantic", Prefix = "SEM")]
public static partial class SemanticDiagnostics
{
    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Default expression '{Expression}' does not evaluate to a constant"
    )]
    private static partial Diagnostic CreateNotConstantExpression(Location location, ExpressionSyntax expression);

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Unresolved symbol '{Symbol}'")]
    private static partial Diagnostic CreateUnresolvedSymbol(Location location, string symbol);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Type parameter '{Name}' has multiple constraint clauses"
    )]
    private static partial Diagnostic CreateMultipleConstraintsForTheSameType(Location location, string name);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Constant param '{Name}' has a type constraint"
    )]
    private static partial Diagnostic CreateConstraintOnConstantParam(Location location, string name);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot use type '{Type}' as a constraint"
    )]
    private static partial Diagnostic CreateInvalidConstraintType(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "The type {Type} must implement the concept {Concept} in order to use it as a parameter {Param} in {Target}"
    )]
    private static partial DiagnosticInfo CreateMustImplementConcept(
        TypeSymbol type,
        TypeSymbol concept,
        TypeParameterSymbol param,
        Symbol target
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Type {Type} does not have the same base type between declarations"
    )]
    private static partial Diagnostic CreateBaseTypeMismatch(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot use '{Type}' as a base type"
    )]
    private static partial Diagnostic CreateInvalidBaseType(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Type {Type} is not a valid base type for an enum"
    )]
    private static partial Diagnostic CreateInvalidEnumBaseType(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "'{Type}' must put base class first"
    )]
    private static partial Diagnostic CreateInvalidBaseClassPlacement(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Class '{Type}' cannot have multiple base classes: '{First}' and '{Second}'"
    )]
    private static partial Diagnostic CreateNoMultipleInheritance(
        Location location,
        TypeSymbol type,
        TypeSymbol first,
        TypeSymbol second
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "'{Type}' {Method} return type mismatch with implementing concept '{Concept}'"
    )]
    private static partial Diagnostic CreateReturnTypeMismatch(
        Location location,
        TypeSymbol type,
        FunctionSymbol method,
        TypeSymbol concept
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "'{Type}' {Property} type mismatch with implementing concept '{Concept}'"
    )]
    private static partial Diagnostic CreatePropertyTypeMismatch(
        Location location,
        TypeSymbol type,
        PropertySymbol property,
        TypeSymbol concept
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "'{Type}' is missing a member '{Member}' to satisfy concept '{Concept}'"
    )]
    private static partial Diagnostic CreateMissingMember(
        Location location,
        TypeSymbol type,
        Symbol member,
        TypeSymbol concept
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "'{Type}' {Property} must have a {Kind} accessor to satisfy concept '{Concept}'"
    )]
    private static partial Diagnostic CreateMissingGetter(
        Location location,
        TypeSymbol type,
        string kind,
        PropertySymbol property,
        TypeSymbol concept
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "'{Type}' {Property} must have a set accessor to satisfy concept '{Concept}'"
    )]
    private static partial Diagnostic CreateMissingSetter(
        Location location,
        TypeSymbol type,
        PropertySymbol property,
        TypeSymbol concept
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "'{Type}' {Member} must be public due to implicitly implementing concept '{Concept}'"
    )]
    private static partial Diagnostic CreateImplicitImplementationsMustBePublic(
        Location location,
        TypeSymbol type,
        Symbol member,
        TypeSymbol concept
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "'{Type}' {Property} {Accessor} accessor must be public due to implicitly implementing concept '{Concept}'"
    )]
    private static partial Diagnostic CreateImplicitImplementationsAccessorsMustBePublic(
        Location location,
        TypeSymbol type,
        PropertySymbol property,
        string accessor,
        TypeSymbol concept
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Enum ordinal {Value} is not unique"
    )]
    private static partial Diagnostic CreateEnumOrdinalNotUnique(Location location, ConstantValue value);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Default parameter value must be a constant"
    )]
    private static partial Diagnostic CreateDefaultParameterValueMustBeConstant(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Member '{Type}' is not callable"
    )]
    private static partial DiagnosticInfo CreateNoCallOperatorDefined(Symbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Type '{Type}' is not directly constructible"
    )]
    private static partial DiagnosticInfo CreateNotCreatable(TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Type '{Type}' is not an attribute"
    )]
    private static partial DiagnosticInfo CreateTypeIsNotAttribute(TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Type '{Type}' is not usable at runtime"
    )]
    private static partial DiagnosticInfo CreateTypeIsNotUsableAtRuntime(TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot access protected member '{Member}' via a qualifier of type '{Type}'; the qualifier must be of type '{Required}'"
    )]
    private static partial DiagnosticInfo CreateBadProtectedAccess(Symbol member, TypeSymbol type, TypeSymbol required);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Symbol {Symbol} is inaccessible"
    )]
    private static partial DiagnosticInfo CreateSymbolInaccessible(Symbol symbol);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot access member '{Member}' in a static context"
    )]
    private static partial DiagnosticInfo CreateCannotAccessInstance(Symbol member);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot access static member '{Member}' through instance of type '{Type}'"
    )]
    private static partial DiagnosticInfo CreateStaticAccessThroughInstance(Symbol member, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Unexpected symbol '{Symbol}', expected a '{Expected}'"
    )]
    private static partial DiagnosticInfo CreateInvalidSymbol(Symbol symbol, string expected);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Non-generic {Kind} {Symbol} cannot have type args"
    )]
    private static partial DiagnosticInfo CreateDoesNotHaveGenericParams(string kind, Symbol symbol);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Using generic {Kind} {Symbol} with {Actual} generic arguments, but {Expected} were expected"
    )]
    private static partial DiagnosticInfo CreateWrongNumberOfGenericArgs(
        string kind,
        Symbol symbol,
        int actual,
        int expected
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Symbol of {Kind} '{Symbol}' cannot have generic parameters"
    )]
    private static partial DiagnosticInfo CreateGenericArgumentsNotAllowed(string kind, Symbol symbol);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot create attribute '{Type}' with arguments of types '{Arguments}'"
    )]
    private static partial Diagnostic CreateInvalidNumberOfArgumentsForAttribute(
        Location location,
        TypeSymbol type,
        ImmutableArray<TypeSymbol> arguments
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Argument '{Name}' for attribute '{Type}' is not a constant"
    )]
    private static partial Diagnostic CreateNonConstantAttributeArg(Location location, string name, TypeSymbol type);

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Type '{Type}' has no size")]
    private static partial Diagnostic CreateTypeHasNoSize(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Function does not return a value"
    )]
    private static partial Diagnostic CreateCannotReturnValue(Location location);

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Function must return a value")]
    private static partial Diagnostic CreateStatementMustReturnValue(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "FLabels may only be used on loops"
    )]
    private static partial Diagnostic CreateInvalidUseOfLabel(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Break may only be used inside loops"
    )]
    private static partial Diagnostic CreateInvalidUseOfBreak(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Continue may only be used inside loops"
    )]
    private static partial Diagnostic CreateInvalidUseOfContinue(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot access 'this' in a static context"
    )]
    private static partial Diagnostic CreateInvalidThisAccess(Location location);

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Type '{Type}' cannot be null")]
    private static partial Diagnostic CreateCannotBeNull(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "nary operator not defined for type '{Type}'"
    )]
    private static partial Diagnostic CreateUnaryOperatorUndefined(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Binary operator not defined for types '{Type1}' and '{Type2}'"
    )]
    private static partial Diagnostic CreateBinaryOperatorUndefined(
        Location location,
        TypeSymbol type1,
        TypeSymbol type2
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot assign value to expression"
    )]
    private static partial Diagnostic CreateCannotAssignExpression(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "No compound assignment operator defined for type '{Type}'"
    )]
    private static partial Diagnostic CreateNoCompoundAssignmentOperator(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot dereference a variable length type '{Type}'"
    )]
    private static partial Diagnostic CreateCannotDereferenceVariableLength(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot dereference type '{Type}'"
    )]
    private static partial Diagnostic CreateCannotDereference(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot initialize an array of size {M} with a size of {N}"
    )]
    private static partial Diagnostic CreateIncompatibleCollectionSizes(Location location, ulong m, int n);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot infer type from expression"
    )]
    private static partial Diagnostic CreateCannotInferType(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Type '{Type}' is not default constructible"
    )]
    private static partial Diagnostic CreateNotDefaultConstructible(Location location, TypeSymbol type);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "No conversion exists between type '{FromType}' and type '{ToType}'"
    )]
    private static partial Diagnostic CreateNoConversion(Location location, TypeSymbol fromType, TypeSymbol toType);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Conversion from '{FromType}' to type '{ToType}' is explicit"
    )]
    private static partial Diagnostic CreateConversionIsExplicit(
        Location location,
        TypeSymbol fromType,
        TypeSymbol toType
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Literal value is too big for its type"
    )]
    private static partial Diagnostic CreateLiteralValueTooBig(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Ambiguous overload for argument types {ArgTypes}"
    )]
    private static partial Diagnostic CreateAmbiguousOverloadDefined(
        Location location,
        ImmutableArray<TypeSymbol> argTypes
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "No overload that accepts {ArgCount} arguments"
    )]
    private static partial Diagnostic CreateNoOverloadMatchingArgCount(Location location, int argCount);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Ambiguous overload for argument types {ArgTypes}"
    )]
    private static partial Diagnostic CreateNoOverloadForArgTypes(
        Location location,
        ImmutableArray<TypeSymbol> argTypes
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot call method '{Method}' on receiver"
    )]
    private static partial Diagnostic CreateInvalidReferenceQualification(Location location, FunctionSymbol method);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot substitute {ActualKind} for {ExpectedKind}"
    )]
    private static partial Diagnostic CreateCannotSubstitute(Location location, string actualKind, string expectedKind);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Incorrect number of arguments {Actual}, expected {Expected}"
    )]
    private static partial Diagnostic CreateIncorrectNumberOfArguments(Location location, int actual, int expected);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "All control paths must return a value"
    )]
    private static partial Diagnostic CreateAllPathsMustReturnValue(Location location);

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Unreachable code")]
    private static partial Diagnostic CreateUnreachableCode(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Variable '{Name}' shadows a value from an outer scope"
    )]
    private static partial Diagnostic CreateLocalNameShadowing(Location location, string name);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot take address of a temporary"
    )]
    private static partial Diagnostic CreateCannotTakeAddress(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot take a mutable address of immutable variable {Name}"
    )]
    private static partial Diagnostic CreateCannotTakeMutableAddress(Location location, string name);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot take a mutable address of a temporary when passing to a function"
    )]
    private static partial Diagnostic CreateNoMutableTemporaryRefs(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Variable {Name} is not initialized on all paths"
    )]
    private static partial Diagnostic CreateNotInitializedOnAllPaths(Location location, string name);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Variable '{Name}' is uninitialized"
    )]
    private static partial Diagnostic CreateValueUninitialized(Location location, string name);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot get value from set-only property {Property}"
    )]
    private static partial Diagnostic CreateCannotUseSetOnlyProperty(Location location, PropertySymbol property);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Variable {Name} is not mutable, cannot be reassigned"
    )]
    private static partial Diagnostic CreateCannotReassign(Location location, string name);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot use variable '{Name}' before it is declared"
    )]
    private static partial Diagnostic CreateCannotUseUndeclaredVariable(Location location, string name);

    [DiagnosticDescriptor(DefaultSeverity = DiagnosticSeverity.Error, MessageFormat = "Value may be null")]
    private static partial Diagnostic CreateMayBeNull(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Init statements are only allowed in constructors"
    )]
    private static partial Diagnostic CreateInvalidInitStatement(Location location);

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot initialize property {Property} in init statement, as it does not have a backing field"
    )]
    private static partial Diagnostic CreateCannotInitPropertyInInitStatement(
        Location location,
        PropertySymbol property
    );

    [DiagnosticDescriptor(
        DefaultSeverity = DiagnosticSeverity.Error,
        MessageFormat = "Cannot set value on get-only property {Property}"
    )]
    private static partial Diagnostic CreateCannotUseGetOnlyProperty(Location location, PropertySymbol property);
}
