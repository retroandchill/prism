using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Prism.Compiler.Binding;
using Prism.Compiler.Diagnostics;
using Prism.Compiler.Semantic;
using Prism.Compiler.Symbols.Synthesized;
using Prism.Diagnostics;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;
using Prism.Text;
using Prism.Utils;
using Singulink.Enums;
using ZLinq;

namespace Prism.Compiler.Symbols.Source;

internal abstract class SourcePropertySymbolBase
    : SourceSyntaxSymbol,
        IPropertySymbolData,
        IAttributeHolderSymbolData<PropertyWellKnownAttributeData>,
        ICompletableSymbolData,
        IVisibilityGuardedSymbolData
{
    private sealed record AssociatedSymbols(
        ImmutableArray<FunctionSymbol> Getters,
        FunctionSymbol? Setter,
        VariableSymbol? BackingField
    );

    private readonly DeclarationModifiers _modifiers;
    private ImmutableArray<AttributeData> _attributes;
    private SymbolCompletionState _completionState;
    private ThreeState _isReadOnly;
    private ThreeState _isWriteOnly;

    protected SourcePropertySymbolBase(
        Compilation declaringCompilation,
        MemberContainerSymbol containingSymbol,
        PropertyDeclarationBaseSyntax syntax,
        Location location,
        BindingContext context
    )
        : base(declaringCompilation, syntax)
    {
        _modifiers = MakeModifiers(containingSymbol, syntax, location, false, context);
        ContainingMemberContainer = containingSymbol;
        NameLocation = location;
        PublicSymbol = new PropertySymbol(this);
        declaringCompilation.CacheSymbol(syntax, PublicSymbol);
    }

    public new PropertySymbol PublicSymbol
    {
        get => Unsafe.As<PropertySymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }

    public DeclaredVisibility DeclaredVisibility => DeclaredVisibility.FromDeclarationModifiers(_modifiers);

    public bool IsFileLocal => _modifiers.HasFlag(DeclarationModifiers.File);

    public bool IsStatic =>
        _modifiers.HasFlag(DeclarationModifiers.Static) || ContainingMemberContainer is NamespaceSymbol;

    protected sealed override Location NameLocation { get; }

    public sealed override Symbol ContainingSymbol => ContainingMemberContainer;
    public sealed override MemberContainerSymbol ContainingMemberContainer { get; }

    public ImmutableArray<AttributeData> GetAttributes()
    {
        return LazySymbols.LazyCompute(
            ref _attributes,
            this,
            static (@this, context) => @this.ComputeAttributes(context),
            static (@this, context) =>
            {
                @this.AddDeclarationDiagnostics(context);
                @this._completionState.MarkPartComplete(CompletionPart.Attributes);
            }
        );
    }

    private ImmutableArray<AttributeData> ComputeAttributes(BindingContext context)
    {
        var compilation = DeclaringCompilation;
        Debug.Assert(compilation is not null);
        var semanticModel = compilation.GetSemanticModel(Syntax.SyntaxTree);
        var binder = semanticModel.GetBinder(Syntax);
        return binder.BindAttributes(Syntax.Attributes, context);
    }

    protected new PropertyDeclarationBaseSyntax Syntax => Unsafe.As<PropertyDeclarationBaseSyntax>(base.Syntax);
    ValueSymbol IValueSymbolData.PublicSymbol => PublicSymbol;

    public TypeSymbol Type
    {
        get
        {
            return LazySymbols.LazyCompute(
                ref field,
                this,
                static (@this, context) => @this.ComputeType(context),
                static (@this, context) =>
                {
                    @this.AddDeclarationDiagnostics(context);
                    @this._completionState.MarkPartComplete(CompletionPart.Type);
                }
            );
        }
    }

    private TypeSymbol ComputeType(BindingContext context)
    {
        var compilation = DeclaringCompilation;
        Debug.Assert(compilation is not null);
        var semanticModel = compilation.GetSemanticModel(Syntax.SyntaxTree);
        var binder = semanticModel.GetBinder(Syntax);
        return binder.ResolveType(Syntax.Type.Type, context);
    }

    public bool IsMutable => !IsReadOnly;

    public bool IsReadOnly
    {
        get { return LazyComputation.LazyCompute(ref _isReadOnly, this, static t => t.ComputeIsReadOnly()); }
    }

    private bool ComputeIsReadOnly()
    {
        if (Syntax.ExpressionBody is not null)
            return true;

        Debug.Assert(Syntax.AccessorList is not null);
        return Syntax.AccessorList.Accessors.AsValueEnumerable().All(a => a.Keyword.Kind != SyntaxKind.SetKeyword);
    }

    public bool IsWriteOnly
    {
        get { return LazyComputation.LazyCompute(ref _isWriteOnly, this, static t => t.ComputeIsWriteOnly()); }
    }

    private bool ComputeIsWriteOnly()
    {
        if (Syntax.ExpressionBody is not null)
            return false;

        Debug.Assert(Syntax.AccessorList is not null);
        return Syntax.AccessorList.Accessors.AsValueEnumerable().All(a => a.Keyword.Kind == SyntaxKind.SetKeyword);
    }

    public abstract bool IsIndexer { get; }
    public abstract ImmutableArray<ParameterSymbol> Parameters { get; }

    private AssociatedSymbols AccessorsAndBackingField
    {
        get
        {
            return LazySymbols.LazyCompute(
                ref field,
                this,
                static (@this, context) => @this.ComputeAccessorsAndBackingField(context),
                static (@this, context) =>
                {
                    @this.AddDeclarationDiagnostics(context);
                    @this._completionState.MarkPartComplete(CompletionPart.Members);
                }
            );
        }
    }

    private AssociatedSymbols ComputeAccessorsAndBackingField(BindingContext context)
    {
        ImmutableArray<FunctionSymbol> getters;
        FunctionSymbol? setter;
        if (Syntax.ExpressionBody is not null)
        {
            getters =
            [
                new SourcePropertyAccessorSymbol(
                    DeclaringCompilation,
                    GetterName(),
                    NameLocation,
                    PublicSymbol,
                    _modifiers,
                    Syntax
                ).PublicSymbol,
            ];
            setter = null;
        }
        else
        {
            Debug.Assert(Syntax.AccessorList is not null);
            string? getterName = null;
            string? setterName = null;
            ImmutableArray<FunctionSymbol>.Builder? getterBuilder = null;
            var createdAccessors = new HashSet<AccessorKind>();
            setter = null;
            foreach (var accessor in Syntax.AccessorList.Accessors)
            {
                var accessorKind = accessor.Keyword.Kind switch
                {
                    SyntaxKind.GetKeyword => accessor.RefQualifier?.Kind switch
                    {
                        null => AccessorKind.GetValue,
                        SyntaxKind.RefKeyword => AccessorKind.GetRef,
                        SyntaxKind.MutKeyword => AccessorKind.GetMut,
                        _ => throw new InvalidOperationException("Unexpected ref qualifier"),
                    },
                    SyntaxKind.TakeKeyword => AccessorKind.Take,
                    SyntaxKind.SetKeyword => AccessorKind.Set,
                    // Fallback for when erroneous code is encountered
                    _ => AccessorKind.GetValue,
                };

                string name;
                if (accessorKind == AccessorKind.Set)
                {
                    setterName ??= $"<set>_{Name}";
                    name = setterName;
                }
                else
                {
                    getterName ??= GetterName();
                    name = getterName;
                }
                if (!createdAccessors.Add(accessorKind))
                {
                    // If we see a duplicate accessor declaration, report a diagnostic and don't create the symbol.
                    // This means any body diagnostics will not be reported for the extra declarations, but that
                    // is fine, as it's erroneous anyways.
                    context.ReportDiagnostic(
                        Diagnostic.DuplicateAccessorDeclaration(GetAccessorNameLocation(accessor))
                    );
                    continue;
                }

                var location = GetAccessorNameLocation(accessor);
                var symbolData = new SourcePropertyAccessorSymbol(
                    DeclaringCompilation,
                    name,
                    accessorKind,
                    PublicSymbol,
                    location,
                    _modifiers,
                    accessor,
                    context
                );
                if (accessorKind == AccessorKind.Set)
                {
                    setter = symbolData.PublicSymbol;
                }
                else
                {
                    getterBuilder ??= ImmutableArray.CreateBuilder<FunctionSymbol>(Syntax.AccessorList.Accessors.Count);
                    getterBuilder.Add(symbolData.PublicSymbol);
                }
            }

            getters = getterBuilder?.DrainToImmutable() ?? [];
        }

        return new AssociatedSymbols(getters, setter, CreateBackingField());

        string GetterName() => $"<get>_{Name}";
    }

    private static Location GetAccessorNameLocation(AccessorDeclarationSyntax accessor)
    {
        if (accessor.RefQualifier is not { } qualifier)
            return accessor.Keyword.Location;

        return new SourceLocation(
            accessor.SyntaxTree,
            TextSpan.FromBounds(accessor.Keyword.Span.Start, qualifier.Span.End)
        );
    }

    private VariableSymbol? CreateBackingField()
    {
        // If this is an intrinsic property, we don't need a backing field, as it lacks a body, but it also relies on
        // the compiler to generate a special instruction, rather than access a field.
        if (!GeneratesBackingField || ShouldSkipBackingField())
            return null;

        bool needsBackingField;
        if (Syntax.ExpressionBody is not null)
        {
            needsBackingField = ScanForFieldExpression(Syntax.ExpressionBody.Expression);
        }
        else
        {
            Debug.Assert(Syntax.AccessorList is not null);
            needsBackingField = Syntax.AccessorList.Accessors.AsValueEnumerable().Any(CheckAccessor);
        }

        return needsBackingField ? new SynthesizedBackingField(DeclaringCompilation, PublicSymbol).PublicSymbol : null;

        static bool ScanForFieldExpression(SyntaxNode node)
        {
            return node.ChildNodesAndTokens().AsValueEnumerable().Any(x => x.Kind == SyntaxKind.FieldExpression);
        }

        static bool CheckAccessor(AccessorDeclarationSyntax accessor)
        {
            if (accessor.ExpressionBody is not null)
            {
                return ScanForFieldExpression(accessor.ExpressionBody.Expression);
            }

            // If there is no body defined, then it is an automatic property which requires a backing field
            return accessor.Body is null || ScanForFieldExpression(accessor.Body);
        }
    }

    private bool ShouldSkipBackingField()
    {
        return WellKnownAttributeData.IntrinsicKind != IntrinsicProperty.None;
    }

    private static DeclarationModifiers MakeModifiers(
        MemberContainerSymbol container,
        PropertyDeclarationBaseSyntax syntax,
        Location location,
        bool isExplicitImplementation,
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
        else if (!isExplicitImplementation)
        {
            allowedModifiers |= DeclarationModifiers.File;
        }

        if (!isExplicitImplementation)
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
        PropertyDeclarationBaseSyntax syntax,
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

    public ImmutableArray<FunctionSymbol> GetMethods => AccessorsAndBackingField.Getters;

    public FunctionSymbol? SetMethod => AccessorsAndBackingField.Setter;

    protected abstract bool GeneratesBackingField { get; }

    public VariableSymbol? BackingField => AccessorsAndBackingField.BackingField;
    public abstract bool HasInitializer { get; }

    public PropertyWellKnownAttributeData WellKnownAttributeData =>
        LazyComputation.LazyCompute(
            ref field,
            PublicSymbol,
            WellKnownAttributeDataBuilder.BuildPropertyWellKnownAttributeData
        );

    private void LazyPropertyChecks()
    {
        if (_completionState.IsComplete(CompletionPart.FinishChecks))
            return;

        if (!_completionState.MarkPartComplete(CompletionPart.StartChecks))
            return;

        using var context = BindingContext.Create();
        try
        {
            PrimaryPropertyChecks(context);
            AdditionalPropertyChecks(context);
            AddDeclarationDiagnostics(context);
        }
        finally
        {
            _completionState.MarkPartComplete(CompletionPart.FinishChecks);
        }
    }

    private void PrimaryPropertyChecks(BindingContext context)
    {
        FunctionSymbol? getOrGetRef = null;
        foreach (var getter in GetMethods)
        {
            if (getter.Kind is FunctionKind.PropertyGet or FunctionKind.PropertyGetRef)
            {
                if (getOrGetRef is not null)
                {
                    context.ReportDiagnostic(
                        Diagnostic.GetAndGetRefAreMutuallyExclusive(
                            getOrGetRef.FirstLocation(),
                            [.. getOrGetRef.Locations.AsSpan()[1..], .. getter.Locations]
                        )
                    );
                }
                else
                {
                    getOrGetRef = getter;
                }
            }
            else if (IsStatic)
            {
                context.ReportDiagnostic(
                    Diagnostic.GetMutAndTakeAreNotValidOnStatics(getter.FirstLocation(), getter.Locations[1..])
                );
            }
        }
    }

    protected abstract void AdditionalPropertyChecks(BindingContext context);

    public void ForceComplete(SourceLocation? location, Predicate<Symbol>? filter, CancellationToken cancellationToken)
    {
        if (filter?.Invoke(PublicSymbol) == false)
            return;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var incompletePart = _completionState.NextIncompletePart;
            switch (incompletePart)
            {
                case CompletionPart.Attributes:
                    _ = GetAttributes();
                    break;
                case CompletionPart.Type:
                    _ = Type;
                    break;
                case CompletionPart.Members:
                    _ = AccessorsAndBackingField;
                    break;
                case CompletionPart.StartChecks or CompletionPart.FinishChecks:
                    LazyPropertyChecks();
                    break;
                case CompletionPart.MembersCompleted:
                    if (_completionState.IsComplete(CompletionPart.MembersCompleted))
                        continue;

                    foreach (var method in GetMethods)
                    {
                        method.ForceComplete(location, filter, cancellationToken);
                    }

                    SetMethod?.ForceComplete(location, filter, cancellationToken);
                    BackingField?.ForceComplete(location, filter, cancellationToken);

                    _completionState.MarkPartComplete(CompletionPart.MembersCompleted);
                    break;
                case CompletionPart.None:
                    return;
                default:
                    _completionState.MarkPartComplete(CompletionPart.All & ~CompletionPart.PropertyAll);
                    break;
            }

            _completionState.WaitPartComplete(incompletePart, cancellationToken);
        }
    }

    public bool IsComplete(CompletionPart part)
    {
        return _completionState.IsComplete(part);
    }
}
