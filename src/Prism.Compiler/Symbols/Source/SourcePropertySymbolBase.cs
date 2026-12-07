using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Prism.Compiler.Binding;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;
using Prism.Utils;

namespace Prism.Compiler.Symbols.Source;

internal abstract class SourcePropertySymbolBase
    : SourceSyntaxSymbol,
        IPropertySymbolData,
        IAttributeHolderSymbolData,
        ICompletableSymbolData
{
    private ImmutableArray<AttributeData> _attributes;
    private SymbolCompletionState _completionState;
    private PublicationOnlyValue<FunctionSymbol?> _setMethod;

    protected SourcePropertySymbolBase(Compilation declaringCompilation, PropertyDeclarationBaseSyntax syntax)
        : base(declaringCompilation, syntax)
    {
        PublicSymbol = new PropertySymbol(this);
    }

    public new PropertySymbol PublicSymbol
    {
        get => Unsafe.As<PropertySymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }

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
                    @this._completionState.MarkPartComplete(CompletionPart.Attributes);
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

    public bool IsMutable { get; }

    public bool IsReadOnly { get; }
    public bool IsWriteOnly { get; }

    public ImmutableArray<FunctionSymbol> GetMethods
    {
        get
        {
            return LazySymbols.LazyCompute(
                ref field,
                this,
                static (@this, context) => @this.ComputeGetMethods(context),
                static (@this, context) =>
                {
                    @this.AddDeclarationDiagnostics(context);
                }
            );
        }
    }

    protected abstract ImmutableArray<FunctionSymbol> ComputeGetMethods(BindingContext context);

    public FunctionSymbol? SetMethod
    {
        get
        {
            return LazySymbols.LazyCompute(
                ref _setMethod,
                this,
                static (@this, context) => @this.ComputeSetMethod(context),
                static (@this, context) =>
                {
                    @this.AddDeclarationDiagnostics(context);
                }
            );
        }
    }

    public abstract VariableSymbol? BackingField { get; }

    protected abstract FunctionSymbol ComputeSetMethod(BindingContext context);

    private void LazyPropertyChecks()
    {
        if (_completionState.IsComplete(CompletionPart.FinishChecks))
            return;

        if (!_completionState.MarkPartComplete(CompletionPart.StartChecks))
            return;

        using var context = BindingContext.Create();
        try
        {
            PropertyChecks(context);
            AddDeclarationDiagnostics(context);
        }
        finally
        {
            _completionState.MarkPartComplete(CompletionPart.FinishChecks);
        }
    }

    protected abstract void PropertyChecks(BindingContext context);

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
                    if (!_completionState.IsComplete(CompletionPart.Members))
                        continue;

                    _ = GetMethods;
                    _ = SetMethod;
                    _ = BackingField;
                    _completionState.MarkPartComplete(CompletionPart.Members);
                    break;
                case CompletionPart.StartChecks or CompletionPart.FinishChecks:
                    LazyPropertyChecks();
                    break;
                case CompletionPart.MembersCompleted:
                    if (_completionState.IsComplete(CompletionPart.Members))
                        continue;

                    foreach (var method in GetMethods)
                    {
                        method.ForceComplete(location, filter, cancellationToken);
                    }

                    SetMethod?.ForceComplete(location, filter, cancellationToken);
                    BackingField?.ForceComplete(location, filter, cancellationToken);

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
