using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Prism.BoundTree;
using Prism.Compiler.Binding;
using Prism.Compiler.Diagnostics;
using Prism.Diagnostics;
using Prism.Semantic.Symbols;
using Prism.Syntax;
using Singulink.Enums;
using ZLinq;

namespace Prism.Compiler.Symbols.Source;

internal sealed class SourceFunctionSymbol(
    Compilation compilation,
    MemberContainerSymbol containingSymbol,
    FunctionKind kind,
    Location location,
    FunctionDeclarationSyntax syntax,
    BindingContext context
)
    : SourceFunctionSymbolBase(
        compilation,
        containingSymbol,
        syntax,
        MakeModifiers(containingSymbol, syntax, location, kind, context)
    )
{
    public override string Name => Syntax.Identifier.IdentifierName;

    public override string MetadataName
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, ProduceMetadataName(Syntax.SyntaxTree), null);
            return field;
        }
    }

    public override FunctionKind Kind { get; } = kind;

    public new FunctionDeclarationSyntax Syntax => Unsafe.As<FunctionDeclarationSyntax>(base.Syntax);

    protected override Location NameLocation { get; } = location;

    public override bool IsDefaultDefined => false;

    public override bool IsGeneric => Syntax.GenericParameters is not null;

    public override ReceiverQualifier ReceiverQualifier
    {
        get
        {
            var containerType = ContainingType;
            if (containerType is null || Modifiers.HasFlag(DeclarationModifiers.Static))
                return ReceiverQualifier.None;

            return Syntax.RefQualifier?.Kind switch
            {
                null or SyntaxKind.RefKeyword => ReceiverQualifier.Reference,
                SyntaxKind.MutKeyword => ReceiverQualifier.MutableReference,
                SyntaxKind.ValueKeyword => ReceiverQualifier.Value,
                _ => throw new InvalidOperationException("Invalid ref qualifier"),
            };
        }
    }

    protected override TypeSymbol ComputeReturnType(BindingContext context)
    {
        var compilation = DeclaringCompilation;
        Debug.Assert(compilation is not null);

        if (Syntax.ReturnType is null)
        {
            // Omitting the return type just results in void
            return compilation.GetSpecialType(SpecialType.Void);
        }

        var semanticModel = compilation.GetSemanticModel(Syntax.SyntaxTree);
        var binder = semanticModel.GetBinder(Syntax);
        return binder.ResolveType(Syntax.ReturnType.Type, context);
    }

    protected override BoundStatement? GenerateStatementBody(
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var binderFactory = DeclaringCompilation.GetBinderFactory(syntax.SyntaxTree);

        if (Syntax.Body is not null)
        {
            var binder = binderFactory.GetBinder(Syntax.Body);
            return binder.BindStatement(Syntax.Body, ReturnType, context, cancellationToken);
        }

        if (Syntax.ExpressionBody is null)
            return null;

        var expressionBinder = binderFactory.GetBinder(Syntax.ExpressionBody);
        return expressionBinder.BindExpressionBody(Syntax.ExpressionBody, ReturnType, context, cancellationToken);
    }

    protected override ImmutableArray<ParameterSymbol> ComputeParameters(BindingContext context)
    {
        var source = Syntax.Parameters.Parameters;
        return CreateParametersFromSource(source, context);
    }

    public override int Arity => Syntax.GenericParameters?.Parameters.Count ?? 0;

    private enum GenericParamType : byte
    {
        Type,
        Constant,
    }

    protected override ImmutableArray<GenericParameterSymbol> ComputeGenericParameters(BindingContext context)
    {
        if (Syntax.GenericParameters is not { Parameters: var parameters })
        {
            // TODO: We may want to allow this in the future, so long as the containing class is generic for the
            // purposes of supporting partial specialization.
            if (Syntax.Constraints is not null)
            {
                context.ReportDiagnostic(Diagnostic.ConstraintsOnNonGenericDeclaration(Syntax.Constraints.Location));
            }

            return [];
        }

        var genericParameters = parameters
            .AsValueEnumerable()
            .ToFrozenDictionary(
                x => x.Name.IdentifierName,
                x =>
                    x switch
                    {
                        TypeParameterSyntax => GenericParamType.Type,
                        ConstantParameterSyntax => GenericParamType.Constant,
                    }
            );

        var constraints = Syntax.Constraints?.Constraints ?? [];
        var constraintClauses = new Dictionary<string, TypeConstraintClauseSyntax>(constraints.Count);

        var seenInvalidNames = new HashSet<string>();
        foreach (var constraint in constraints)
        {
            if (constraint is not TypeConstraintClauseSyntax typeConstraint)
                continue;

            var name = typeConstraint.Type.IdentifierName;
            if (!genericParameters.TryGetValue(name, out var paramType))
            {
                if (seenInvalidNames.Add(name))
                {
                    context.ReportDiagnostic(Diagnostic.UnresolvedSymbol(typeConstraint.Type.Location, name));
                }
                continue;
            }

            if (paramType != GenericParamType.Type)
            {
                context.ReportDiagnostic(Diagnostic.ConstraintOnConstantParam(typeConstraint.Type.Location, name));
                continue;
            }

            if (!constraintClauses.TryAdd(typeConstraint.Type.IdentifierName, typeConstraint))
            {
                context.ReportDiagnostic(
                    Diagnostic.MultipleConstraintsForTheSameType(typeConstraint.Type.Location, name)
                );
            }
        }

        var result = new GenericParameterSymbol[parameters.Count];

        var seenNames = new HashSet<string>();
        foreach (var (i, parameter) in parameters.AsValueEnumerable().Index())
        {
            GenericParameterSymbol symbol = parameter switch
            {
                TypeParameterSyntax typeParam => new SourceTypeParameterSymbol(
                    DeclaringCompilation,
                    typeParam,
                    constraintClauses.GetValueOrDefault(typeParam.Name.IdentifierName),
                    PublicSymbol,
                    i
                ).PublicSymbol,
                ConstantParameterSyntax constParam => new SourceConstantParameterSymbol(
                    DeclaringCompilation,
                    constParam,
                    PublicSymbol,
                    i
                ).PublicSymbol,
            };
            result[i] = symbol;

            if (!seenNames.Add(symbol.Name))
            {
                context.ReportDiagnostic(Diagnostic.DuplicateDeclaration(symbol.FirstLocation(), symbol.Name));
            }
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(result);
    }

    protected override void SynthesizeAttribute(ImmutableArray<AttributeData>.Builder builder)
    {
        var hasInlineAttribute = false;
        foreach (var attribute in builder)
        {
            var actualType = (NamedTypeSymbol)attribute.Attribute.UnwrapTypeAlias();
            if (actualType.WellKnownAttribute == WellKnownAttribute.Inline)
            {
                hasInlineAttribute = true;
            }
        }

        if (IsGeneric && !hasInlineAttribute)
        {
            AddInlineAttribute(builder);
        }
    }

    private static DeclarationModifiers MakeModifiers(
        MemberContainerSymbol container,
        FunctionDeclarationSyntax syntax,
        Location location,
        FunctionKind kind,
        BindingContext context
    )
    {
        NamedTypeKind? containingTypeKind = container is NamedTypeSymbol type ? type.Kind : null;

        var allowedModifiers = DeclarationModifiers.Extern;
        var defaultAccess = container.GetDefaultMemberVisibility(ref allowedModifiers);

        if (containingTypeKind is not null)
        {
            allowedModifiers |= DeclarationModifiers.Static;

            if (containingTypeKind == NamedTypeKind.Class)
            {
                allowedModifiers |=
                    DeclarationModifiers.Virtual
                    | DeclarationModifiers.Abstract
                    | DeclarationModifiers.Override
                    | DeclarationModifiers.Final;
            }
        }
        else if (kind != FunctionKind.ExplicitImplementation)
        {
            allowedModifiers |= DeclarationModifiers.File;
        }

        if (kind != FunctionKind.ExplicitImplementation)
        {
            allowedModifiers |= DeclarationModifiers.AccessibilityMask;
        }

        var mods = MakeDeclarationModifiers(syntax, location, allowedModifiers, context);
        if (!mods.HasAnyFlag(DeclarationModifiers.AccessibilityMask))
        {
            mods |= defaultAccess;
        }

        return mods;
    }

    private static DeclarationModifiers MakeDeclarationModifiers(
        FunctionDeclarationSyntax syntax,
        Location location,
        DeclarationModifiers allowedModifiers,
        BindingContext context
    )
    {
        var (result, _, _) = DeclarationModifiers.MakeWithDiagnostics(
            syntax.Modifiers,
            DeclarationModifiers.None,
            allowedModifiers,
            location,
            context
        );
        return result;
    }

    protected override void FunctionChecks(BindingContext context)
    {
        var compilation = DeclaringCompilation;
        Debug.Assert(compilation is not null);

        switch (this)
        {
            case { IsExtern: true, Syntax.Body: not null }:
                context.ReportDiagnostic(Diagnostic.ExternFunctionWithBody(Syntax.Location, PublicSymbol));
                break;
            case {
                IsExtern: false,
                Syntax.Body: null,
                PublicSymbol.IsIntrinsic: false,
                ContainingType: not { Kind: NamedTypeKind.Interface or NamedTypeKind.Concept }
            }:
                context.ReportDiagnostic(Diagnostic.FunctionWithoutBody(Syntax.Location, PublicSymbol));
                break;
        }
    }
}
