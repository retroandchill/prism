using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Prism.Binding;
using Prism.Diagnostics;
using Prism.Symbols.Error;
using Prism.Syntax;
using Prism.Utils;
using Singulink.Enums;

namespace Prism.Symbols.Source;

internal sealed class SourceTypeAliasSymbol : TypeAliasSymbol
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
    {
        DeclaringCompilation = compilation;
        Syntax = syntax;
        _modifiers = MakeModifiers(container, syntax, location, false, context);
        ContainingMemberContainer = container;
    }

    internal override Compilation DeclaringCompilation { get; }
    private readonly TypeAliasDeclarationSyntax Syntax;

    public override string Name => Syntax.Identifier.IdentifierName;
    public override Symbol ContainingSymbol => ContainingMemberContainer;

    public override DeclaredVisibility DeclaredVisibility => DeclaredVisibility.FromDeclarationModifiers(_modifiers);
    public override bool IsFileLocal => _modifiers.HasFlag(DeclarationModifiers.File);

    public override MemberContainerSymbol ContainingMemberContainer { get; }

    public sealed override ImmutableArray<Location> Locations
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this => [@this.NameLocation]); }
    }

    private Location NameLocation => Syntax.Identifier.Location;

    public sealed override ImmutableArray<SyntaxReference> DeclaringSyntaxReferences
    {
        get { return LazyComputation.LazyCompute(ref field, Syntax, static s => [new SyntaxReference(s)]); }
    }

    public override TypeSymbol AliasedType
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

                    context.Diagnostics?.Add(Diagnostic.TypeAliasMustSpecifyType(@this.Syntax.Location, @this));
                    return ErrorTypeSymbol.Unnamed;
                },
                static (@this, context) =>
                {
                    @this.AddDeclarationDiagnostics(context);
                    @this._completionState.MarkPartComplete(CompletionPart.Type);
                }
            );
        }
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

    internal override bool IsComplete(CompletionPart part)
    {
        return _completionState.IsComplete(part);
    }
}
