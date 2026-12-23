using System.Collections.Concurrent;
using System.Diagnostics;
using Prism.Semantic.Symbols;
using Prism.Syntax;

namespace Prism.Compiler.Binding;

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

        var executableBinder = _executableBinders.GetOrAdd(executableRoot, CreateExecutableBinder);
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
            CompilationUnitSyntax compilationUnit => new CompilationUnitBinder(_terminalBinder, compilationUnit),
            NamespaceDeclarationSyntax namespaceDecl => new MemberContainerBinder(
                GetEnclosingDeclarationBinder(namespaceDecl.Parent!),
                GetDeclaredNamespaceSymbol(namespaceDecl),
                namespaceDecl
            ),
            TypeDeclarationSyntax typeDecl => new MemberContainerBinder(
                GetEnclosingDeclarationBinder(typeDecl.Parent!),
                GetDeclaredTypeSymbol(typeDecl),
                typeDecl
            ),
            FunctionDeclarationSyntax functionDecl => new FunctionSignatureBinder(
                GetEnclosingDeclarationBinder(functionDecl.Parent!),
                GetDeclaredFunctionSymbol(functionDecl),
                functionDecl
            ),
            ConstructorDeclarationSyntax ctorDecl => new FunctionSignatureBinder(
                GetEnclosingDeclarationBinder(ctorDecl.Parent!),
                GetDeclaredConstructorSymbol(ctorDecl),
                ctorDecl
            ),
            DestructorDeclarationSyntax dtorDecl => new FunctionSignatureBinder(
                GetEnclosingDeclarationBinder(dtorDecl.Parent!),
                GetDeclaredDestructorSymbol(dtorDecl),
                dtorDecl
            ),
            AccessorDeclarationSyntax accessorDecl => new FunctionSignatureBinder(
                GetEnclosingDeclarationBinder(accessorDecl.Parent!),
                GetDeclaredAccessorSymbol(accessorDecl),
                accessorDecl
            ),
            PropertyDeclarationSyntax accessorDecl => new FunctionSignatureBinder(
                GetEnclosingDeclarationBinder(accessorDecl.Parent!),
                GetDeclaredAccessorSymbol(accessorDecl),
                accessorDecl
            ),
            _ => throw new InvalidOperationException("Unexpected declaration node"),
        };
    }

    private NamespaceSymbol GetDeclaredNamespaceSymbol(NamespaceDeclarationSyntax namespaceDecl)
    {
        return compilation.GetSemanticModel(syntaxTree).GetDeclaredSymbol(namespaceDecl)
            ?? throw new InvalidOperationException("Namespace is not declared");
    }

    private NamedTypeSymbol GetDeclaredTypeSymbol(TypeDeclarationSyntax classDeclarationSyntax)
    {
        return compilation.GetSemanticModel(syntaxTree).GetDeclaredSymbol(classDeclarationSyntax)
            ?? throw new InvalidOperationException("Class is not declared");
    }

    private FunctionSymbol GetDeclaredFunctionSymbol(FunctionDeclarationSyntax functionDecl)
    {
        return compilation.GetSemanticModel(syntaxTree).GetDeclaredSymbol(functionDecl)
            ?? throw new InvalidOperationException("Function is not declared");
    }

    private FunctionSymbol GetDeclaredConstructorSymbol(ConstructorDeclarationSyntax functionDecl)
    {
        return compilation.GetSemanticModel(syntaxTree).GetDeclaredSymbol(functionDecl)
            ?? throw new InvalidOperationException("Function is not declared");
    }

    private FunctionSymbol GetDeclaredDestructorSymbol(DestructorDeclarationSyntax functionDecl)
    {
        return compilation.GetSemanticModel(syntaxTree).GetDeclaredSymbol(functionDecl)
            ?? throw new InvalidOperationException("Function is not declared");
    }

    private FunctionSymbol GetDeclaredAccessorSymbol(PropertyDeclarationBaseSyntax propertyDeclaration)
    {
        Debug.Assert(propertyDeclaration.ExpressionBody is not null);
        var property = compilation.GetSemanticModel(syntaxTree).GetDeclaredSymbol(propertyDeclaration)
            ?? throw new InvalidOperationException("Property is not declared");
        var getters = property.GetMethods;
        Debug.Assert(getters.Length == 1);
        return getters[0];
    }

    private FunctionSymbol GetDeclaredAccessorSymbol(AccessorDeclarationSyntax accessorDecl)
    {
        return compilation.GetSemanticModel(syntaxTree).GetDeclaredSymbol(accessorDecl)
            ?? throw new InvalidOperationException("Function is not declared");
    }
}
