using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Prism.Binding;
using Prism.BoundTree;
using Prism.Diagnostics;
using Prism.FlowAnalysis;
using Prism.Syntax;
using Prism.Utils;
using ZLinq;

namespace Prism.Symbols.Source;

internal closed class SourceFunctionSymbolBase : FunctionSymbol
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
        DeclarationModifiers modifiers,
        bool cacheSymbol = true
    )
    {
        Syntax = syntax;
        DeclaringCompilation = compilation;
        ContainingMemberContainer = containingSymbol;
        Modifiers = modifiers;

        if (cacheSymbol)
        {
            DeclaringCompilation.CacheSymbol(syntax, this);
        }
    }

    internal sealed override Compilation DeclaringCompilation { get; }
    public override AssemblySymbol? ContainingAssembly => DeclaringCompilation.Assembly;

    public sealed override ImmutableArray<Location> Locations
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => [@this.NameLocation]); }
    }

    protected abstract Location NameLocation { get; }

    public sealed override ImmutableArray<SyntaxReference> DeclaringSyntaxReferences
    {
        get { return LazyComputation.LazyCompute(ref field, Syntax, static s => [new SyntaxReference(s)]); }
    }

    public sealed override Symbol ContainingSymbol => ContainingMemberContainer;

    public sealed override MemberContainerSymbol ContainingMemberContainer { get; }

    protected DeclarationSyntax Syntax { get; }

    public override DeclaredVisibility DeclaredVisibility => DeclaredVisibility.FromDeclarationModifiers(Modifiers);
    public override bool IsFileLocal => Modifiers.HasFlag(DeclarationModifiers.File);

    public override TypeSymbol ReturnType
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

    protected abstract TypeSymbol ComputeReturnType(BindingContext context);

    public override TypeSymbol? ReceiverType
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

    public override ImmutableArray<ParameterSymbol> Parameters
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

    internal override BoundFunctionBody GetBoundBody(CancellationToken cancellationToken = default)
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
            body = body.WithErrors();
        }

        if (body is null)
            return new BoundFunctionBody(this, Syntax.Location, context.CollectDiagnostics());

        var analysis = FunctionAnalysisBuilder.Build(this, body, context, cancellationToken);
        return new BoundFunctionBody(this, Syntax.Location, body, analysis, context.CollectDiagnostics());
    }

    protected abstract BoundStatement? GenerateStatementBody(
        BindingContext context,
        CancellationToken cancellationToken
    );

    public override AbiKind AbiKind => WellKnownAttributeData.Abi;
    public override bool IsExtern => Modifiers.HasFlag(DeclarationModifiers.Extern);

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
            var param = new SourceFunctionParameterSymbol(DeclaringCompilation, this, syntax, i);
            parameters[i] = param;

            if (param.HasDefaultValue)
            {
                seenDefaultValue = true;
            }
            else if (seenDefaultValue)
            {
                context.Diagnostics?.Add(Diagnostic.DefaultValueAfterNonDefaultValue(syntax.Location, name));
            }
        }

        foreach (var (name, syntax) in parametersByName)
        {
            if (syntax.Count == 1)
                continue;

            context.Diagnostics?.Add(
                Diagnostic.DuplicateDeclaration(syntax[0].Location, [.. syntax[1..].Select(x => x.Location)], name)
            );
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(parameters);
    }

    public override bool IsGeneric => false;

    public override bool IsConcrete => !IsGeneric;
    public override int Arity => 0;

    public override ImmutableArray<GenericParameterSymbol> GenericParameters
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

    public override ImmutableArray<GenericArgument> GenericArguments
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                return [.. @this.GenericParameters.Select(p => (GenericArgument)p)];
            }); }
    }

    public override ImmutableArray<AttributeData> GetAttributes()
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

    protected virtual ImmutableArray<AttributeData> ComputeAttributes(BindingContext context)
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

    private protected override bool IsCompletable => true;

    internal override void ForceComplete(
        SourceLocation? location,
        Predicate<Symbol>? filter,
        CancellationToken cancellationToken
    )
    {
        if (filter?.Invoke(this) == false)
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

    internal override bool IsComplete(CompletionPart part)
    {
        return _completionState.IsComplete(part);
    }
}
