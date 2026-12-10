using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Prism.BoundTree;
using Prism.BoundTree.Symbols;
using Prism.Compiler.Binding;
using Prism.Compiler.FlowAnalysis;
using Prism.Compiler.Semantic;
using Prism.Diagnostics;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;
using Prism.Utils;
using ZLinq;

namespace Prism.Compiler.Symbols.Source;

internal closed class SourceFunctionSymbolBase
    : SourceSyntaxSymbol,
        IBoundFunctionSymbolData,
        IAttributeHolderSymbolData<FunctionWellKnownAttributeData>,
        IVisibilityGuardedSymbolData,
        ICompletableSymbolData,
        IGenericSymbolData<FunctionSymbol>
{
    private SymbolCompletionState _completionState;
    protected DeclarationModifiers Modifiers { get; }
    private ImmutableArray<AttributeData> _attributes;
    private BoundFunctionBody? _boundBody;
    private PublicationOnlyValue<TypeSymbol?> _receiverType;

    internal SourceFunctionSymbolBase(
        Compilation compilation,
        MemberContainerSymbol containingSymbol,
        DeclarationSyntax syntax,
        bool cacheSymbol = true
    )
        : base(compilation, syntax)
    {
        ContainingMemberContainer = containingSymbol;
        Modifiers = DeclarationModifiers.MakeModifiers(containingSymbol, syntax.Modifiers);

        PublicSymbol = new FunctionSymbol(this);
        if (cacheSymbol)
        {
            DeclaringCompilation.CacheSymbol(syntax, PublicSymbol);
        }
    }

    public new FunctionSymbol PublicSymbol
    {
        get => Unsafe.As<FunctionSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }

    public FunctionSymbol Construct(params ImmutableArray<GenericArgument> genericArguments)
    {
        return SymbolConstruction.Construct(PublicSymbol, genericArguments);
    }

    public abstract FunctionKind Kind { get; }

    public sealed override Symbol ContainingSymbol => ContainingMemberContainer;

    public sealed override MemberContainerSymbol ContainingMemberContainer { get; }

    protected new DeclarationSyntax Syntax => Unsafe.As<DeclarationSyntax>(base.Syntax);

    public DeclaredVisibility DeclaredVisibility => DeclaredVisibility.FromDeclarationModifiers(Modifiers);
    public bool IsFileLocal => Modifiers.HasFlag(DeclarationModifiers.File);

    public abstract bool IsDefaultDefined { get; }

    public TypeSymbol ReturnType
    {
        get
        {
            if (field is not null)
                return field;

            using var context = BindingContext.Create();
            if (Interlocked.CompareExchange(ref field, ComputeReturnType(context), null) is not null)
                return field;

            AddDeclarationDiagnostics(context);
            _completionState.MarkPartComplete(CompletionPart.Type);
            return field;
        }
    }

    public abstract ReceiverQualifier ReceiverQualifier { get; }

    protected abstract TypeSymbol ComputeReturnType(BindingContext context);

    public TypeSymbol? ReceiverType
    {
        get { return _receiverType.GetOrInitialize(this, static @this => @this.ComputeReceiverType()); }
    }

    private TypeSymbol? ComputeReceiverType()
    {
        return ReceiverQualifier switch
        {
            ReceiverQualifier.None => null,
            ReceiverQualifier.Value => ContainingType.RequireNonNull(),
            ReceiverQualifier.Reference => DeclaringCompilation.CreateReferenceTypeSymbol(
                ContainingType.RequireNonNull()
            ),
            ReceiverQualifier.MutableReference => DeclaringCompilation.CreateReferenceTypeSymbol(
                ContainingType.RequireNonNull(),
                true
            ),
            _ => throw new InvalidOperationException("Invalid receiver qualifier"),
        };
    }

    public ImmutableArray<ParameterSymbol> Parameters
    {
        get
        {
            if (!field.IsDefault)
                return field;

            using var context = BindingContext.Create();
            if (!ImmutableInterlocked.InterlockedInitialize(ref field, ComputeParameters(context)))
                return field;

            AddDeclarationDiagnostics(context);
            return field;
        }
    }

    public BoundFunctionBody GetBoundBody(CancellationToken cancellationToken = default)
    {
        return LazyComputation.LazyCompute(ref _boundBody, (this, cancellationToken), static t =>
        {
            var (@this, cancellationToken) = t;
            return @this.BindBody(cancellationToken);
        });
    }

    private BoundFunctionBody BindBody(CancellationToken cancellationToken)
    {
        using var context = BindingContext.Create();
        var body = GenerateStatementBody(context, cancellationToken);

        if (context.HasErrors && body is not null)
        {
            body = body with { HasErrors = true, ContainsGenericParameters = body.ContainsGenericParameters };
        }

        if (body is null)
            return new BoundFunctionBody(PublicSymbol, Syntax.Location, context.CollectDiagnostics());

        var analysis = FunctionAnalysisBuilder.Build(PublicSymbol, body, context, cancellationToken);
        return new BoundFunctionBody(PublicSymbol, Syntax.Location, body, analysis, context.CollectDiagnostics());
    }

    protected abstract BoundStatement? GenerateStatementBody(
        BindingContext context,
        CancellationToken cancellationToken
    );

    public AbiKind AbiKind => WellKnownAttributeData.Abi;
    public bool IsExtern => Modifiers.HasFlag(DeclarationModifiers.Extern);

    protected abstract ImmutableArray<ParameterSymbol> ComputeParameters(BindingContext context);

    protected ImmutableArray<ParameterSymbol> CreateParametersFromSource(
        SeparatedSyntaxList<ParameterSyntax> source,
        BindingContext context
    )
    {
        if (source.Count == 0)
            return [];

        var parameters = new ParameterSymbol[source.Count];
        var parametersByName = new Dictionary<string, List<ParameterSyntax>>();
        var seenDefaultValue = false;
        foreach (var (i, syntax) in source.AsValueEnumerable().Index())
        {
            var name = syntax.Name.IdentifierName;
            var list = parametersByName.GetOrAdd(name, () => []);
            list.Add(syntax);
            var param = new SourceFunctionParameterSymbol(DeclaringCompilation, PublicSymbol, syntax, i).PublicSymbol;
            parameters[i] = param;

            if (param.HasDefaultValue)
            {
                seenDefaultValue = true;
            }
            else if (seenDefaultValue)
            {
                context.ReportDiagnostic(Diagnostic.DefaultValueAfterNonDefaultValue(syntax.Location, name));
            }
        }

        foreach (var (name, syntax) in parametersByName)
        {
            if (syntax.Count == 1)
                continue;

            context.ReportDiagnostic(
                Diagnostic.DuplicateDeclaration(syntax[0].Location, [.. syntax[1..].Select(x => x.Location)], name)
            );
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(parameters);
    }

    public virtual bool IsGeneric => false;

    public bool IsConcrete => !IsGeneric;
    public virtual int Arity => 0;

    public ImmutableArray<GenericParameterSymbol> GenericParameters
    {
        get
        {
            return LazySymbols.LazyCompute(
                ref field,
                this,
                static (@this, context) => @this.ComputeGenericParameters(context),
                static (@this, context) =>
                {
                    @this.AddDeclarationDiagnostics(context);
                }
            );
        }
    }

    protected virtual ImmutableArray<GenericParameterSymbol> ComputeGenericParameters(BindingContext context)
    {
        return [];
    }

    public ImmutableArray<GenericArgument> GenericArguments
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this.GenericParameters.Select(p => (GenericArgument)p)];
            }); }
    }

    public ImmutableArray<AttributeData> GetAttributes()
    {
        if (!_attributes.IsDefault)
            return _attributes;

        using var context = BindingContext.Create();
        if (!ImmutableInterlocked.InterlockedInitialize(ref _attributes, ComputeAttributes(context)))
            return _attributes;

        AddDeclarationDiagnostics(context);
        _completionState.MarkPartComplete(CompletionPart.Attributes);
        return _attributes;
    }

    private ImmutableArray<AttributeData> ComputeAttributes(BindingContext context)
    {
        var compilation = DeclaringCompilation;
        Debug.Assert(compilation is not null);
        var semanticModel = compilation.GetSemanticModel(Syntax.SyntaxTree);
        var binder = semanticModel.GetBinder(Syntax);
        var builder = ImmutableArray.CreateBuilder<AttributeData>();
        binder.BindAttributes(builder, Syntax.Attributes, context);
        SynthesizeAttribute(builder);
        return builder.DrainToImmutable();
    }

    protected virtual void SynthesizeAttribute(ImmutableArray<AttributeData>.Builder builder) { }

    protected void AddInlineAttribute(ImmutableArray<AttributeData>.Builder builder)
    {
        var attribute = DeclaringCompilation.GetWellKnownAttribute(WellKnownAttribute.Inline);
        if (attribute is null)
            return;

        var parameter = attribute.AttributeParameters[0];
        var defaultValue = (ConstantParameterDefault?)parameter.DefaultValue;
        Debug.Assert(defaultValue is not null);
        builder.Add(new AttributeData(attribute, [new AttributeArgument(parameter, defaultValue.Value)]));
    }

    public FunctionWellKnownAttributeData WellKnownAttributeData =>
        LazyComputation.LazyCompute(
            ref field,
            PublicSymbol,
            WellKnownAttributeDataBuilder.BuildFunctionWellKnownAttributeData
        );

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
                    _ = ReturnType;
                    break;
                case CompletionPart.Parameters:
                    foreach (var parameter in Parameters)
                    {
                        parameter.ForceComplete(location, null, cancellationToken);
                    }

                    _completionState.MarkPartComplete(CompletionPart.Parameters);
                    break;
                case CompletionPart.GenericParameters:
                    foreach (var genericParameter in GenericParameters)
                    {
                        genericParameter.ForceComplete(location, null, cancellationToken);
                    }

                    _completionState.MarkPartComplete(CompletionPart.GenericParameters);
                    break;
                case CompletionPart.StartChecks or CompletionPart.FinishChecks:
                    LazyFunctionChecks();
                    break;
                case CompletionPart.None:
                    return;
                default:
                    _completionState.MarkPartComplete(CompletionPart.All & ~CompletionPart.FunctionAll);
                    break;
            }

            _completionState.WaitPartComplete(incompletePart, cancellationToken);
        }
    }

    private void LazyFunctionChecks()
    {
        if (_completionState.IsComplete(CompletionPart.FinishChecks))
            return;

        if (!_completionState.MarkPartComplete(CompletionPart.StartChecks))
            return;

        using var context = BindingContext.Create();
        try
        {
            FunctionChecks(context);
            AddDeclarationDiagnostics(context);
        }
        finally
        {
            _completionState.MarkPartComplete(CompletionPart.FinishChecks);
        }
    }

    protected abstract void FunctionChecks(BindingContext context);

    public bool IsComplete(CompletionPart part)
    {
        return _completionState.IsComplete(part);
    }
}
