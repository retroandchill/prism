using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Compiler.Binding;
using Prism.Compiler.Diagnostics;
using Prism.Compiler.Symbols.Error;
using Prism.Diagnostics;
using Prism.Semantic.Symbols;
using Prism.Semantic.Symbols.Data;
using Prism.Syntax;
using Singulink.Enums;

namespace Prism.Compiler.Symbols.Source;

internal sealed class SourceTypeAliasSymbol
    : SourceSyntaxSymbol,
        IMemberContainerSymbolData,
        ITypeAliasSymbolData,
        ICompletableSymbolData,
        IVisibilityGuardedSymbolData
{
    private SymbolCompletionState _completionState;
    private readonly DeclarationModifiers _modifiers;

    public SourceTypeAliasSymbol(
        Compilation compilation,
        MemberContainerSymbol container,
        TypeAliasDeclarationSyntax syntax,
        Location location,
        BindingContext context
    )
        : base(compilation, syntax)
    {
        _modifiers = MakeModifiers(container, syntax, location, false, context);
        ContainingMemberContainer = container;
        PublicSymbol = new TypeAliasSymbol(this);
    }

    private new TypeAliasDeclarationSyntax Syntax => Unsafe.As<TypeAliasDeclarationSyntax>(base.Syntax);

    public new TypeAliasSymbol PublicSymbol
    {
        get => Unsafe.As<TypeAliasSymbol>(base.PublicSymbol);
        private init => base.PublicSymbol = value;
    }

    MemberContainerSymbol IMemberContainerSymbolData.PublicSymbol => PublicSymbol;
    TypeSymbol ITypeSymbolData.PublicSymbol => PublicSymbol;

    public override string Name => Syntax.Identifier.IdentifierName;
    public override Symbol ContainingSymbol => ContainingMemberContainer;

    public DeclaredVisibility DeclaredVisibility => DeclaredVisibility.FromDeclarationModifiers(_modifiers);
    public bool IsFileLocal => _modifiers.HasFlag(DeclarationModifiers.File);

    public override MemberContainerSymbol ContainingMemberContainer { get; }

    protected override Location NameLocation => Syntax.Identifier.Location;

    public TypeSymbol AliasedType
    {
        get
        {
            return LazySymbols.LazyCompute(
                ref field,
                this,
                static (@this, context) =>
                {
                    var factory = @this.DeclaringCompilation.GetBinderFactory(@this.Syntax.SyntaxTree);
                    var binder = factory.GetBinder(@this.Syntax);
                    if (@this.Syntax.Type is not null)
                        return binder.ResolveType(@this.Syntax.Type, context);

                    context.ReportDiagnostic(
                        Diagnostic.TypeAliasMustSpecifyType(@this.Syntax.Location, @this.PublicSymbol)
                    );
                    return ErrorTypeSymbol.Unnamed.PublicSymbol;
                },
                static (@this, context) =>
                {
                    @this.AddDeclarationDiagnostics(context);
                    @this._completionState.MarkPartComplete(CompletionPart.Type);
                }
            );
        }
    }

    public TypeSizeKind SizeKind => AliasedType.SizeKind;
    public bool IsDefaultConstructible => AliasedType.IsDefaultConstructible;
    public SpecialOperationKind DestructorKind => AliasedType.DestructorKind;

    public ImmutableArray<Symbol> GetMembers() => AliasedType.GetMembers();

    public ImmutableArray<Symbol> GetMembers(string name) => AliasedType.GetMembers(name);

    public ImmutableArray<Symbol> GetMembers(ReadOnlySpan<char> name) => AliasedType.GetMembers(name);

    public ImmutableArray<TSymbol> GetMembers<TSymbol>()
        where TSymbol : Symbol
    {
        return AliasedType.GetMembers<TSymbol>();
    }

    public ImmutableArray<TSymbol> GetMembers<TSymbol>(string name)
        where TSymbol : Symbol
    {
        return AliasedType.GetMembers<TSymbol>(name);
    }

    public ImmutableArray<TSymbol> GetMembers<TSymbol>(ReadOnlySpan<char> name)
        where TSymbol : Symbol
    {
        return AliasedType.GetMembers<TSymbol>(name);
    }

    private static DeclarationModifiers MakeModifiers(
        MemberContainerSymbol containingSymbol,
        TypeAliasDeclarationSyntax syntax,
        Location location,
        bool isExplicitImplementation,
        BindingContext context
    )
    {
        var allowedModifiers = DeclarationModifiers.None;
        var defaultAccess = containingSymbol.GetDefaultMemberVisibility(ref allowedModifiers);

        if (isExplicitImplementation)
        {
            allowedModifiers &= ~DeclarationModifiers.AccessibilityMask;
        }
        else if (containingSymbol is NamespaceSymbol)
        {
            allowedModifiers |= DeclarationModifiers.File;
        }

        var mods = MakeDeclarationModifiers(syntax, location, allowedModifiers, context);
        if (!mods.HasAnyFlag(DeclarationModifiers.AccessibilityMask))
        {
            mods |= defaultAccess;
        }

        return mods;
    }

    private static DeclarationModifiers MakeDeclarationModifiers(
        TypeAliasDeclarationSyntax syntax,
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
                case CompletionPart.Type:
                    _ = AliasedType;
                    break;
                case CompletionPart.None:
                    return;
                default:
                    _completionState.MarkPartComplete(CompletionPart.All & ~CompletionPart.TypeAliasAll);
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
