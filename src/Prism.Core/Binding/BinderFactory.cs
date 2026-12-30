using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics;
using Prism.Symbols;
using Prism.Syntax;
using Prism.Utils;
using ZLinq;

namespace Prism.Binding;

internal sealed class BinderFactory(Compilation compilation, SyntaxTree syntaxTree)
{
    private readonly TerminalBinder _terminalBinder = new(compilation);
    private readonly ConcurrentDictionary<SyntaxNode, Binder> _declarationBinders = new(
        ReferenceEqualityComparer.Instance
    );
    private readonly ConcurrentDictionary<SyntaxNode, ExecutableCodeBinder> _executableBinders = new(
        ReferenceEqualityComparer.Instance
    );

    public Binder GetBinder(SyntaxNode node)
    {
        var executableRoot = FindContainingExecutableRoot(node);
        if (executableRoot is null)
            return GetEnclosingDeclarationBinder(node);

        var executableBinder = _executableBinders.GetOrAdd(
            executableRoot,
            static (s, t) => t.CreateExecutableBinder(s),
            this
        );
        return executableBinder.GetRequiredBinder(node);
    }

    private ExecutableCodeBinder CreateExecutableBinder(SyntaxNode executableRoot)
    {
        var owningDeclaration = GetExecutableOwner(executableRoot);
        var signatureBinder = GetDeclarationBinder(owningDeclaration);
        return new ExecutableCodeBinder(signatureBinder, executableRoot);
    }

    private Binder GetEnclosingDeclarationBinder(SyntaxNode node)
    {
        for (var current = node; current is not null; current = current.Parent)
        {
            if (IsDeclarationScopeNode(current))
                return GetDeclarationBinder(current);
        }

        return _terminalBinder;
    }

    private Binder GetDeclarationBinder(SyntaxNode declarationNode)
    {
        return _declarationBinders.GetOrAdd(declarationNode, CreateDeclarationBinder);
    }

    private static SyntaxNode? FindContainingExecutableRoot(SyntaxNode node)
    {
        for (var current = node; current is not null; current = current.Parent)
        {
            if (IsExecutableRoot(current))
                return current;
        }

        return null;
    }

    private static bool IsExecutableRoot(SyntaxNode node)
    {
        return node switch
        {
            BlockSyntax block when IsFunctionLikeBody(block) => true,
            ExpressionBodySyntax => true,
            _ => false,
        };
    }

    private static bool IsFunctionLikeBody(BlockSyntax block)
    {
        // This should be the only case where a block is executable
        return block.Parent
            is FunctionDeclarationSyntax
                or ConstructorDeclarationSyntax
                or DestructorDeclarationSyntax
                or AccessorDeclarationSyntax;
    }

    private static SyntaxNode GetExecutableOwner(SyntaxNode node)
    {
        return node.Parent ?? throw new InvalidOperationException("No executable owner found");
    }

    private static bool IsDeclarationScopeNode(SyntaxNode node)
    {
        return node
            is CompilationUnitSyntax
                or NamespaceDeclarationSyntax
                or TypeDeclarationSyntax
                or FunctionDeclarationSyntax
                or ConstructorDeclarationSyntax;
    }

    private Binder CreateDeclarationBinder(SyntaxNode node)
    {
        return node switch
        {
            CompilationUnitSyntax compilationUnit => CreateCompilationUnitBinder(compilationUnit),
            NamespaceDeclarationSyntax namespaceDecl => CreateNamespaceDeclarationBinder(namespaceDecl),
            TypeDeclarationSyntax typeDecl => CreateTypeDeclarationBinder(typeDecl),
            FunctionDeclarationSyntax functionDecl => CreateFunctionSignatureBinder(functionDecl),
            ConstructorDeclarationSyntax ctorDecl => CreateConstructorBinder(ctorDecl),
            DestructorDeclarationSyntax dtorDecl => CreateDestructorBinder(dtorDecl),
            AccessorDeclarationSyntax accessorDecl => CreateAccessorBinder(accessorDecl),
            PropertyDeclarationSyntax accessorDecl => CreatePropertyAccessorBinder(accessorDecl),
            _ => throw new InvalidOperationException("Unexpected declaration node"),
        };
    }

    private CompilationUnitBinder CreateCompilationUnitBinder(CompilationUnitSyntax compilationUnit)
    {
        return compilationUnit == syntaxTree.Root
            ? new CompilationUnitBinder(_terminalBinder, compilationUnit)
            : throw new ArgumentOutOfRangeException(
                nameof(compilationUnit),
                "Compilation Unit must be the root of the syntax tree"
            );
    }

    private MemberContainerBinder CreateNamespaceDeclarationBinder(NamespaceDeclarationSyntax namespaceDecl)
    {
        var enclosingBinder = GetEnclosingDeclarationBinder(namespaceDecl.Parent!);
        var containingSymbol = (NamespaceSymbol)enclosingBinder.ContainingSymbol.RequireNonNull();
        return new MemberContainerBinder(
            enclosingBinder,
            GetDeclaredNamespaceSymbol(namespaceDecl, containingSymbol),
            namespaceDecl
        );
    }

    private MemberContainerBinder CreateTypeDeclarationBinder(TypeDeclarationSyntax typeDecl)
    {
        var enclosingBinder = GetEnclosingDeclarationBinder(typeDecl.Parent!);
        var containingSymbol = (MemberContainerSymbol)enclosingBinder.ContainingSymbol.RequireNonNull();
        return new MemberContainerBinder(enclosingBinder, GetDeclaredTypeSymbol(typeDecl, containingSymbol), typeDecl);
    }

    private FunctionSignatureBinder CreateFunctionSignatureBinder(FunctionDeclarationSyntax functionDecl)
    {
        var enclosingBinder = GetEnclosingDeclarationBinder(functionDecl.Parent!);
        var containingSymbol = (MemberContainerSymbol)enclosingBinder.ContainingSymbol.RequireNonNull();
        return new FunctionSignatureBinder(
            enclosingBinder,
            GetDeclaredFunctionSymbol(functionDecl, containingSymbol),
            functionDecl
        );
    }

    private FunctionSignatureBinder CreateConstructorBinder(ConstructorDeclarationSyntax ctorDecl)
    {
        var enclosingBinder = GetEnclosingDeclarationBinder(ctorDecl.Parent!);
        var containingSymbol = (MemberContainerSymbol)enclosingBinder.ContainingSymbol.RequireNonNull();
        return new FunctionSignatureBinder(
            enclosingBinder,
            GetDeclaredConstructorSymbol(ctorDecl, containingSymbol),
            ctorDecl
        );
    }

    private FunctionSignatureBinder CreateDestructorBinder(DestructorDeclarationSyntax dtorDecl)
    {
        var enclosingBinder = GetEnclosingDeclarationBinder(dtorDecl.Parent!);
        var containingSymbol = (MemberContainerSymbol)enclosingBinder.ContainingSymbol.RequireNonNull();
        return new FunctionSignatureBinder(
            enclosingBinder,
            GetDeclaredDestructorSymbol(dtorDecl, containingSymbol),
            dtorDecl
        );
    }

    private FunctionSignatureBinder CreateAccessorBinder(AccessorDeclarationSyntax accessorDecl)
    {
        var enclosingBinder = GetEnclosingDeclarationBinder(accessorDecl.Parent!);
        var containingSymbol = (MemberContainerSymbol)enclosingBinder.ContainingSymbol.RequireNonNull();
        return new FunctionSignatureBinder(
            enclosingBinder,
            GetDeclaredAccessorSymbol(accessorDecl, containingSymbol),
            accessorDecl
        );
    }

    private FunctionSignatureBinder CreatePropertyAccessorBinder(PropertyDeclarationSyntax accessorDecl)
    {
        var enclosingBinder = GetEnclosingDeclarationBinder(accessorDecl.Parent!);
        var containingSymbol = (MemberContainerSymbol)enclosingBinder.ContainingSymbol.RequireNonNull();
        return new FunctionSignatureBinder(
            enclosingBinder,
            GetDeclaredAccessorSymbol(accessorDecl, containingSymbol),
            accessorDecl
        );
    }

    private static NamespaceSymbol GetDeclaredNamespaceSymbol(
        NamespaceDeclarationSyntax namespaceDecl,
        NamespaceSymbol containingSymbol
    )
    {
        return GetDeclaredNamespaceSymbol(namespaceDecl, namespaceDecl.Name, containingSymbol);
    }

    private static NamespaceSymbol GetDeclaredNamespaceSymbol(
        SyntaxNode declSyntax,
        NameSyntax name,
        NamespaceSymbol containingSymbol
    )
    {
        return name switch
        {
            SimpleNameSyntax s => GetDeclaredNamespaceSymbol(declSyntax, s, containingSymbol),
            QualifiedNameSyntax q => GetDeclaredNamespaceSymbol(
                declSyntax,
                q.Right,
                GetDeclaredNamespaceSymbol(q.Left, q.Left, containingSymbol)
            ),

            // These two are errors, but we need to handle them for the sake of stability
            PrimitiveQualifiedNameSyntax p => GetDeclaredNamespaceSymbol(declSyntax, p.Right, containingSymbol),
            GloballyQualifiedNameSyntax g => GetDeclaredNamespaceSymbol(declSyntax, g.Name, containingSymbol),
        };
    }

    private static NamespaceSymbol GetDeclaredNamespaceSymbol(
        SyntaxNode declSyntax,
        SimpleNameSyntax name,
        NamespaceSymbol containingSymbol
    )
    {
        return FilterByDeclarationLocation(
            containingSymbol.GetMembers<NamespaceSymbol>(name.UnqualifiedName),
            declSyntax
        );
    }

    private static TSymbol FilterByDeclarationLocation<TSymbol>(ImmutableArray<TSymbol> symbols, SyntaxNode syntax)
        where TSymbol : Symbol
    {
        return symbols
            .AsValueEnumerable()
            .SelectMany(
                symbol => symbol.DeclaringSyntaxReferences.AsValueEnumerable(),
                (symbol, declaringReference) => (symbol, declaringReference)
            )
            .Where(t => t.declaringReference.Syntax == syntax)
            .Select(t => t.symbol)
            .Single();
    }

    private static NamedTypeSymbol GetDeclaredTypeSymbol(
        TypeDeclarationSyntax typeDeclarationSyntax,
        MemberContainerSymbol container
    )
    {
        return FilterByDeclarationLocation(
            container.GetMembers<NamedTypeSymbol>(typeDeclarationSyntax.Identifier.IdentifierName),
            typeDeclarationSyntax
        );
    }

    private static FunctionSymbol GetDeclaredFunctionSymbol(
        FunctionDeclarationSyntax functionDecl,
        MemberContainerSymbol container
    )
    {
        return FilterByDeclarationLocation(
            container.GetMembers<FunctionSymbol>(functionDecl.Identifier.IdentifierName),
            functionDecl
        );
    }

    private static FunctionSymbol GetDeclaredConstructorSymbol(
        ConstructorDeclarationSyntax functionDecl,
        MemberContainerSymbol container
    )
    {
        return FilterByDeclarationLocation(container.GetMembers<FunctionSymbol>(CommonNames.Ctor), functionDecl);
    }

    private static FunctionSymbol GetDeclaredDestructorSymbol(
        DestructorDeclarationSyntax functionDecl,
        MemberContainerSymbol container
    )
    {
        return FilterByDeclarationLocation(container.GetMembers<FunctionSymbol>(CommonNames.Dtor), functionDecl);
    }

    private static PropertySymbol GetDeclaredPropertySymbol(
        PropertyDeclarationBaseSyntax propertyDeclaration,
        MemberContainerSymbol container
    )
    {
        return propertyDeclaration switch
        {
            PropertyDeclarationSyntax propertyDeclarationSyntax => GetDeclaredPropertySymbol(
                propertyDeclarationSyntax,
                container
            ),
            IndexerDeclarationSyntax => throw new NotImplementedException(),
        };
    }

    private static PropertySymbol GetDeclaredPropertySymbol(
        PropertyDeclarationSyntax propertyDeclaration,
        MemberContainerSymbol container
    )
    {
        return FilterByDeclarationLocation(
            container.GetMembers<PropertySymbol>(propertyDeclaration.Identifier.IdentifierName),
            propertyDeclaration
        );
    }

    private static FunctionSymbol GetDeclaredAccessorSymbol(
        AccessorDeclarationSyntax accessorDecl,
        MemberContainerSymbol container
    )
    {
        var propertyDeclaration = accessorDecl.FirstAncestorOrSelf<PropertyDeclarationBaseSyntax>();
        Debug.Assert(propertyDeclaration is not null);
        var property = GetDeclaredPropertySymbol(propertyDeclaration, container);
        if (accessorDecl.Keyword.Kind != SyntaxKind.SetKeyword)
            return FilterByDeclarationLocation(property.GetMethods, accessorDecl);

        var setMethod = property.SetMethod;
        Debug.Assert(setMethod is not null);
        Debug.Assert(setMethod.DeclaringSyntaxReferences.Any(r => r.Syntax == accessorDecl));
        return setMethod;
    }

    private static FunctionSymbol GetDeclaredAccessorSymbol(
        PropertyDeclarationBaseSyntax propertyDeclaration,
        MemberContainerSymbol container
    )
    {
        Debug.Assert(propertyDeclaration.ExpressionBody is not null);
        var property = GetDeclaredPropertySymbol(propertyDeclaration, container);
        var getters = property.GetMethods;
        Debug.Assert(getters.Length == 1);
        return getters[0];
    }
}
