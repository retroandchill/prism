using Prism.Binding;
using Prism.Symbols;
using Prism.Syntax;
using VariableSymbol = Prism.Symbols.VariableSymbol;

namespace Prism.Semantic;

public class SemanticModel
{
    internal SemanticModel(Compilation compilation, SyntaxTree syntaxTree)
    {
        Compilation = compilation;
        SyntaxTree = syntaxTree;
    }

    public Compilation Compilation { get; }

    public SyntaxTree SyntaxTree { get; }

    public Symbol? GetDeclaredSymbol(SyntaxNode syntax)
    {
        ValidateIsPartOfCompilation(syntax);
        throw new NotImplementedException();
    }

    public VariableSymbol? GetDeclaredSymbol(VariableDeclarationSyntax syntax)
    {
        return GetDeclaredSymbol((SyntaxNode)syntax) as VariableSymbol;
    }

    public FunctionSymbol? GetDeclaredSymbol(FunctionDeclarationSyntax syntax)
    {
        return GetDeclaredSymbol((SyntaxNode)syntax) as FunctionSymbol;
    }

    public FunctionSymbol? GetDeclaredSymbol(ConstructorDeclarationSyntax syntax)
    {
        return GetDeclaredSymbol((SyntaxNode)syntax) as FunctionSymbol;
    }

    public FunctionSymbol? GetDeclaredSymbol(DestructorDeclarationSyntax syntax)
    {
        return GetDeclaredSymbol((SyntaxNode)syntax) as FunctionSymbol;
    }

    public PropertySymbol? GetDeclaredSymbol(PropertyDeclarationBaseSyntax syntax)
    {
        return GetDeclaredSymbol((SyntaxNode)syntax) as PropertySymbol;
    }

    public FunctionSymbol? GetDeclaredSymbol(AccessorDeclarationSyntax syntax)
    {
        return GetDeclaredSymbol((SyntaxNode)syntax) as FunctionSymbol;
    }

    public EnumOrdinalSymbol? GetDeclaredSymbol(EnumOrdinalDeclarationSyntax syntax)
    {
        return GetDeclaredSymbol((SyntaxNode)syntax) as EnumOrdinalSymbol;
    }

    public NamespaceSymbol? GetDeclaredSymbol(NamespaceDeclarationSyntax syntax)
    {
        return GetDeclaredSymbol((SyntaxNode)syntax) as NamespaceSymbol;
    }

    public NamedTypeSymbol? GetDeclaredSymbol(TypeDeclarationSyntax syntax)
    {
        return GetDeclaredSymbol((SyntaxNode)syntax) as NamedTypeSymbol;
    }

    private void ValidateIsPartOfCompilation(SyntaxNode node)
    {
        if (!ReferenceEquals(SyntaxTree, node.SyntaxTree))
            throw new ArgumentException("The syntax node is not part of the compilation");
    }
}
