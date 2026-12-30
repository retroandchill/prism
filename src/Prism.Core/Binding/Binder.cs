using System.Collections.Immutable;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Prism.Binding.Semantics;
using Prism.Binding.Semantics.OverloadResolution;
using Prism.BoundTree;
using Prism.Configuration;
using Prism.Diagnostics;
using Prism.Mappers;
using Prism.Semantic.Constants;
using Prism.Semantic.Conversions;
using Prism.Symbols;
using Prism.Symbols.Error;
using Prism.Symbols.Intermediate;
using Prism.Symbols.Source;
using Prism.Syntax;
using Prism.Utils;
using ZLinq;
using static Prism.Binding.BindingHelpers;
using CharacterConstant = Prism.Semantic.Constants.CharacterConstant;
using ConstantValue = Prism.Semantic.Constants.ConstantValue;
using FloatConstant = Prism.Semantic.Constants.FloatConstant;
using IntegerConstant = Prism.Semantic.Constants.IntegerConstant;

namespace Prism.Binding;

internal abstract class Binder : IOverloadResolutionHost
{
    protected Binder(Compilation compilation)
    {
        Compilation = compilation;
    }

    protected Binder(Binder next, ConversionClassifier? conversionClassifier = null)
    {
        Compilation = next.Compilation;
        Next = next;
        ConversionClassifier = conversionClassifier;
    }

    public Compilation Compilation { get; }

    private Binder? Next { get; }

    public virtual ImmutableArray<VariableSymbol> LocalVariables => [];

    private ConversionClassifier ConversionClassifier
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, new ConversionClassifier(Compilation), null);
            return field;
        }
    }

    public virtual BoundExpression? TryGetImplicitReceiver()
    {
        Debug.Assert(Next is not null);
        return Next.TryGetImplicitReceiver();
    }

    Conversion IOverloadResolutionHost.ClassifyConversion(TypeSymbol source, TypeSymbol target)
    {
        return ConversionClassifier.ClassifyConversion(source, target);
    }

    public virtual Binder? GetBinder(SyntaxNode node)
    {
        Debug.Assert(Next is not null);
        return Next.GetBinder(node);
    }

    public Binder GetRequiredBinder(SyntaxNode node)
    {
        return GetBinder(node) ?? throw new InvalidOperationException("No binder");
    }

    public virtual Symbol? ContainingSymbol
    {
        get
        {
            Debug.Assert(Next is not null);
            return Next.ContainingSymbol;
        }
    }

    private TypeSymbol? ContainingType
    {
        get
        {
            return ContainingSymbol switch
            {
                null => null,
                TypeSymbol t => t,
                var s => s.ContainingType,
            };
        }
    }

    private bool IsLastWithinMember
    {
        get
        {
            var container = ContainingSymbol;
            return container switch
            {
                null or MemberContainerSymbol => true,
                _ => container.ContainingSymbol is MemberContainerSymbol && Next?.ContainingSymbol != container,
            };
        }
    }

    protected virtual bool IsGenericContext
    {
        get
        {
            Debug.Assert(Next is not null);
            return Next.IsGenericContext;
        }
    }

    protected virtual SyntaxNode? ScopeDesignator => null;

    public TypeSymbol ResolveType(TypeSyntax syntax, BindingContext context)
    {
        return syntax switch
        {
            NamedTypeSyntax namedTypeSyntax => ResolveType(namedTypeSyntax, context),
            PredefinedTypeSyntax predefinedTypeSyntax => Compilation.GetSpecialType(
                predefinedTypeSyntax.Keyword.Kind.ToSpecialType()
            ),
            ArrayTypeSyntax arrayTypeSyntax => Compilation.CreateArrayTypeSymbol(
                ResolveType(arrayTypeSyntax.ElementType, context),
                GetArraySize(arrayTypeSyntax, context)
            ),
            ReferenceTypeSyntax referenceTypeSyntax => Compilation.CreateReferenceTypeSymbol(
                ResolveType(referenceTypeSyntax.ReferencedType, context),
                referenceTypeSyntax.MutKeyword is not null
            ),
            NullableTypeSyntax nullableTypeSyntax => Compilation.CreateNullableTypeSymbol(
                ResolveType(nullableTypeSyntax.ElementType, context)
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(syntax)),
        };
    }

    private TypeSymbol ResolveType(
        NamedTypeSyntax syntax,
        BindingContext context,
        LookupConstraints constraints = LookupConstraints.None
    )
    {
        using var result = LookupResult.Get();
        LookupFromSyntax(result, syntax.Identifier, LookupOptions.TypesOnly(constraints), context);
        return RequireType(result, syntax.Identifier, context);
    }

    private ArraySize GetArraySize(ArrayTypeSyntax syntax, BindingContext context)
    {
        if (syntax.Size is null)
            return default;

        var boundSize = BindExpression(
            syntax.Size,
            Compilation.GetSpecialType(SpecialType.USize),
            context,
            CancellationToken.None
        );

        // We want to collapse the creation from the constant expression to avoid having to catch exceptions
        // as control flow. We don't need to emit a diagnostic because the above BindExpression should have taken care
        // of any conversion errors.
        var size = ArraySize.TryCreate(boundSize.ToConstantExpression()) ?? default;

        // If we're not in a generic context, we can't use a bound expression as the size.
        if (size is IUnevaluatedExpression && !IsGenericContext)
        {
            context.Diagnostics?.Add(Diagnostic.NotConstantExpression(syntax.Size.Location, syntax.Size));
        }

        return size;
    }

    private TypeSymbol RequireType(
        LookupResult result,
        NameSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken = default
    )
    {
        if (result.SingleSymbol is TypeSymbol typeSymbol)
        {
            if (!result.IsSingleViable)
            {
                result.AddErrorIfExists(syntax, syntax.UnqualifiedName, context);
            }

            if (typeSymbol is NamedTypeSymbol namedType)
            {
                typeSymbol = TrySubstituteGenericParameters(syntax, namedType, context, cancellationToken);
            }

            return typeSymbol;
        }

        result.AddErrorIfExists(syntax, syntax.UnqualifiedName, context);
        var names = CollectNames(syntax);
        return CreateErrorTypeSymbol(ContainingSymbol, Compilation, CollectionsMarshal.AsSpan(names));
    }

    private VariableSymbol GetLocalVariable(LocalVariableDeclarationSyntax syntax)
    {
        var currentTargetSymbol = ContainingSymbol;
        for (
            var current = this;
            current is not null && current.ContainingSymbol == currentTargetSymbol;
            current = current.Next
        )
        {
            var variable = current
                .LocalVariables.SelectMany(
                    variable => variable.DeclaringSyntaxReferences,
                    (variable, location) => (variable, location)
                )
                .Where(t => t.location.Syntax == syntax)
                .Select(t => t.variable)
                .SingleOrDefault();
            if (variable is not null)
            {
                return variable;
            }
        }

        throw new InvalidOperationException("Unknown variable kind");
    }

    private void LookupFromSyntax(
        LookupResult result,
        NameSyntax syntax,
        LookupOptions options,
        BindingContext context,
        CancellationToken cancellationToken = default
    )
    {
        switch (syntax)
        {
            case SimpleNameSyntax simple:
                LookupFromSimpleName(result, simple, options);
                break;
            case QualifiedNameSyntax qualified:
                LookupFromQualifiedName(result, qualified, options, context, cancellationToken);
                break;
            case GloballyQualifiedNameSyntax qualified:
                LookupFromQualifiedName(result, qualified, options);
                break;
            case PrimitiveQualifiedNameSyntax qualified:
                LookupFromQualifiedName(result, qualified, options);
                break;
        }
    }

    private void LookupUnqualifiedName(LookupResult result, string name, int arity, LookupOptions options)
    {
        Debug.Assert(result.IsClear);

        Binder? binder = null;
        for (var scope = this; scope is not null && !result.IsMultiViable; scope = scope.Next)
        {
            if (binder is not null)
            {
                using var temp = LookupResult.Get();
                scope.LookupLocal(temp, name, arity, options, this);
                result.MergeEqual(temp);
            }
            else
            {
                scope.LookupLocal(result, name, arity, options, this);
                if (!result.IsClear)
                {
                    binder = scope;
                }

                if (options.OnlyConsiders(LookupCandidateKinds.Label) && scope.IsLastWithinMember)
                {
                    break;
                }
            }
        }
    }

    private void LookupQualifiedName(
        LookupResult result,
        SimpleNameSyntax name,
        MemberContainerSymbol container,
        LookupOptions options,
        bool diagnose = true
    )
    {
        LookupQualifiedName(
            result,
            name.UnqualifiedName,
            name.GenericArguments?.Arguments.Count ?? 0,
            container,
            options,
            diagnose
        );
    }

    protected void LookupQualifiedName(
        LookupResult result,
        string name,
        int arity,
        MemberContainerSymbol container,
        LookupOptions options,
        bool diagnose = true
    )
    {
        LookupQualifiedName(result, name, arity, container, options, this, diagnose);
    }

    private static void LookupQualifiedName(
        LookupResult result,
        string name,
        int arity,
        MemberContainerSymbol container,
        LookupOptions options,
        Binder originalBinder,
        bool diagnose = true
    )
    {
        switch (container)
        {
            case NamespaceSymbol ns:
                LookupMembersInNamespace(result, name, arity, ns, options, originalBinder, diagnose);
                break;
            case TypeSymbol type:
                result.AccessThroughType = type;
                LookupMembersInType(result, name, arity, type, options, originalBinder, diagnose);
                break;
        }
    }

    private static void LookupMembersInNamespace(
        LookupResult result,
        string name,
        int arity,
        NamespaceSymbol ns,
        LookupOptions options,
        Binder originalBinder,
        bool diagnose = true
    )
    {
        // ReSharper disable once ForeachCanBePartlyConvertedToQueryUsingAnotherGetEnumerator
        foreach (var member in GetCandidateMembers(ns, name, options))
        {
            var resultOrMember = originalBinder.CheckViability(member, arity, options, null, diagnose);
            result.MergeEqual(resultOrMember);
        }
    }

    private static void LookupMembersInType(
        LookupResult result,
        string name,
        int arity,
        TypeSymbol type,
        LookupOptions options,
        Binder originalBinder,
        bool diagnose = true
    )
    {
        var unwrappedType = type.UnwrapTypeAlias();
        switch (unwrappedType)
        {
            case TypeParameterSymbol typeParam:
                LookupMembersInTypeParameter(result, typeParam, name, arity, options, originalBinder, diagnose);
                break;
            case NamedTypeSymbol { Kind: NamedTypeKind.Interface or NamedTypeKind.Concept } namedType:
                LookupMembersInInterface(result, name, arity, namedType, options, originalBinder, diagnose);
                break;
            default:
                LookupMembersInClass(result, name, arity, type, options, originalBinder, diagnose);
                break;
        }
    }

    private static void LookupMembersInTypeParameter(
        LookupResult result,
        TypeParameterSymbol type,
        string name,
        int arity,
        LookupOptions options,
        Binder originalBinder,
        bool diagnose = true
    )
    {
        LookupMembersInInterfacesWithoutInheritance(
            result,
            type.AllEffectiveInterfaces,
            name,
            arity,
            options,
            originalBinder,
            type,
            diagnose
        );
    }

    private static void LookupMembersInInterface(
        LookupResult result,
        string name,
        int arity,
        NamedTypeSymbol type,
        LookupOptions options,
        Binder originalBinder,
        bool diagnose = true
    )
    {
        Debug.Assert(type.Kind is NamedTypeKind.Interface or NamedTypeKind.Concept);
        LookupMembersWithoutInheritance(result, type, name, arity, options, originalBinder, type, diagnose);

        var considersValueLikeMembers = options.Considers(LookupCandidateKinds.ValueOrCallable);
        var foundNestedTypeInCurrentInterface =
            result.IsSingleViable && Symbol.Equals(result.SingleSymbol.ContainingType, type);
        if (considersValueLikeMembers || !foundNestedTypeInCurrentInterface)
        {
            LookupMembersInInterfacesWithoutInheritance(
                result,
                GetBaseInterfaces(type),
                name,
                arity,
                options,
                originalBinder,
                type,
                diagnose
            );
        }
    }

    private static void LookupMembersInClass(
        LookupResult result,
        string name,
        int arity,
        TypeSymbol type,
        LookupOptions options,
        Binder originalBinder,
        bool diagnose = true
    )
    {
        LookupMembersInClass(result, name, arity, type, type, options, originalBinder, diagnose);
    }

    private static void LookupMembersInClass(
        LookupResult result,
        string name,
        int arity,
        TypeSymbol type,
        TypeSymbol accessThroughType,
        LookupOptions options,
        Binder originalBinder,
        bool diagnose = true
    )
    {
        // ReSharper disable once ForeachCanBePartlyConvertedToQueryUsingAnotherGetEnumerator
        foreach (var member in GetCandidateMembers(type, name, options))
        {
            var resultOrMember = originalBinder.CheckViability(member, arity, options, accessThroughType, diagnose);
            result.MergeEqual(resultOrMember);
        }
    }

    private static void LookupMembersWithoutInheritance(
        LookupResult result,
        TypeSymbol type,
        string name,
        int arity,
        LookupOptions options,
        Binder originalBinder,
        TypeSymbol accessThroughType,
        bool diagnose = true
    )
    {
        // ReSharper disable once ForeachCanBePartlyConvertedToQueryUsingAnotherGetEnumerator
        foreach (var member in GetCandidateMembers(type, name, options))
        {
            var resultOrMember = originalBinder.CheckViability(member, arity, options, accessThroughType, diagnose);
            result.MergeEqual(resultOrMember);
        }
    }

    private static void LookupMembersInInterfacesWithoutInheritance(
        LookupResult result,
        ImmutableArray<TypeSymbol> interfaces,
        string name,
        int arity,
        LookupOptions options,
        Binder originalBinder,
        TypeSymbol accessThroughType,
        bool diagnose = true
    )
    {
        if (interfaces.IsEmpty)
            return;

        using var temp = LookupResult.Get();
        HashSet<TypeSymbol>? seenInterfaces = null;
        if (interfaces.Length > 1)
        {
            seenInterfaces = [];
        }

        foreach (var baseInterface in interfaces)
        {
            if (seenInterfaces?.Add(baseInterface) is false)
                continue;

            LookupMembersWithoutInheritance(
                temp,
                baseInterface,
                name,
                arity,
                options,
                originalBinder,
                accessThroughType,
                diagnose
            );
            MergeHidingLookupResults(result, temp);
            temp.Clear();
        }
    }

    private static ImmutableArray<TypeSymbol> GetBaseInterfaces(NamedTypeSymbol type)
    {
        return type.AllConcepts;
    }

    private static IEnumerable<Symbol> GetCandidateMembers(
        MemberContainerSymbol container,
        string name,
        LookupOptions options
    )
    {
        if (options.Considers(LookupCandidateKinds.Namespace))
        {
            foreach (var ns in container.GetMembers<NamespaceSymbol>(name))
            {
                yield return ns;
            }
        }

        if (options.Considers(LookupCandidateKinds.Type))
        {
            foreach (var type in container.GetMembers<TypeSymbol>(name))
            {
                yield return type;
            }
        }

        if (options.Considers(LookupCandidateKinds.Value))
        {
            foreach (var variable in container.GetMembers<VariableSymbol>(name))
            {
                yield return variable;
            }

            foreach (var length in container.GetMembers<PropertySymbol>(name))
            {
                yield return length;
            }

            foreach (var ordinal in container.GetMembers<EnumOrdinalSymbol>(name))
            {
                yield return ordinal;
            }
        }

        if (!options.Considers(LookupCandidateKinds.Callable))
            yield break;

        foreach (var callable in container.GetMembers<FunctionSymbol>(name))
        {
            yield return callable;
        }
    }

    private static void MergeHidingLookupResults(LookupResult resultHiding, LookupResult resultHidden)
    {
        if (resultHiding.IsMultiViable && resultHidden.IsMultiViable)
        {
            var hidingSymbols = resultHiding.Symbols;
            var hiddenSymbols = resultHidden.Symbols;
            var hidingCount = hidingSymbols.Count;

            outer:
            foreach (var sym in hiddenSymbols)
            {
                var hiddenContainer = sym.ContainingType;
                Debug.Assert(hiddenContainer is not null);

                for (var i = 0; i < hidingCount; i++)
                {
                    var hidingSym = hidingSymbols[i];
                    var hidingContainer = hidingSym.ContainingType;
                    Debug.Assert(hidingContainer is not null);
                    if (hidingContainer.Kind is NamedTypeKind.Interface or NamedTypeKind.Concept)
                    {
                        if (!IsDerivedType(hiddenContainer, hidingContainer))
                        {
                            continue;
                        }
                    }

                    if (!IsOverloadable(hidingSym) || !IsOverloadable(sym))
                    {
                        continue outer;
                    }

                    resultHiding.Symbols.Add(hidingSym);
                }
            }
        }
        else
        {
            resultHiding.MergePrioritized(resultHidden);
        }
    }

    private static bool IsOverloadable(Symbol symbol)
    {
        return symbol is FunctionSymbol or PropertySymbol { IsIndexer: true };
    }

    private static bool IsDerivedType(NamedTypeSymbol baseType, NamedTypeSymbol derivedType)
    {
        Debug.Assert(baseType != derivedType);

        return baseType.Kind is NamedTypeKind.Interface or NamedTypeKind.Concept
            && GetBaseInterfaces(derivedType).Contains(baseType);
    }

    private void LookupFromSimpleName(LookupResult result, SimpleNameSyntax syntax, LookupOptions options)
    {
        LookupUnqualifiedName(result, syntax.UnqualifiedName, syntax.GenericArguments?.Arguments.Count ?? 0, options);
    }

    private void LookupFromQualifiedName(
        LookupResult result,
        QualifiedNameSyntax syntax,
        LookupOptions options,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        Debug.Assert(result.IsClear);
        using var temp = LookupResult.Get();
        LookupFromSyntax(temp, syntax.Left, LookupOptions.NamespacesOrTypesOnly(), context, cancellationToken);
        if (!temp.IsSingleViable)
            return;

        var memberContainer = temp.SingleSymbol as MemberContainerSymbol;
        Debug.Assert(memberContainer is not null);

        if (memberContainer is NamedTypeSymbol namedType)
        {
            memberContainer = TrySubstituteGenericParameters(syntax, namedType, context, cancellationToken);
        }

        LookupQualifiedName(result, syntax.Right, memberContainer, options);
    }

    private NamedTypeSymbol TrySubstituteGenericParameters(
        NameSyntax syntax,
        NamedTypeSymbol namedType,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var genericArguments = BindExplicitGenericArguments(syntax, context, cancellationToken);
        if (genericArguments.Length == 0)
            return namedType;

        var genericParameters = namedType.GenericParameters;
        var builder = genericArguments.ToBuilder();
        if (!CheckGenericParameterMatch(builder, this, genericParameters, genericArguments, context))
            return namedType;

        var typeArity = namedType.Arity;
        for (var i = genericArguments.Length; i < typeArity; i++)
        {
            builder.Add(genericParameters[i]);
        }

        return namedType.Construct(builder.DrainToImmutable());
    }

    private void LookupFromQualifiedName(LookupResult result, GloballyQualifiedNameSyntax syntax, LookupOptions options)
    {
        LookupQualifiedName(result, syntax.Name, Compilation.GlobalNamespace, options);
    }

    private void LookupFromQualifiedName(
        LookupResult result,
        PrimitiveQualifiedNameSyntax syntax,
        LookupOptions options
    )
    {
        var type = syntax.Left.Kind.ToSpecialType();
        LookupQualifiedName(result, syntax.Right, Compilation.GetSpecialType(type), options);
    }

    public SingleLookupResult CheckViability(
        Symbol symbol,
        int arity,
        LookupOptions options,
        TypeSymbol? accessThroughType,
        bool diagnose
    )
    {
        if (
            options.HasConstraints(LookupConstraints.MustNotBeParameter)
            || !IsInScopeOfAssociatedSyntaxTree(symbol)
            || options.HasConstraints(LookupConstraints.MustNotBeInstance)
                && symbol is not TypeSymbol
                && IsInstance(symbol)
        )
        {
            return LookupResult.Empty();
        }

        if (WrongArity(symbol, arity, diagnose, options, out var diagnosticInfo))
        {
            return LookupResult.WrongArity(symbol, diagnosticInfo);
        }

        if (
            options.HasConstraints(LookupConstraints.AttributeTypeOnly)
            && symbol is TypeSymbol { IsAttribute: false } notAttr
        )
        {
            return LookupResult.NotAttributeType(notAttr, diagnose);
        }

        if (
            !options.HasConstraints(LookupConstraints.AttributeTypeOnly)
            && symbol is TypeSymbol { IsAttribute: true } attr
        )
        {
            return LookupResult.NotUsableAtRuntime(attr, diagnose);
        }

        if (
            options.HasConstraints(LookupConstraints.MustBeConstructibleIfType)
            && symbol is TypeSymbol type
            && !IsConstructible(type)
        )
        {
            return LookupResult.NotConstructible(type, diagnose);
        }

        if (options.HasConstraints(LookupConstraints.MustBeInvocableIfMember) && IsNonInvocableMember(symbol))
        {
            return LookupResult.NotInvocable(symbol, diagnose);
        }

        if (
            !IsAccessible(symbol, RefineAccessThroughType(options, accessThroughType), out var inaccessibleViaQualifier)
        )
        {
            if (!diagnose)
            {
                diagnosticInfo = null;
            }
            else if (inaccessibleViaQualifier)
            {
                var containingType = ContainingType;
                Debug.Assert(accessThroughType is not null);
                Debug.Assert(containingType is not null);
                diagnosticInfo = DiagnosticInfo.BadProtectedAccess(symbol, accessThroughType, containingType);
            }
            else
            {
                diagnosticInfo = DiagnosticInfo.SymbolInaccessible(symbol);
            }

            return LookupResult.Inaccessible(symbol, diagnosticInfo);
        }

        if (options.HasConstraints(LookupConstraints.MustBeInstance) && !IsInstance(symbol))
        {
            diagnosticInfo = diagnose ? DiagnosticInfo.CannotAccessInstance(symbol) : null;
            return LookupResult.StaticInstanceMismatch(symbol, diagnosticInfo);
        }

        if (options.HasConstraints(LookupConstraints.MustNotBeInstance) && IsInstance(symbol))
        {
            Debug.Assert(accessThroughType is not null);
            diagnosticInfo = diagnose ? DiagnosticInfo.StaticAccessThroughInstance(symbol, accessThroughType) : null;
            return LookupResult.StaticInstanceMismatch(symbol, diagnosticInfo);
        }

        var candidateKind = symbol.CandidateKinds;
        Debug.Assert(candidateKind != LookupCandidateKinds.None);
        if (options.Accepts(candidateKind))
        {
            return LookupResult.Good(symbol);
        }

        diagnosticInfo = diagnose ? DiagnosticInfo.InvalidSymbol(symbol, candidateKind.ToDisplayString()) : null;
        return LookupResult.WrongKind(symbol, diagnosticInfo);
    }

    private static bool IsInstance(Symbol symbol)
    {
        return symbol switch
        {
            VariableSymbol v => v.IsInstance,
            FunctionSymbol f => f.ReceiverType is not null,
            PropertySymbol p => !p.IsStatic,
            EnumOrdinalSymbol => true,
            _ => false,
        };
    }

    private static bool WrongArity(
        Symbol symbol,
        int arity,
        bool diagnose,
        LookupOptions options,
        out DiagnosticInfo? diagnosticInfo
    )
    {
        switch (symbol)
        {
            case NamedTypeSymbol type:
            {
                var typeArity = type.Arity;
                if (typeArity != arity)
                {
                    if (typeArity == 0)
                    {
                        diagnosticInfo = DiagnosticInfo.DoesNotHaveGenericParams("type", type);
                        return true;
                    }

                    if (typeArity < arity || !options.HasConstraints(LookupConstraints.IncludeLesserArityFunctions))
                    {
                        diagnosticInfo = DiagnosticInfo.WrongNumberOfGenericArgs("type", type, arity, typeArity);
                        return true;
                    }
                }
                break;
            }
            case FunctionSymbol function:
            {
                var functionArity = function.Arity;
                if (functionArity != arity)
                {
                    if (functionArity == 0)
                    {
                        diagnosticInfo = DiagnosticInfo.DoesNotHaveGenericParams("function", function);
                        return true;
                    }

                    if (functionArity < arity || !options.HasConstraints(LookupConstraints.IncludeLesserArityFunctions))
                    {
                        diagnosticInfo = DiagnosticInfo.WrongNumberOfGenericArgs(
                            "function",
                            function,
                            arity,
                            functionArity
                        );
                        return true;
                    }
                }
                break;
            }
            default:
                if (arity != 0)
                {
                    diagnosticInfo = diagnose
                        ? DiagnosticInfo.GenericArgumentsNotAllowed("[FILL ME IN]", symbol)
                        : null;
                    return true;
                }

                break;
        }

        diagnosticInfo = null;
        return false;
    }

    private static bool IsNonInvocableMember(Symbol symbol)
    {
        return symbol is not FunctionSymbol and not TypeSymbol;
    }

    private static bool IsConstructible(TypeSymbol symbol)
    {
        return symbol
            is not NamedTypeSymbol
            {
                Kind: NamedTypeKind.Concept or NamedTypeKind.Attribute or NamedTypeKind.Interface
            };
    }

    private static TypeSymbol? RefineAccessThroughType(LookupOptions options, TypeSymbol? accessThroughType)
    {
        return options.HasConstraints(LookupConstraints.UseBaseReferenceAccessibility) ? null : accessThroughType;
    }

    private bool IsAccessible(Symbol symbol, TypeSymbol? accessThroughType, out bool failedThroughTypeCheck)
    {
        return CheckAccessibility(symbol, accessThroughType, out failedThroughTypeCheck);
    }

    protected virtual bool CheckAccessibility(
        Symbol symbol,
        TypeSymbol? accessThroughType,
        out bool failedThroughTypeCheck
    )
    {
        Debug.Assert(Next is not null);
        return Next.CheckAccessibility(symbol, accessThroughType, out failedThroughTypeCheck);
    }

    private bool IsInScopeOfAssociatedSyntaxTree(Symbol? symbol)
    {
        while (symbol is not null and not { ContainingSymbol: NamespaceSymbol, IsFileLocal: true })
        {
            symbol = symbol.ContainingSymbol;
        }

        if (symbol is null)
        {
            return true;
        }

        if (!ReferenceEquals(symbol.DeclaringCompilation, Compilation))
            return false;

        var designator = ScopeDesignator;
        return designator is not null
            && symbol.DeclaringSyntaxReferences.All(r => ReferenceEquals(r.SyntaxTree, designator.SyntaxTree));
    }

    protected virtual void EnsureLocals()
    {
        Debug.Assert(Next is not null);
        Next.EnsureLocals();
    }

    protected virtual void LookupLocal(
        LookupResult result,
        string name,
        int arity,
        LookupOptions options,
        Binder originalBinder,
        bool diagnose = true
    ) { }

    private LabelSymbol? LookupLoopLabel(string name)
    {
        using var result = LookupResult.Get();
        LookupUnqualifiedName(result, name, 0, LookupOptions.LabelsOnly());
        return result.SingleSymbol as LabelSymbol;
    }

    protected ImmutableArray<NamespaceSymbol> BuildUsingNamespaces(SyntaxList<UsingDirectiveSyntax> usings)
    {
        var result = ImmutableArray.CreateBuilder<NamespaceSymbol>(usings.Count);
        var seen = new HashSet<NamespaceSymbol>(ReferenceEqualityComparer.Instance);
        seen.EnsureCapacity(result.Capacity);

        // ReSharper disable once ForeachCanBePartlyConvertedToQueryUsingAnotherGetEnumerator
        foreach (var directive in usings)
        {
            var resolved = ResolveUsingNamespace(directive.Name);
            if (!seen.Add(resolved))
                continue;

            result.Add(resolved);
        }

        return result.DrainToImmutable();
    }

    private NamespaceSymbol ResolveUsingNamespace(NameSyntax syntax)
    {
        using var diagnostics = DiagnosticBag.Create();
        var names = CollectNames(syntax);
        var current = Compilation.GlobalNamespace;
        var isError = false;
        foreach (var simple in names)
        {
            var name = simple.UnqualifiedName;
            using var result = LookupResult.Get();
            LookupQualifiedName(result, name, 0, current, LookupOptions.NamespacesOnly());
            if (result.IsSingleViable)
            {
                current = (NamespaceSymbol)result.SingleSymbol;
            }
            else
            {
                current = Compilation.CreateErrorNamespaceSymbol(current, name);
                if (isError)
                    continue;
                diagnostics.Add(Diagnostic.UnresolvedSymbol(simple.Location, name));
                isError = true;
            }
        }

        if (isError)
        {
            Compilation.DeclarationDiagnostics.AddRange(diagnostics);
        }

        return current;
    }

    public BoundExpression BindInitializer(
        VariableSymbol variable,
        InitializerSyntax initializer,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        Debug.Assert(!variable.IsLocal);
        return BindInitializer(variable.Type, initializer, context, cancellationToken);
    }

    public BoundExpression BindInitializer(
        TypeSymbol targetType,
        InitializerSyntax initializer,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var expression = BindExpression(initializer.Value, targetType, context, cancellationToken);
        return AddConversionIfNecessary(expression, targetType, context);
    }

    public ImmutableArray<AttributeData> BindAttributes(
        SyntaxList<AttributeListSyntax> attributes,
        BindingContext context,
        CancellationToken cancellationToken = default
    )
    {
        if (attributes.Count == 0)
            return [];

        var builder = ImmutableArray.CreateBuilder<AttributeData>();
        BindAttributes(builder, attributes, context, cancellationToken);
        return builder.DrainToImmutable();
    }

    public void BindAttributes(
        IList<AttributeData> builder,
        SyntaxList<AttributeListSyntax> attributes,
        BindingContext context,
        CancellationToken cancellationToken = default
    )
    {
        foreach (var attribute in attributes.AsValueEnumerable().SelectMany(l => l.Attributes.AsValueEnumerable()))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var resolvedType = ResolveType(attribute.Type, context, LookupConstraints.AttributeTypeOnly);
            if (!resolvedType.IsAttribute)
            {
                continue;
            }

            var attributeType = (NamedTypeSymbol)resolvedType.UnwrapTypeAlias();
            var parameters = attributeType.AttributeParameters;
            var callArguments = GetCallArguments(attribute.Arguments, context, cancellationToken);
            var mappedParameters = ArgumentMapper.TryMapArgumentsToParameters(
                Compilation,
                parameters,
                callArguments,
                attribute.Type
            );

            ImmutableArray<AttributeArgument> attributeParams;
            if (mappedParameters is null)
            {
                var diagnosticArguments = RealizeSpeculativeBindingForDiagnostics(callArguments, context);
                context.Diagnostics?.Add(
                    Diagnostic.InvalidNumberOfArgumentsForAttribute(
                        attribute.Location,
                        attributeType,
                        [.. diagnosticArguments.Select(a => a.Type)]
                    )
                );
                attributeParams = [];
            }
            else
            {
                Debug.Assert(parameters.Length == mappedParameters.Length);
                var arguments = new AttributeArgument[parameters.Length];
                foreach (var (i, param) in parameters.AsValueEnumerable().Index())
                {
                    var arg = mappedParameters[i];
                    var newExpression = ApplySpeculativeBinding(arg, param.Type, context);
                    var converted = AddConversionIfNecessary(newExpression, param.Type, context);
                    if (converted.ConstantValue is { } constant)
                    {
                        arguments[i] = new AttributeArgument(param, constant);
                    }
                    else
                    {
                        arguments[i] = new AttributeArgument(param, new NullConstant());
                        context.Diagnostics?.Add(
                            Diagnostic.NonConstantAttributeArg(arg.Location, param.Name, attributeType)
                        );
                    }
                }

                attributeParams = ImmutableCollectionsMarshal.AsImmutableArray(arguments);
            }

            builder.Add(new AttributeData(attributeType, attributeParams));
        }
    }

    public BoundStatement BindStatement(
        StatementSyntax syntax,
        TypeSymbol returnType,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        return syntax switch
        {
            BlockSyntax blockSyntax => BindBlock(blockSyntax, returnType, context, cancellationToken),
            ExpressionStatementSyntax expressionStatementSyntax => BindExpressionStatement(
                expressionStatementSyntax,
                context,
                cancellationToken
            ),
            ReturnStatementSyntax returnStatementSyntax => BindReturnStatement(
                returnStatementSyntax,
                returnType,
                context,
                cancellationToken
            ),
            VariableDeclarationStatementSyntax variableDeclarationStatementSyntax => BindVariableDeclaration(
                variableDeclarationStatementSyntax,
                context,
                cancellationToken
            ),
            IfStatementSyntax ifStatementSyntax => BindIfStatement(
                ifStatementSyntax,
                returnType,
                context,
                cancellationToken
            ),
            WhileStatementSyntax whileStatementSyntax => BindWhileStatement(
                whileStatementSyntax,
                returnType,
                context,
                cancellationToken
            ),
            LoopStatementSyntax loopStatementSyntax => BindLoopStatement(
                loopStatementSyntax,
                returnType,
                context,
                cancellationToken
            ),
            ForStatementSyntax forStatementSyntax => BindForStatement(
                forStatementSyntax,
                returnType,
                context,
                cancellationToken
            ),
            BreakStatementSyntax breakStatementSyntax => BindBreakStatement(breakStatementSyntax, context),
            ContinueStatementSyntax continueStatementSyntax => BindContinueStatement(continueStatementSyntax, context),
            LabeledStatementSyntax labeledStatementSyntax => BindLabelStatement(
                labeledStatementSyntax,
                returnType,
                context,
                cancellationToken
            ),
            InitStatementSyntax initStatementSyntax => BindInitStatement(
                initStatementSyntax,
                context,
                cancellationToken
            ),
            EmptyStatementSyntax => throw new InvalidOperationException(
                "Empty statement is not allowed in a statement list"
            ),
        };
    }

    public BoundStatement BindExpressionBody(
        ExpressionBodySyntax syntax,
        TypeSymbol returnType,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        if (returnType.IsVoid)
        {
            return new BoundExpressionStatement(
                Compilation,
                syntax,
                BindExpression(syntax.Expression, context, cancellationToken)
            );
        }

        return new BoundReturnStatement(
            Compilation,
            syntax,
            BindExpression(syntax.Expression, returnType, context, cancellationToken)
        );
    }

    private BoundBlock BindBlock(
        BlockSyntax syntax,
        TypeSymbol returnType,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var builder = ImmutableArray.CreateBuilder<BoundStatement>(syntax.Statements.Count);
        var binder = GetRequiredBinder(syntax);
        foreach (
            var statement in syntax
                .Statements.AsValueEnumerable()
                .Where(statement => statement is not EmptyStatementSyntax)
        )
        {
            builder.Add(binder.BindStatement(statement, returnType, context, cancellationToken));
        }

        return new BoundBlock(Compilation, syntax, builder.DrainToImmutable());
    }

    private BoundVariableDeclaration BindVariableDeclaration(
        VariableDeclarationStatementSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var declaration = syntax.Declaration;
        return BindVariableDeclaration(declaration, context, cancellationToken);
    }

    private BoundVariableDeclaration BindVariableDeclaration(
        LocalVariableDeclarationSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        EnsureLocals();
        var variable = GetLocalVariable(syntax);

        var targetType = syntax.Type switch
        {
            { Type: var typeSyntax } => ResolveType(typeSyntax, context),
            null => null,
        };

        var initializer = syntax.Initializer switch
        {
            not null => BindExpression(syntax.Initializer.Value, targetType, context, cancellationToken),
            null => null,
        };

        if (initializer is null)
            return new BoundVariableDeclaration(Compilation, syntax, variable, initializer);

        if (targetType is not null && !targetType.IsConsideredSize)
        {
            initializer = AddConversionIfNecessary(initializer, targetType, context);
        }

        // We can short-circuit a double type computation here
        if (variable is SourceLocalVariableSymbol sourceSymbol)
        {
            sourceSymbol.ForceSetType(initializer.Type);
        }

        return new BoundVariableDeclaration(Compilation, syntax, variable, initializer);
    }

    private BoundExpressionStatement BindExpressionStatement(
        ExpressionStatementSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        return new BoundExpressionStatement(
            Compilation,
            syntax,
            BindExpression(syntax.Expression, context, cancellationToken)
        );
    }

    private BoundReturnStatement BindReturnStatement(
        ReturnStatementSyntax syntax,
        TypeSymbol returnType,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var expression = syntax.Expression switch
        {
            not null => BindExpression(syntax.Expression, returnType, context, cancellationToken),
            null => null,
        };

        if (expression is not null)
        {
            if (returnType.IsVoid)
            {
                context.Diagnostics?.Add(Diagnostic.CannotReturnValue(expression.Location));
            }
            else
            {
                expression = AddConversionIfNecessary(expression, returnType, context);
            }
        }
        else
        {
            if (!returnType.IsVoid)
            {
                context.Diagnostics?.Add(Diagnostic.StatementMustReturnValue(syntax.Location));
            }
        }

        return new BoundReturnStatement(Compilation, syntax, expression);
    }

    private BoundIfStatement BindIfStatement(
        IfStatementSyntax syntax,
        TypeSymbol returnType,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var condition = BindExpression(
            syntax.Condition,
            Compilation.GetSpecialType(SpecialType.Bool),
            context,
            cancellationToken
        );
        var thenStatement = BindBlock(syntax.Block, returnType, context, cancellationToken);
        var elseStatement = syntax.ElseClause switch
        {
            not null => BindStatement(syntax.ElseClause.Statement, returnType, context, cancellationToken),
            null => null,
        };
        return new BoundIfStatement(Compilation, syntax, condition, thenStatement, elseStatement);
    }

    private BoundWhileStatement BindWhileStatement(
        WhileStatementSyntax syntax,
        TypeSymbol returnType,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var binder = GetRequiredBinder(syntax);
        var condition = binder.BindExpression(
            syntax.Condition,
            Compilation.GetSpecialType(SpecialType.Bool),
            context,
            cancellationToken
        );
        var loopBody = binder.BindBlock(syntax.Block, returnType, context, cancellationToken);
        var label = binder.LookupLoopLabel("");
        Debug.Assert(label is not null);
        return new BoundWhileStatement(Compilation, syntax, condition, loopBody, label);
    }

    private BoundLoopStatement BindLoopStatement(
        LoopStatementSyntax syntax,
        TypeSymbol returnType,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var binder = GetRequiredBinder(syntax);
        var loopBody = binder.BindBlock(syntax.Block, returnType, context, cancellationToken);
        var label = binder.LookupLoopLabel("");
        Debug.Assert(label is not null);
        return new BoundLoopStatement(Compilation, syntax, loopBody, label);
    }

    private BoundForStatement BindForStatement(
        ForStatementSyntax syntax,
        TypeSymbol returnType,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var binder = GetRequiredBinder(syntax);
        var variable = syntax.Declaration switch
        {
            not null => binder.BindVariableDeclaration(syntax.Declaration, context, cancellationToken),
            null => null,
        };
        var initializers = syntax
            .Initializers.AsValueEnumerable()
            .Select(e => binder.BindExpression(e, context, cancellationToken))
            .ToImmutableArray();
        var condition = syntax.Condition switch
        {
            not null => binder.BindExpression(
                syntax.Condition,
                Compilation.GetSpecialType(SpecialType.Bool),
                context,
                cancellationToken
            ),
            null => null,
        };

        var incrementors = syntax
            .Incrementors.AsValueEnumerable()
            .Select(e => binder.BindExpression(e, context, cancellationToken))
            .ToImmutableArray();

        var loopBody = binder.BindBlock(syntax.Block, returnType, context, cancellationToken);
        var label = binder.LookupLoopLabel("");
        Debug.Assert(label is not null);
        return new BoundForStatement(
            Compilation,
            syntax,
            variable,
            initializers,
            condition,
            incrementors,
            loopBody,
            label
        );
    }

    private BoundBreakStatement BindBreakStatement(BreakStatementSyntax syntax, BindingContext context)
    {
        var labelName = syntax.Label?.IdentifierName ?? "";
        var label = LookupLoopLabel(labelName);
        if (label is not null)
            return new BoundBreakStatement(Compilation, syntax, label);

        context.Diagnostics?.Add(Diagnostic.InvalidUseOfBreak(syntax.Location));
        var enclosingFunction = ContainingSymbol as FunctionSymbol ?? ErrorFunctionSymbol.Unnamed;
        label = new ErrorLabelSymbol(labelName, enclosingFunction);

        return new BoundBreakStatement(Compilation, syntax, label);
    }

    private BoundContinueStatement BindContinueStatement(ContinueStatementSyntax syntax, BindingContext context)
    {
        var labelName = syntax.Label?.IdentifierName ?? "";
        var label = LookupLoopLabel(labelName);
        if (label is not null)
            return new BoundContinueStatement(Compilation, syntax, label);

        context.Diagnostics?.Add(Diagnostic.InvalidUseOfBreak(syntax.Location));
        var enclosingFunction = ContainingSymbol as FunctionSymbol ?? ErrorFunctionSymbol.Unnamed;
        label = new ErrorLabelSymbol(labelName, enclosingFunction);

        return new BoundContinueStatement(Compilation, syntax, label);
    }

    private BoundStatement BindLabelStatement(
        LabeledStatementSyntax syntax,
        TypeSymbol returnValue,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        if (syntax.Statement is not WhileStatementSyntax and not LoopStatementSyntax and not ForStatementSyntax)
        {
            context.Diagnostics?.Add(Diagnostic.InvalidUseOfLabel(syntax.Identifier.Location));
        }

        return BindStatement(syntax.Statement, returnValue, context, cancellationToken);
    }

    private BoundInitStatement BindInitStatement(
        InitStatementSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        BoundExpression target;
        TypeSymbol containingType;
        if (ContainingSymbol is not FunctionSymbol { Kind: FunctionKind.Constructor })
        {
            context.Diagnostics?.Add(Diagnostic.InvalidInitStatement(syntax.Location));
            target = new BoundBadExpression(Compilation, syntax, ErrorTypeSymbol.Unnamed);
            containingType = target.Type;
        }
        else
        {
            target = AutoDereferenceIfNecessary(TryGetImplicitReceiver().RequireNonNull());
            containingType = ContainingSymbol.ContainingType.RequireNonNull();
        }

        var initializers = syntax.Initializers is not null
            ? BindFieldInitializers(containingType, syntax.Initializers, false, context, cancellationToken)
            : [];
        return new BoundInitStatement(Compilation, syntax, target, initializers);
    }

    public BoundExpression BindExpression(
        ExpressionSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        return BindExpression(syntax, null, context, cancellationToken);
    }

    private BoundExpression BindExpression(
        ExpressionSyntax syntax,
        bool isSpeculative,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        return BindExpression(syntax, null, isSpeculative, context, cancellationToken);
    }

    public BoundExpression BindExpression(
        ExpressionSyntax syntax,
        TypeSymbol? targetType,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        return BindExpression(syntax, targetType, false, context, cancellationToken);
    }

    private BoundExpression BindExpression(
        ExpressionSyntax syntax,
        TypeSymbol? targetType,
        bool isSpeculative,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        return syntax switch
        {
            LiteralExpressionSyntax literal => BindLiteralExpression(literal, targetType, context, isSpeculative),
            NullLiteralExpressionSyntax nullLiteral => BindNullLiteralExpression(nullLiteral, targetType, context),
            ThisExpressionSyntax thisExpression => BindThisExpression(thisExpression, context),
            SizeOfExpressionSyntax sizeOfExpression => BindSizeOfExpression(sizeOfExpression, context),
            IdentifierExpressionSyntax identifier => BindIdentifierExpression(identifier, context, cancellationToken),
            ParenthesizedExpressionSyntax parenthesized => BindExpression(
                parenthesized.Expression,
                targetType,
                context,
                cancellationToken
            ),
            BinaryExpressionSyntax binary => BindBinaryExpression(binary, context, cancellationToken),
            AssignmentExpressionSyntax assignment => BindAssignmentExpression(assignment, context, cancellationToken),
            PrefixExpressionSyntax prefix => BindPrefixExpression(
                prefix,
                targetType,
                isSpeculative,
                context,
                cancellationToken
            ),
            AddressOfExpressionSyntax addressOf => BindAddressOfExpression(addressOf, context, cancellationToken),
            PostfixExpressionSyntax postfix => BindPostfixExpression(postfix, targetType, context, cancellationToken),
            TernaryExpressionSyntax ternary => BindTernaryExpression(
                ternary,
                targetType,
                context,
                isSpeculative,
                cancellationToken
            ),
            InvocationExpressionSyntax invocation => BindInvocationExpression(invocation, context, cancellationToken),
            CastExpressionSyntax cast => BindCastExpression(cast, context, cancellationToken),
            MemberAccessExpressionSyntax memberAccess => BindMemberAccessExpression(
                memberAccess,
                context,
                cancellationToken
            ),
            IndexExpressionSyntax index => BindIndexExpression(index, context, cancellationToken),
            CollectionExpressionSyntax collection => BindCollectionExpression(
                collection,
                targetType,
                isSpeculative,
                context,
                cancellationToken
            ),
            ObjectCreationExpressionSyntax newExpression => BindObjectCreationExpression(
                newExpression,
                context,
                cancellationToken
            ),
            DefaultExpressionSyntax defaultExpression => BindDefaultExpression(
                defaultExpression,
                targetType,
                isSpeculative,
                context
            ),
            FieldExpressionSyntax fieldExpression => BindFieldExpression(fieldExpression),
        };
    }

    private BoundExpression BindLiteralExpression(
        LiteralExpressionSyntax syntax,
        TypeSymbol? returnType,
        BindingContext context,
        bool isSpeculative
    )
    {
        var token = syntax.Value;
        if (isSpeculative)
        {
            Debug.Assert(returnType is null);
            if (token.TryGetValue<IntegerLiteralData>() is { Suffix: IntegerSuffix.None } integerValue)
            {
                var (_, specialType) = EvaluateNumericExpression(
                    integerValue.ToRaw(),
                    null,
                    syntax.Location,
                    BindingContext.Discarded
                );
                return new BoundUnfixedIntegerLiteral(
                    Compilation,
                    syntax,
                    integerValue.ToRaw(),
                    Compilation.GetSpecialType(specialType)
                );
            }

            if (token.TryGetValue<FloatLiteralData>() is { Suffix: FloatSuffix.None } floatingValue)
            {
                var (_, specialType) = EvaluateNumericExpression(
                    floatingValue.ToRaw(),
                    null,
                    syntax.Location,
                    BindingContext.Discarded
                );
                return new BoundUnfixedFloatLiteral(
                    Compilation,
                    syntax,
                    floatingValue.ToRaw(),
                    Compilation.GetSpecialType(specialType)
                );
            }
        }

        var (value, t) = EvaluateConstantExpression(token, returnType, context);
        TypeSymbol type = Compilation.GetSpecialType(t);
        if (type.SpecialType == SpecialType.Str)
        {
            type = Compilation.CreateReferenceTypeSymbol(type);
        }
        return new BoundLiteral(Compilation, syntax, type, value);
    }

    private BoundLiteral BindNullLiteralExpression(
        NullLiteralExpressionSyntax syntax,
        TypeSymbol? returnType,
        BindingContext context
    )
    {
        if (returnType is null)
        {
            return new BoundLiteral(Compilation, syntax, UnboundNullTypeSymbol.Instance, new NullConstant());
        }

        if (returnType is not NullableTypeSymbol)
        {
            context.Diagnostics?.Add(Diagnostic.CannotBeNull(syntax.Location, returnType));
        }

        return new BoundLiteral(Compilation, syntax, returnType, new NullConstant());
    }

    private BoundThisExpression BindThisExpression(ThisExpressionSyntax syntax, BindingContext context)
    {
        if (ContainingSymbol is FunctionSymbol { ReceiverType: { } receiverType })
        {
            return new BoundThisExpression(Compilation, syntax, receiverType);
        }

        context.Diagnostics?.Add(Diagnostic.InvalidThisAccess(syntax.Location));
        return new BoundThisExpression(Compilation, syntax, ErrorTypeSymbol.Unnamed);
    }

    private BoundTypeSize BindSizeOfExpression(SizeOfExpressionSyntax syntax, BindingContext context)
    {
        var targetType = ResolveType(syntax.Type, context);
        if (!targetType.IsConsideredSize)
        {
            context.Diagnostics?.Add(Diagnostic.TypeHasNoSize(syntax.Type.Location, targetType));
        }

        return new BoundTypeSize(Compilation, syntax, targetType);
    }

    private BoundExpression BindIdentifierExpression(
        IdentifierExpressionSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        using var result = LookupResult.Get();
        LookupFromSyntax(result, syntax.Value, LookupOptions.ValuesOnly(), context, cancellationToken);
        if (result.IsSingleViable)
        {
            return CreateBoundIdentifierExpression(syntax, result.AccessThroughType, result.SingleSymbol, context);
        }

        result.AddErrorIfExists(syntax.Value, syntax.Value.UnqualifiedName, context);
        return new BoundBadExpression(Compilation, syntax, ErrorTypeSymbol.Unnamed);
    }

    private BoundExpression CreateBoundIdentifierExpression(
        SyntaxNode syntax,
        TypeSymbol? accessThroughType,
        Symbol symbol,
        BindingContext context
    )
    {
        return symbol switch
        {
            VariableSymbol v => BindVariableAccess(syntax, v, context),
            PropertySymbol p => BindPropertyAccess(syntax, accessThroughType, p, context),
            ParameterSymbol p => new BoundParameterAccess(Compilation, syntax, p),
            EnumOrdinalSymbol o => new BoundLiteral(Compilation, syntax, o.ContainingType.RequireNonNull(), o.Value),
            ConstantParameterSymbol c => new BoundGenericConstant(Compilation, syntax, c),
            _ => throw new InvalidOperationException(
                "We must have added a symbol type that can hold a value that we haven't accounted for yet."
            ),
        };
    }

    private BoundVariableAccess BindVariableAccess(SyntaxNode syntax, VariableSymbol symbol, BindingContext context)
    {
        if (!symbol.IsInstance)
            return new BoundVariableAccess(Compilation, syntax, symbol);

        var receiver = TryGetImplicitReceiver();
        if (receiver is not null)
        {
            return new BoundVariableAccess(Compilation, syntax, AutoDereferenceIfNecessary(receiver), symbol);
        }

        context.Diagnostics?.Add(Diagnostic.InvalidThisAccess(syntax.Location));
        return new BoundVariableAccess(Compilation, syntax, symbol);
    }

    private BoundPropertyAccess BindPropertyAccess(
        SyntaxNode syntax,
        TypeSymbol? accessThroughType,
        PropertySymbol symbol,
        BindingContext context
    )
    {
        if (symbol.IsStatic)
        {
            return new BoundPropertyAccess(
                Compilation,
                syntax,
                symbol,
                accessThroughType,
                symbol.GetMethods.FirstOrDefault(),
                symbol.SetMethod
            );
        }

        var receiver = TryGetImplicitReceiver();
        if (receiver is not null)
        {
            var owner = AutoDereferenceIfNecessary(receiver);
            var (getter, setter) = OverloadResolver.ResolvePropertyAccess(symbol, owner);
            return new BoundPropertyAccess(Compilation, syntax, owner, symbol, accessThroughType, getter, setter);
        }

        context.Diagnostics?.Add(Diagnostic.InvalidThisAccess(syntax.Location));
        return new BoundPropertyAccess(
            Compilation,
            syntax,
            symbol,
            accessThroughType,
            symbol.GetMethods.FirstOrDefault(),
            symbol.SetMethod
        );
    }

    private BoundBinaryOperation BindBinaryExpression(
        BinaryExpressionSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var left = BindExpression(syntax.Left, context, cancellationToken);
        var right = BindExpression(syntax.Right, context, cancellationToken);
        var operation = syntax.Op.Kind.ToBinaryOperation();
        var conversion = ConversionClassifier.ClassifyBinaryOperand(operation, left.Type, right.Type);
        if (conversion is var (leftConversion, rightConversion, commonType))
        {
            left = AddConversionIfNecessary(left, commonType, leftConversion, context);
            right = AddConversionIfNecessary(right, commonType, rightConversion, context);
        }
        else
        {
            context.Diagnostics?.Add(Diagnostic.BinaryOperatorUndefined(syntax.Location, left.Type, right.Type));
        }

        var targetType = operation switch
        {
            BinaryOperation.Addition
            or BinaryOperation.Subtraction
            or BinaryOperation.Multiplication
            or BinaryOperation.Division
            or BinaryOperation.Modulo
            or BinaryOperation.BitwiseAnd
            or BinaryOperation.BitwiseOr
            or BinaryOperation.BitwiseXor
            or BinaryOperation.ShiftLeft
            or BinaryOperation.ShiftRight
            or BinaryOperation.UnsignedShiftRight => conversion?.Type,
            BinaryOperation.LogicalAnd
            or BinaryOperation.LogicalOr
            or BinaryOperation.Equality
            or BinaryOperation.NotEquals
            or BinaryOperation.LessThan
            or BinaryOperation.LessThanOrEquals
            or BinaryOperation.GreaterThan
            or BinaryOperation.GreaterThanOrEquals => Compilation.GetSpecialType(SpecialType.Bool),
            BinaryOperation.ThreeWayComparison => GetThreeWayComparisonType(),
            _ => throw new InvalidOperationException("Unknown binary operation"),
        };

        return new BoundBinaryOperation(
            Compilation,
            syntax,
            targetType ?? ErrorTypeSymbol.Unnamed,
            left,
            right,
            operation
        );

        TypeSymbol GetThreeWayComparisonType()
        {
            var orderingType = Compilation.GetSpecialType(SpecialType.Ordering);

            if (left.Type.SpecialType.IsFloatingPoint)
            {
                return Compilation.CreateNullableTypeSymbol(orderingType);
            }

            return orderingType;
        }
    }

    private BoundAssignmentOperation BindAssignmentExpression(
        AssignmentExpressionSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var assignee = BindExpression(syntax.Left, context, cancellationToken);
        var operation = syntax.Op.Kind.ToAssignmentOperation();
        if (!IsAssignmentValid(assignee.Type, operation))
        {
            context.Diagnostics?.Add(Diagnostic.NoCompoundAssignmentOperator(syntax.Location, assignee.Type));
        }
        else if (!assignee.IsAssignable)
        {
            context.Diagnostics?.Add(Diagnostic.CannotAssignExpression(syntax.Location));
        }

        var assigned = BindExpression(syntax.Right, assignee.Type, context, cancellationToken);
        assigned = AddConversionIfNecessary(assigned, assignee.Type, context);
        return new BoundAssignmentOperation(Compilation, syntax, assignee, assigned, operation);
    }

    private BoundExpression BindPrefixExpression(
        PrefixExpressionSyntax syntax,
        TypeSymbol? returnType,
        bool isSpeculative,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        // ReSharper disable once SwitchStatementMissingSomeEnumCasesNoDefault
        switch (syntax.Op.Kind)
        {
            case SyntaxKind.StarToken:
            {
                var inner = BindExpression(syntax.Operand, context, cancellationToken);
                if (inner.Type is ReferenceTypeSymbol { ReferencedType: var referencedType, IsMutable: var isMutable })
                {
                    if (!referencedType.IsConsideredSize)
                    {
                        context.Diagnostics?.Add(
                            Diagnostic.CannotDereferenceVariableLength(syntax.Operand.Location, referencedType)
                        );
                    }

                    return new BoundDereference(Compilation, syntax, inner, referencedType, isMutable);
                }

                context.Diagnostics?.Add(Diagnostic.CannotDereference(syntax.Operand.Location, inner.Type));
                return new BoundDereference(Compilation, syntax, inner, inner.Type, false);
            }
        }

        var op = syntax.Op.Kind.ToPrefixOperation();

        if (op == UnaryOperation.Negation)
        {
            if (syntax.Operand is LiteralExpressionSyntax literal)
            {
                if (
                    literal.Value.TryGetValue<IntegerLiteralData>() is { Suffix.CanBeSigned: true } intData
                    && returnType?.SpecialType.IsUnsignedInteger is not true
                )
                {
                    var (negated, specialType) = EvaluateNumericExpression(
                        intData.ToRaw(),
                        returnType,
                        syntax.Location,
                        context,
                        true
                    );

                    if (intData.Suffix == IntegerSuffix.None && isSpeculative)
                    {
                        return new BoundUnfixedIntegerLiteral(
                            Compilation,
                            syntax,
                            intData.ToRaw(),
                            Compilation.GetSpecialType(specialType)
                        )
                        {
                            Negated = true,
                        };
                    }

                    return new BoundLiteral(Compilation, syntax, Compilation.GetSpecialType(specialType), negated);
                }

                if (literal.Value.TryGetValue<FloatLiteralData>() is { } floatData)
                {
                    var (negated, specialType) = EvaluateNumericExpression(
                        floatData.ToRaw(),
                        returnType,
                        syntax.Location,
                        context,
                        true
                    );

                    if (floatData.Suffix == FloatSuffix.None && isSpeculative)
                    {
                        return new BoundUnfixedFloatLiteral(
                            Compilation,
                            syntax,
                            floatData.ToRaw(),
                            Compilation.GetSpecialType(specialType)
                        )
                        {
                            Negated = true,
                        };
                    }

                    return new BoundLiteral(Compilation, syntax, Compilation.GetSpecialType(specialType), negated);
                }
            }
        }

        var operand = BindExpression(syntax.Operand, returnType, context, cancellationToken);
        return CreateUnaryOperation(syntax, op, operand, context);
    }

    private BoundAddressOf BindAddressOfExpression(
        AddressOfExpressionSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var inner = BindExpression(syntax.Operand, context, cancellationToken);
        var isMutable = syntax.MutKeyword is not null;
        return new BoundAddressOf(
            Compilation,
            syntax,
            inner,
            Compilation.CreateReferenceTypeSymbol(inner.Type, isMutable),
            isMutable
        );
    }

    private BoundUnaryOperation BindPostfixExpression(
        PostfixExpressionSyntax syntax,
        TypeSymbol? returnType,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var operand = BindExpression(syntax.Operand, returnType, context, cancellationToken);
        var op = syntax.Op.Kind.ToPostfixOperation();
        return CreateUnaryOperation(syntax, op, operand, context);
    }

    private BoundExpression BindTernaryExpression(
        TernaryExpressionSyntax syntax,
        TypeSymbol? returnType,
        BindingContext context,
        bool isSpeculative,
        CancellationToken cancellationToken
    )
    {
        var condition = AddConversionIfNecessary(
            BindExpression(syntax.Condition, context, cancellationToken),
            Compilation.GetSpecialType(SpecialType.Bool),
            context
        );

        if (isSpeculative)
        {
            return BindSpeculativeConditional(syntax, condition, context, cancellationToken);
        }

        return BindRegularConditional(syntax, returnType, condition, context, cancellationToken);
    }

    private BoundSpeculativeConditional BindSpeculativeConditional(
        TernaryExpressionSyntax syntax,
        BoundExpression condition,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var whenTrue = BindExpression(syntax.WhenTrue, true, context, cancellationToken);
        var whenFalse = BindExpression(syntax.WhenFalse, true, context, cancellationToken);

        var returnType = whenTrue.Type == whenFalse.Type ? whenTrue.Type : ErrorTypeSymbol.Unnamed;
        return new BoundSpeculativeConditional(Compilation, syntax, returnType, condition, whenTrue, whenFalse);
    }

    private BoundConditional BindRegularConditional(
        TernaryExpressionSyntax syntax,
        TypeSymbol? returnType,
        BoundExpression condition,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var whenTrue = BindExpression(syntax.WhenTrue, returnType, context, cancellationToken);
        var whenFalse = BindExpression(syntax.WhenFalse, returnType ?? whenTrue.Type, context, cancellationToken);
        return ConstructConditional(syntax, returnType, condition, whenTrue, whenFalse, context);
    }

    private BoundConditional ConstructConditional(
        IBoundSource syntax,
        TypeSymbol? returnType,
        BoundExpression condition,
        BoundExpression whenTrue,
        BoundExpression whenFalse,
        BindingContext context
    )
    {
        if (returnType is not null)
        {
            whenTrue = AddConversionIfNecessary(whenTrue, returnType, context);
            whenFalse = AddConversionIfNecessary(whenFalse, returnType, context);
        }
        else
        {
            whenFalse = AddConversionIfNecessary(whenFalse, whenTrue.Type, context);
            returnType = whenTrue.Type;
        }

        return new BoundConditional(Compilation, syntax, returnType, condition, whenTrue, whenFalse);
    }

    private BoundExpression BindInvocationExpression(
        InvocationExpressionSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        switch (syntax.Callee)
        {
            case IdentifierExpressionSyntax nameSyntax:
            {
                using var overloads = LookupResult.Get();
                LookupFromSyntax(
                    overloads,
                    nameSyntax.Value,
                    LookupOptions.CallableOrConstructible(LookupConstraints.IncludeLesserArityFunctions),
                    context,
                    cancellationToken
                );
                var genericArgs = BindExplicitGenericArguments(nameSyntax.Value, context, cancellationToken);
                if (overloads.IsMultiViable)
                {
                    if (overloads.Symbols is not [NamedTypeSymbol named])
                    {
                        return BindOverloadSet(syntax, overloads, genericArgs, context, cancellationToken);
                    }

                    named = TrySubstituteGenericParameters(nameSyntax.Value, named, context, cancellationToken);

                    using var ctors = LookupResult.Get();
                    LookupQualifiedName(
                        ctors,
                        CommonNames.Ctor,
                        0,
                        named,
                        LookupOptions.CallablesOnly(LookupConstraints.MustBeInstance)
                    );

                    var arguments = GetCallArguments(syntax.Arguments, context, cancellationToken);
                    var (overload, realArgs) = ResolveOverload(ctors, null, [], arguments, syntax, context);

                    return new BoundNewExpression(Compilation, syntax, named, overload, realArgs);
                }

                break;
            }
            case MemberAccessExpressionSyntax access:
            {
                var receiver = AutoDereferenceIfNecessary(
                    BindExpression(access.Expression, context, cancellationToken)
                );
                using var overloads = LookupResult.Get();
                LookupQualifiedName(
                    overloads,
                    access.Name,
                    receiver.Type,
                    LookupOptions.CallablesOnly(LookupConstraints.MustBeInstance)
                );
                var genericArgs = BindExplicitGenericArguments(access.Name, context, cancellationToken);
                if (overloads.IsMultiViable)
                {
                    return BindOverloadSet(syntax, receiver, genericArgs, overloads, context, cancellationToken);
                }

                break;
            }
        }

        var callee = BindExpression(syntax.Callee, context, cancellationToken);

        context.Diagnostics?.Add(Diagnostic.NoCallOperatorDefined(syntax.Callee.Location, callee.Type));

        var unknownArguments = new BoundExpression[syntax.Arguments.Arguments.Count + 1];
        unknownArguments[0] = callee;
        foreach (var (i, argumentSyntax) in syntax.Arguments.Arguments.AsValueEnumerable().Index())
        {
            unknownArguments[i + 1] = BindExpression(argumentSyntax.Value, context, cancellationToken);
        }

        return new BoundInvocation(
            Compilation,
            syntax,
            ErrorFunctionSymbol.Unnamed,
            null,
            null,
            ImmutableCollectionsMarshal.AsImmutableArray(unknownArguments)
        );
    }

    private ImmutableArray<GenericArgument> BindExplicitGenericArguments(
        NameSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        if (syntax.GenericArguments is not { Arguments: var args })
            return [];

        var result = new GenericArgument[args.Count];
        foreach (var (i, arg) in args.AsValueEnumerable().Index())
        {
            result[i] = arg switch
            {
                TypeArgumentSyntax type => ResolveType(type.Type, context),
                ExpressionArgumentSyntax expr => BindExpression(expr.Expression, true, context, cancellationToken),
                IdentifierGenericArgumentSyntax identifier => ResolveAmbiguousIdentifier(identifier.Name),
            };
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(result);

        GenericArgument ResolveAmbiguousIdentifier(NameSyntax name)
        {
            using var lookupResult = LookupResult.Get();
            LookupFromSyntax(lookupResult, name, LookupOptions.TypeOrValue(), context, cancellationToken);
            if (!lookupResult.IsSingleViable)
            {
                return RequireType(lookupResult, name, context, cancellationToken);
            }

            return lookupResult.SingleSymbol switch
            {
                TypeSymbol t => t,
                var s => CreateBoundIdentifierExpression(name, lookupResult.AccessThroughType, s, context),
            };
        }
    }

    private BoundExpression BindOverloadSet(
        InvocationExpressionSyntax syntax,
        LookupResult overloads,
        ImmutableArray<GenericArgument> explicitGenericArgs,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        return BindOverloadSet(syntax, null, explicitGenericArgs, overloads, context, cancellationToken);
    }

    private BoundInvocation BindOverloadSet(
        InvocationExpressionSyntax syntax,
        BoundExpression? receiver,
        ImmutableArray<GenericArgument> explicitGenericArgs,
        LookupResult overloads,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var arguments = GetCallArguments(syntax.Arguments, context, cancellationToken);

        var (overload, realArgs) = ResolveOverload(
            overloads,
            receiver,
            explicitGenericArgs,
            arguments,
            syntax.Callee,
            context
        );
        return new BoundInvocation(Compilation, syntax, overload, overloads.AccessThroughType, receiver, realArgs);
    }

    private ImmutableArray<CallArgument> GetCallArguments(
        ArgumentListSyntax? syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        if (syntax is null)
            return [];

        var arguments = new CallArgument[syntax.Arguments.Count];
        foreach (var (i, argumentSyntax) in syntax.Arguments.AsValueEnumerable().Index())
        {
            arguments[i] = new CallArgument(
                argumentSyntax.Name?.Name.IdentifierName,
                BindExpression(argumentSyntax.Value, true, context, cancellationToken)
            );
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(arguments);
    }

    private BoundExpression BindCastExpression(
        CastExpressionSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var operand = BindExpression(syntax.Operand, context, cancellationToken);
        var targetType = ResolveType(syntax.Type, context);
        return AddConversionIfNecessary(operand, targetType, context, isExplicit: true);
    }

    private BoundExpression BindMemberAccessExpression(
        MemberAccessExpressionSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var owner = AutoDereferenceIfNecessary(BindExpression(syntax.Expression, context, cancellationToken));
        var member = syntax.Name;
        using var result = LookupResult.Get();
        LookupQualifiedName(result, member, owner.Type, LookupOptions.ValuesOnly(LookupConstraints.MustBeInstance));
        if (result.IsSingleViable)
        {
            switch (result.SingleSymbol)
            {
                case VariableSymbol variableSymbol:
                    return new BoundVariableAccess(Compilation, syntax, owner, variableSymbol);
                case PropertySymbol propertySymbol:
                    return CreatePropertyAccess(propertySymbol);
                default:
                    result.AddErrorIfExists(syntax, syntax.Name.UnqualifiedName, context);
                    return new BoundBadExpression(Compilation, syntax, ErrorTypeSymbol.Unnamed);
            }
        }

        result.AddErrorIfExists(syntax.Name, syntax.Name.UnqualifiedName, context);
        return new BoundBadExpression(Compilation, syntax, ErrorTypeSymbol.Unnamed);

        BoundPropertyAccess CreatePropertyAccess(PropertySymbol propertySymbol)
        {
            var (getter, setter) = OverloadResolver.ResolvePropertyAccess(propertySymbol, owner);
            return new BoundPropertyAccess(
                Compilation,
                syntax,
                owner,
                propertySymbol,
                result.AccessThroughType,
                getter,
                setter
            );
        }
    }

    private BoundIndex BindIndexExpression(
        IndexExpressionSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var operand = AutoDereferenceIfNecessary(BindExpression(syntax.Operand, context, cancellationToken));
        var index = BindExpression(syntax.Index, context, cancellationToken);

        TypeSymbol targetType;
        switch (operand.Type)
        {
            case { SpecialType: SpecialType.Str }:
                targetType = Compilation.GetSpecialType(SpecialType.Char);
                index = AddConversionIfNecessary(index, Compilation.GetSpecialType(SpecialType.USize), context);
                break;
            case ArrayTypeSymbol { ElementType: var elementType }:
                targetType = elementType;
                index = AddConversionIfNecessary(index, Compilation.GetSpecialType(SpecialType.USize), context);
                break;
            default:
                targetType = ErrorTypeSymbol.Unnamed;
                break;
        }

        return new BoundIndex(Compilation, syntax, operand, index, targetType);
    }

    private BoundExpression BindCollectionExpression(
        CollectionExpressionSyntax syntax,
        TypeSymbol? targetType,
        bool isSpeculative,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        if (isSpeculative)
        {
            var expressions = syntax
                .Items.AsValueEnumerable()
                .Select(s => BindExpression(s, true, context, cancellationToken))
                .ToImmutableArray();

            TypeSymbol defaultType =
                expressions.Length > 0
                    ? Compilation.CreateArrayTypeSymbol(expressions[0].Type, (ulong)expressions.Length)
                    : ErrorTypeSymbol.Unnamed;

            return new BoundSpeculativeCollectionExpression(Compilation, syntax, expressions, defaultType);
        }
        else
        {
            var elementType = targetType is ArrayTypeSymbol { ElementType: var e } ? e : null;
            var expressions = syntax
                .Items.AsValueEnumerable()
                .Select(s => BindExpression(s, elementType, context, cancellationToken))
                .ToImmutableArray();

            return ConstructCollectionExpression(syntax, targetType, context, expressions);
        }
    }

    private BoundCollectionExpression ConstructCollectionExpression(
        IBoundSource syntax,
        TypeSymbol? targetType,
        BindingContext context,
        ImmutableArray<BoundExpression> expressions
    )
    {
        TypeSymbol collectionType;
        if (targetType is ArrayTypeSymbol arrayType)
        {
            // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
            if (arrayType.Size is null)
            {
                collectionType = Compilation.CreateArrayTypeSymbol(arrayType.ElementType, (ulong)expressions.Length);
            }
            else if (arrayType.Size is ulong s && s != (ulong)expressions.Length)
            {
                context.Diagnostics?.Add(
                    Diagnostic.IncompatibleCollectionSizes(syntax.Location, s, expressions.Length)
                );
                collectionType = Compilation.CreateArrayTypeSymbol(arrayType.ElementType, (ulong)expressions.Length);
            }
            else
            {
                collectionType = arrayType;
            }
        }
        else if (expressions.Length > 0)
        {
            var foundElementType = expressions[0].Type;
            var mutableExpressions = ImmutableCollectionsMarshal.AsArray(expressions);
            Debug.Assert(mutableExpressions is not null);
            for (var i = 1; i < expressions.Length; i++)
            {
                mutableExpressions[i] = AddConversionIfNecessary(mutableExpressions[i], foundElementType, context);
            }

            collectionType = Compilation.CreateArrayTypeSymbol(foundElementType, (ulong)expressions.Length);
        }
        else
        {
            context.Diagnostics?.Add(Diagnostic.CannotInferType(syntax.Location));
            collectionType = ErrorTypeSymbol.Unnamed;
        }

        return new BoundCollectionExpression(Compilation, syntax, collectionType, expressions);
    }

    private BoundExpression BindObjectCreationExpression(
        ObjectCreationExpressionSyntax syntax,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var constructedType = ResolveType(syntax.Type, context);
        using var ctors = LookupResult.Get();
        LookupQualifiedName(ctors, CommonNames.Ctor, 0, constructedType, LookupOptions.CallablesOnly());
        if (!ctors.IsMultiViable)
        {
            ctors.AddErrorIfExists(syntax.Type, syntax.Type.Identifier.UnqualifiedName, context);
            return new BoundBadExpression(Compilation, syntax, constructedType);
        }

        var arguments = GetCallArguments(syntax.Arguments, context, cancellationToken);
        var (overload, realArgs) = ResolveOverload(ctors, null, [], arguments, syntax, context);

        if (syntax.Initializer.Items.Count == 0)
            return new BoundNewExpression(Compilation, syntax, constructedType, overload, realArgs);

        var initializers = BindFieldInitializers(constructedType, syntax.Initializer, true, context, cancellationToken);

        return new BoundNewExpression(Compilation, syntax, constructedType, overload, realArgs, initializers);
    }

    private ImmutableArray<BoundExpression> BindFieldInitializers(
        TypeSymbol constructedType,
        ObjectInitializerSyntax initializer,
        bool allowProperties,
        BindingContext context,
        CancellationToken cancellationToken
    )
    {
        var targetType = (NamedTypeSymbol)constructedType.UnwrapTypeAlias();
        var items = new BoundExpression[initializer.Items.Count];
        foreach (var (i, item) in initializer.Items.AsValueEnumerable().Index())
        {
            using var result = LookupResult.Get();
            LookupQualifiedName(
                result,
                item.Name.IdentifierName,
                0,
                constructedType,
                LookupOptions.ValuesOnly(LookupConstraints.MustBeInstance)
            );
            BoundExpression access;
            TypeSymbol? fieldType;
            if (!result.IsSingleViable)
            {
                result.AddErrorIfExists(item.Name, item.Name.IdentifierName, context);
                access = new BoundVariableAccess(
                    Compilation,
                    item.Name,
                    Compilation.CreateErrorFieldSymbol(targetType, item.Name.IdentifierName)
                );
                fieldType = null;
            }
            else
            {
                access = result.SingleSymbol switch
                {
                    VariableSymbol v => new BoundVariableAccess(Compilation, item.Name, v),
                    PropertySymbol p => BindPropertyInitializer(p, item.Name),
                    _ => new BoundVariableAccess(
                        Compilation,
                        item.Name,
                        Compilation.CreateErrorFieldSymbol(targetType, item.Name.IdentifierName)
                    ),
                };
                fieldType = access.Type;
            }

            var value = BindExpression(item.Value, fieldType, context, cancellationToken);
            items[i] = new BoundAssignmentOperation(Compilation, item, access, value, AssignmentOperation.Simple);
        }

        var initializers = ImmutableCollectionsMarshal.AsImmutableArray(items);
        return initializers;

        BoundExpression BindPropertyInitializer(PropertySymbol property, SyntaxNode syntax)
        {
            if (allowProperties)
            {
                if (property.SetMethod is null)
                {
                    context.Diagnostics?.Add(Diagnostic.CannotUseGetOnlyProperty(syntax.Location, property));
                }

                return BindPropertyAccess(syntax, constructedType, property, context);
            }

            if (property.BackingField is { } backingField)
                return new BoundVariableAccess(Compilation, syntax, backingField);

            context.Diagnostics?.Add(Diagnostic.CannotInitPropertyInInitStatement(syntax.Location, property));
            return BindPropertyAccess(syntax, constructedType, property, context);
        }
    }

    private BoundExpression BindDefaultExpression(
        DefaultExpressionSyntax syntax,
        TypeSymbol? targetType,
        bool isSpeculative,
        BindingContext context
    )
    {
        var isErrorType = false;
        TypeSymbol type;
        if (syntax.Type is not null)
        {
            type = ResolveType(syntax.Type, context);
        }
        else if (targetType is not null)
        {
            type = targetType;
        }
        else if (isSpeculative)
        {
            return new BoundSpeculativeDefaultExpression(Compilation, syntax, UndeterminedObjectTypeSymbol.Instance);
        }
        else
        {
            context.Diagnostics?.Add(Diagnostic.CannotInferType(syntax.Location));
            type = ErrorTypeSymbol.Unnamed;
            isErrorType = true;
        }

        if (!isErrorType && !type.IsDefaultConstructible)
        {
            context.Diagnostics?.Add(Diagnostic.NotDefaultConstructible(syntax.Location, type));
        }

        return new BoundDefaultExpression(Compilation, syntax, type);
    }

    private BoundVariableAccess BindFieldExpression(FieldExpressionSyntax syntax)
    {
        // The field keyword only applies to the bodies of property, and the presence of it, definitionally,
        // makes it so that a field is generated, hence the usage of asserts over softer checks.
        var function = ContainingSymbol as FunctionSymbol;
        Debug.Assert(function is not null);
        var property = function.AssociatedSymbol as PropertySymbol;
        Debug.Assert(property is not null);

        var field = property.BackingField;
        Debug.Assert(field is not null);
        return new BoundVariableAccess(Compilation, syntax, TryGetImplicitReceiver(), field);
    }

    private BoundExpression AddConversionIfNecessary(
        BoundExpression expression,
        TypeSymbol type,
        BindingContext context,
        bool isExplicit = false
    )
    {
        var conversion = ConversionClassifier.ClassifyConversion(expression.Type, type);
        return AddConversionIfNecessary(expression, type, conversion, context, isExplicit);
    }

    private BoundExpression AddConversionIfNecessary(
        BoundExpression expression,
        TypeSymbol type,
        Conversion conversion,
        BindingContext context,
        bool isExplicit = false
    )
    {
        var syntax = expression.Syntax;
        if (!conversion.Exists)
        {
            context.Diagnostics?.Add(Diagnostic.NoConversion(syntax.Location, expression.Type, type));
        }
        else if (!conversion.IsIdentity)
        {
            if (conversion.IsNullToNullable)
            {
                return new BoundLiteral(Compilation, syntax, type, new NullConstant());
            }

            if (!conversion.IsImplicit && !isExplicit)
            {
                context.Diagnostics?.Add(Diagnostic.ConversionIsExplicit(syntax.Location, expression.Type, type));
            }

            return new BoundConversion(Compilation, syntax, type, expression, conversion);
        }

        return expression;
    }

    BoundExpression IOverloadResolutionHost.AddConversion(
        BoundExpression expression,
        TypeSymbol targetType,
        Conversion conversion,
        BindingContext context
    )
    {
        return AddConversionIfNecessary(expression, targetType, conversion, context);
    }

    private BoundExpression AutoDereferenceIfNecessary(BoundExpression expression)
    {
        while (true)
        {
            switch (expression.Type)
            {
                case ReferenceTypeSymbol { ReferencedType: var referenced, IsMutable: var isMutable }:
                    expression = new BoundDereference(
                        Compilation,
                        expression.Syntax,
                        expression,
                        referenced,
                        isMutable
                    );
                    break;
                case NullableTypeSymbol { ElementType: var element }:
                {
                    var conversion = Conversion.UnwrapNullable();
                    expression = new BoundConversion(Compilation, expression.Syntax, element, expression, conversion);
                    break;
                }
                default:
                    return expression;
            }
        }
    }

    private (ConstantValue, SpecialType) EvaluateConstantExpression(
        SyntaxToken token,
        TypeSymbol? returnType,
        BindingContext context
    )
    {
        if (token.TryGetValue<BoolLiteralData>() is { Value: var boolValue })
        {
            return (boolValue, SpecialType.Bool);
        }

        if (token.TryGetValue<IntegerLiteralData>() is { } integerValue)
        {
            return EvaluateNumericExpression(integerValue.ToRaw(), returnType, token.Location, context);
        }

        if (token.TryGetValue<FloatLiteralData>() is { } floatingValue)
        {
            return EvaluateNumericExpression(floatingValue.ToRaw(), returnType, token.Location, context);
        }

        if (token.TryGetValue<CharacterLiteralData>() is { Encoding: var encoding, Value: var value })
        {
            return encoding switch
            {
                CharacterEncoding.Utf8 => (new CharacterConstant((byte)value.Value), SpecialType.Char),
                CharacterEncoding.Utf16 => (new CharacterConstant((char)value.Value), SpecialType.Char16),
                CharacterEncoding.Utf32 => (new CharacterConstant(value), SpecialType.Rune),
                _ => throw new InvalidOperationException("Invalid character encoding"),
            };
        }

        return token.TryGetValue<StringLiteralData>() is { Value: var stringValue }
            ? (stringValue, SpecialType.Str)
            : throw new InvalidOperationException("Invalid literal");
    }

    private (ConstantValue, SpecialType) EvaluateNumericExpression(
        in RawIntegerLiteralData data,
        TypeSymbol? returnType,
        Location location,
        BindingContext context,
        bool isNegative = false
    )
    {
        var targetType = GetIntegerTargetKind(in data, returnType);
        var possiblyNegated = MaybeNegative(data.Value, isNegative);
        if (!possiblyNegated.FitsIn(targetType, Compilation.Settings))
        {
            context.Diagnostics?.Add(Diagnostic.LiteralValueTooBig(location));
        }

        switch (targetType)
        {
            case IntegerTargetKind.I8:
                return (new IntegerConstant((sbyte)possiblyNegated), SpecialType.I8);
            case IntegerTargetKind.I16:
                return (new IntegerConstant((short)possiblyNegated), SpecialType.I16);
            case IntegerTargetKind.I32:
                return (new IntegerConstant((int)possiblyNegated), SpecialType.I32);
            case IntegerTargetKind.I64:
                return (new IntegerConstant((long)possiblyNegated), SpecialType.I64);
            case IntegerTargetKind.I128:
                return (new IntegerConstant((Int128)possiblyNegated), SpecialType.I128);
            case IntegerTargetKind.ISize:
                return (
                    Compilation.Settings.PointerWidth switch
                    {
                        PointerWidth.X32 => new IntegerConstant((int)possiblyNegated),
                        PointerWidth.X64 => new IntegerConstant((long)possiblyNegated),
                        _ => throw new InvalidOperationException("Invalid pointer width"),
                    },
                    SpecialType.ISize
                );
            case IntegerTargetKind.U8:
                ThrowIfNegative(isNegative);
                return (new IntegerConstant((byte)possiblyNegated), SpecialType.U8);
            case IntegerTargetKind.U16:
                ThrowIfNegative(isNegative);
                return (new IntegerConstant((ushort)possiblyNegated), SpecialType.U16);
            case IntegerTargetKind.U32:
                ThrowIfNegative(isNegative);
                return (new IntegerConstant((uint)possiblyNegated), SpecialType.U32);
            case IntegerTargetKind.U64:
                ThrowIfNegative(isNegative);
                return (new IntegerConstant((ulong)possiblyNegated), SpecialType.U64);
            case IntegerTargetKind.U128:
                ThrowIfNegative(isNegative);
                return (new IntegerConstant((UInt128)possiblyNegated), SpecialType.U128);
            case IntegerTargetKind.USize:
                ThrowIfNegative(isNegative);
                return (
                    Compilation.Settings.PointerWidth switch
                    {
                        PointerWidth.X32 => new IntegerConstant((uint)possiblyNegated),
                        PointerWidth.X64 => new IntegerConstant((ulong)possiblyNegated),
                        _ => throw new InvalidOperationException("Invalid pointer width"),
                    },
                    SpecialType.USize
                );
            case IntegerTargetKind.F32:
                return (new FloatConstant((float)possiblyNegated), SpecialType.F32);
            case IntegerTargetKind.F64:
                return (new FloatConstant((double)possiblyNegated), SpecialType.F64);
            case IntegerTargetKind.BestFit:
            {
                if (possiblyNegated.FitsIn<int>())
                    return (new IntegerConstant((int)possiblyNegated), SpecialType.I32);

                if (possiblyNegated.FitsIn<uint>())
                    return (new IntegerConstant((uint)possiblyNegated), SpecialType.U32);

                if (possiblyNegated.FitsIn<long>())
                    return (new IntegerConstant((long)possiblyNegated), SpecialType.I64);

                if (possiblyNegated.FitsIn<ulong>())
                    return (new IntegerConstant((ulong)possiblyNegated), SpecialType.U64);

                return possiblyNegated.FitsIn<Int128>()
                    ? (new IntegerConstant((Int128)possiblyNegated), SpecialType.I128)
                    : (new IntegerConstant((UInt128)possiblyNegated), SpecialType.U128);
            }
            default:
                throw new InvalidOperationException("Invalid target type");
        }
    }

    private static (ConstantValue, SpecialType) EvaluateNumericExpression(
        in RawFloatLiteralData data,
        TypeSymbol? returnType,
        Location location,
        BindingContext context,
        bool isNegative = false
    )
    {
        var target = data.Suffix switch
        {
            FloatSuffix.None => returnType?.SpecialType ?? SpecialType.F64,
            FloatSuffix.F32 => SpecialType.F32,
            FloatSuffix.F64 => SpecialType.F64,
            _ => throw new ArgumentOutOfRangeException(nameof(data), data.Suffix, null),
        };

        switch (target)
        {
            case SpecialType.F32:
                if (float.FitsInFiniteFloatMagnitude(data.Significand, data.Exponent10))
                {
                    context.Diagnostics?.Add(Diagnostic.LiteralValueTooBig(location));
                }

                return (
                    new FloatConstant(float.ParseDecimalFloat(data.Significand, data.Exponent10, isNegative)),
                    SpecialType.F32
                );
            case SpecialType.F64:
                if (double.FitsInFiniteFloatMagnitude(data.Significand, data.Exponent10))
                {
                    context.Diagnostics?.Add(Diagnostic.LiteralValueTooBig(location));
                }

                return (
                    new FloatConstant(double.ParseDecimalFloat(data.Significand, data.Exponent10, isNegative)),
                    SpecialType.F64
                );
            default:
                throw new InvalidOperationException("Invalid target type");
        }
    }

    private static void ThrowIfNegative(bool isNegative)
    {
        if (isNegative)
            throw new InvalidOperationException("Invalid unary operation");
    }

    private static BigInteger MaybeNegative(BigInteger value, bool isNegative)
    {
        return isNegative ? -value : value;
    }

    private BoundUnaryOperation CreateUnaryOperation(
        ExpressionSyntax syntax,
        UnaryOperation operation,
        BoundExpression operand,
        BindingContext context
    )
    {
        var resultType = ConversionClassifier.ClassifyUnaryOperand(operation, operand.Type);
        if (resultType is var (conversion, type))
        {
            operand = AddConversionIfNecessary(operand, type, conversion, context);
        }
        else
        {
            context.Diagnostics?.Add(Diagnostic.UnaryOperatorUndefined(syntax.Location, operand.Type));
        }

        if (operation.IsAssigning && !operand.IsAssignable)
        {
            context.Diagnostics?.Add(Diagnostic.CannotAssignExpression(syntax.Location));
        }

        var finalType = resultType?.Type ?? ErrorTypeSymbol.Unnamed;
        return new BoundUnaryOperation(Compilation, syntax, finalType, operand, operation);
    }

    private static bool IsAssignmentValid(TypeSymbol type, AssignmentOperation operation)
    {
        return operation switch
        {
            AssignmentOperation.Simple => true,
            AssignmentOperation.Addition
            or AssignmentOperation.Subtraction
            or AssignmentOperation.Multiplication
            or AssignmentOperation.Division
            or AssignmentOperation.Modulo => type.SpecialType.IsNumeric,
            AssignmentOperation.BitwiseAnd
            or AssignmentOperation.BitwiseOr
            or AssignmentOperation.BitwiseXor
            or AssignmentOperation.ShiftLeft
            or AssignmentOperation.ShiftRight
            or AssignmentOperation.UnsignedShiftRight => type.SpecialType.IsInteger,
            AssignmentOperation.LogicalAnd or AssignmentOperation.LogicalOr => type.SpecialType == SpecialType.Bool,
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, null),
        };
    }

    private OverloadResolver OverloadResolver
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, new OverloadResolver(this), null);
            return field;
        }
    }

    private ResolvedOverload ResolveOverload(
        LookupResult result,
        BoundExpression? receiver,
        ImmutableArray<GenericArgument> explicitGenericArgs,
        ImmutableArray<CallArgument> arguments,
        SyntaxNode overloadSyntax,
        BindingContext context
    )
    {
        var functions = result.Symbols.AsValueEnumerable().Cast<FunctionSymbol>().ToImmutableArray();
        return OverloadResolver.ResolveInvocation(
            functions,
            receiver,
            explicitGenericArgs,
            arguments,
            overloadSyntax,
            context
        );
    }

    private ImmutableArray<BoundExpression> RealizeSpeculativeBindingForDiagnostics(
        ImmutableArray<CallArgument> arguments,
        BindingContext context
    )
    {
        var realized = new BoundExpression[arguments.Length];
        foreach (var (i, argument) in arguments.AsValueEnumerable().Index())
        {
            realized[i] = ApplySpeculativeBinding(argument.Expression, null, context);
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(realized);
    }

    public BoundExpression ApplySpeculativeBinding(
        BoundExpression expression,
        TypeSymbol? targetType,
        BindingContext context
    )
    {
        return expression is not BoundSpeculativeExpression speculative
            ? expression
            : ApplySpeculativeBinding(speculative, targetType, context);
    }

    private BoundExpression ApplySpeculativeBinding(
        BoundSpeculativeExpression expression,
        TypeSymbol? targetType,
        BindingContext context
    )
    {
        return expression switch
        {
            BoundUnfixedIntegerLiteral { Data: var integerLiteral, Negated: var negated } => ApplyNumericBinding(
                expression,
                targetType,
                context,
                integerLiteral,
                negated
            ),
            BoundUnfixedFloatLiteral { Data: var floatLiteral, Negated: var negated } => ApplyNumericBinding(
                expression,
                targetType,
                context,
                floatLiteral,
                negated
            ),
            BoundSpeculativeConditional conditional => ApplySpeculativeConditional(conditional, targetType, context),
            BoundSpeculativeCollectionExpression collectionExpression => ApplySpeculativeCollectionExpression(
                collectionExpression,
                targetType,
                context
            ),
            BoundSpeculativeDefaultExpression defaultExpression => ApplySpeculativeDefaultExpression(
                defaultExpression,
                targetType,
                context
            ),
        };
    }

    private BoundLiteral ApplyNumericBinding(
        BoundSpeculativeExpression expression,
        TypeSymbol? targetType,
        BindingContext context,
        RawFloatLiteralData floatLiteral,
        bool negated
    )
    {
        var (constant, specialType) = EvaluateNumericExpression(
            in floatLiteral,
            targetType,
            expression.Location,
            context,
            negated
        );
        var type = Compilation.GetSpecialType(specialType);
        return new BoundLiteral(Compilation, expression.Syntax, type, constant);
    }

    private BoundLiteral ApplyNumericBinding(
        BoundSpeculativeExpression expression,
        TypeSymbol? targetType,
        BindingContext context,
        RawIntegerLiteralData integerLiteral,
        bool negated
    )
    {
        var (constant, specialType) = EvaluateNumericExpression(
            in integerLiteral,
            targetType,
            expression.Location,
            context,
            negated
        );
        var type = Compilation.GetSpecialType(specialType);
        return new BoundLiteral(Compilation, expression.Syntax, type, constant);
    }

    private BoundConditional ApplySpeculativeConditional(
        BoundSpeculativeConditional conditional,
        TypeSymbol? targetType,
        BindingContext context
    )
    {
        var whenTrue = ApplySpeculativeBinding(conditional.WhenTrue, targetType, context);
        var whenFalse = ApplySpeculativeBinding(conditional.WhenFalse, targetType, context);
        return ConstructConditional(
            conditional.Syntax,
            targetType,
            conditional.Condition,
            whenTrue,
            whenFalse,
            context
        );
    }

    private BoundCollectionExpression ApplySpeculativeCollectionExpression(
        BoundSpeculativeCollectionExpression collection,
        TypeSymbol? targetType,
        BindingContext context
    )
    {
        var elementType = targetType is ArrayTypeSymbol { ElementType: var e } ? e : null;
        var arguments = MaterializedArguments(collection.Expressions, elementType, context);
        return ConstructCollectionExpression(collection.Syntax, targetType, context, arguments);
    }

    private BoundDefaultExpression ApplySpeculativeDefaultExpression(
        BoundSpeculativeDefaultExpression expression,
        TypeSymbol? targetType,
        BindingContext context
    )
    {
        if (targetType is not null && !targetType.IsDefaultConstructible)
        {
            context.Diagnostics?.Add(Diagnostic.NotDefaultConstructible(expression.Location, targetType));
        }

        return new BoundDefaultExpression(Compilation, expression.Syntax, targetType ?? expression.DefaultType);
    }

    private ImmutableArray<BoundExpression> MaterializedArguments(
        ImmutableArray<BoundExpression> arguments,
        TypeSymbol? targetType,
        BindingContext context
    )
    {
        BoundExpression[]? remappedArgs = null;
        foreach (var (i, argument) in arguments.AsValueEnumerable().Index())
        {
            if (argument is not BoundSpeculativeExpression speculative)
            {
                continue;
            }

            var newExpression = ApplySpeculativeBinding(speculative, targetType, context);

            if (remappedArgs is null)
            {
                remappedArgs = new BoundExpression[arguments.Length];
                arguments.CopyTo(remappedArgs);
            }

            remappedArgs[i] = newExpression;
        }

        return remappedArgs is not null ? ImmutableCollectionsMarshal.AsImmutableArray(remappedArgs) : arguments;
    }
}
