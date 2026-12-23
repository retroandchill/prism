using System.Collections.Immutable;
using System.Diagnostics;
using Prism.Compiler.Binding;
using Prism.Compiler.Diagnostics;
using Prism.Compiler.Symbols;
using Prism.Diagnostics;
using Prism.Syntax;
using ZLinq;

namespace Prism.Compiler.Declarations;

internal sealed class DeclarationTreeBuilder
{
    private readonly SyntaxTree _syntaxTree;

    private DeclarationTreeBuilder(SyntaxTree syntaxTree)
    {
        _syntaxTree = syntaxTree;
    }

    public static SingleRootNamespaceDeclaration ForTree(SyntaxTree tree)
    {
        var builder = new DeclarationTreeBuilder(tree);
        return builder.VisitTree();
    }

    private SingleRootNamespaceDeclaration VisitTree()
    {
        return _syntaxTree.Root is CompilationUnitSyntax compilationUnitSyntax
            ? VisitCompilationUnit(compilationUnitSyntax)
            : throw new InvalidOperationException("Compilation unit syntax expected");
    }

    private ImmutableArray<SingleDeclaration> VisitNamespaceChildren(SyntaxList<DeclarationSyntax> members)
    {
        if (members.Count == 0)
            return [];

        var builder = ImmutableArray.CreateBuilder<SingleDeclaration>();
        foreach (var member in members)
        {
            SingleDeclaration? namespaceOrType = member switch
            {
                NamespaceDeclarationSyntax ns => VisitNamespaceDeclaration(ns),
                AttributeDeclarationSyntax attribute => VisitAttributeDeclaration(attribute),
                ClassDeclarationSyntax classDeclaration => VisitClassDeclaration(classDeclaration),
                ConceptDeclarationSyntax concept => VisitConceptDeclaration(concept),
                EnumDeclarationSyntax enumDeclaration => VisitEnumDeclaration(enumDeclaration),
                _ => null,
            };

            if (namespaceOrType is not null)
                builder.Add(namespaceOrType);
        }

        return builder.DrainToImmutable();
    }

    private ImmutableArray<SingleTypeDeclaration> VisitClassChildren(SyntaxList<DeclarationSyntax> members)
    {
        if (members.Count == 0)
            return [];

        var builder = ImmutableArray.CreateBuilder<SingleTypeDeclaration>();
        foreach (var member in members)
        {
            var type = member switch
            {
                AttributeDeclarationSyntax attribute => VisitAttributeDeclaration(attribute),
                ClassDeclarationSyntax classDeclaration => VisitClassDeclaration(classDeclaration),
                ConceptDeclarationSyntax concept => VisitConceptDeclaration(concept),
                EnumDeclarationSyntax enumDeclaration => VisitEnumDeclaration(enumDeclaration),
                _ => null,
            };

            if (type is not null)
                builder.Add(type);
        }

        return builder.DrainToImmutable();
    }

    private SingleRootNamespaceDeclaration VisitCompilationUnit(CompilationUnitSyntax syntax)
    {
        var children = VisitNamespaceChildren(syntax.Members);
        return CreateSingleRootNamespaceDeclaration(syntax, children);
    }

    private SingleNamedNamespaceDeclaration VisitNamespaceDeclaration(NamespaceDeclarationSyntax node)
    {
        var children = VisitNamespaceChildren(node.Members);

        var hasUsings = node.Usings.Count > 0;
        var name = node.Name;
        SyntaxNode currentNode = node;
        var memberNames = GetNonTypeMemberNames(node.Members);
        while (name is QualifiedNameSyntax qualified)
        {
            var rightName = qualified.UnqualifiedName;
            var ns = new SingleNamedNamespaceDeclaration(
                rightName,
                new SyntaxReference(currentNode),
                SourceLocation.Create(qualified.Right),
                memberNames,
                children
            )
            {
                HasUsings = hasUsings,
            };

            memberNames = ImmutableHashSet<string>.Empty;
            children = [ns];
            name = qualified.Left;
            currentNode = name;
            hasUsings = false;
        }

        using var diagnostics = DiagnosticBag.Create();
        switch (node)
        {
            case FileScopedNamespaceDeclarationSyntax:
                switch (node.Parent)
                {
                    case FileScopedNamespaceDeclarationSyntax:
                        diagnostics.Add(Diagnostic.MultipleFileScopedNamespaces(node.Name.Location));
                        break;
                    case NamespaceDeclarationSyntax:
                        diagnostics.Add(Diagnostic.FileScopedAndNormalNamespace(node.Name.Location));
                        break;
                    case CompilationUnitSyntax compilationUnit:
                    {
                        if (!ReferenceEquals(node, compilationUnit.Members[0]))
                        {
                            diagnostics.Add(Diagnostic.FileScopedNamespaceNotBeforeAllMembers(node.Name.Location));
                        }

                        break;
                    }
                    default:
                        throw new InvalidOperationException("This isn't a valid state");
                }

                break;
            case BlockNamespaceDeclarationSyntax:
            {
                if (node.Parent is FileScopedNamespaceDeclarationSyntax)
                {
                    diagnostics.Add(Diagnostic.FileScopedAndNormalNamespace(node.Name.Location));
                }

                break;
            }
            default:
                throw new InvalidOperationException("This isn't a valid state");
        }

        if (node.Modifiers.Count > 0)
        {
            diagnostics.Add(Diagnostic.BadModifiersOnNamespace(node.Modifiers[0].Location));
        }

        Debug.Assert(name is SimpleNameSyntax);
        var unqualifiedName = name.UnqualifiedName;
        return new SingleNamedNamespaceDeclaration(
            unqualifiedName,
            new SyntaxReference(currentNode),
            SourceLocation.Create(name),
            memberNames,
            children
        )
        {
            HasUsings = hasUsings,
            Diagnostics = diagnostics.ToImmutableAndClear(),
        };
    }

    private static SingleRootNamespaceDeclaration CreateSingleRootNamespaceDeclaration(
        CompilationUnitSyntax syntax,
        ImmutableArray<SingleDeclaration> children
    )
    {
        return new SingleRootNamespaceDeclaration(
            new SyntaxReference(syntax),
            SourceLocation.Create(syntax),
            GetNonTypeMemberNames(syntax.Members),
            children
        )
        {
            HasUsings = syntax.Usings.Count > 0,
        };
    }

    private static ImmutableHashSet<string> GetNonTypeMemberNames(SyntaxList<DeclarationSyntax> members)
    {
        return GetNonTypeMemberNames([], members);
    }

    private static ImmutableHashSet<string> GetNonTypeMemberNames(
        SeparatedSyntaxList<EnumOrdinalDeclarationSyntax> enumOrdinals,
        SyntaxList<DeclarationSyntax> members
    )
    {
        var memberNames = ImmutableHashSet.CreateBuilder<string>();
        foreach (var ordinal in enumOrdinals)
        {
            memberNames.Add(ordinal.Identifier.IdentifierName);
        }

        foreach (var member in members)
        {
            switch (member)
            {
                case VariableDeclarationSyntax variable:
                    memberNames.Add(variable.Identifier.IdentifierName);
                    break;
                case FunctionDeclarationSyntax function:
                    memberNames.Add(function.Identifier.IdentifierName);
                    break;
                case PropertyDeclarationSyntax property:
                    memberNames.Add(property.Identifier.IdentifierName);
                    break;
            }
        }

        return memberNames.ToImmutable();
    }

    private static SingleTypeDeclaration VisitAttributeDeclaration(AttributeDeclarationSyntax attribute)
    {
        using var diagnosticBag = DiagnosticBag.Create();
        var name = attribute.Identifier.IdentifierName;
        var memberNames = attribute.Parameters is { Parameters: { Count: > 0 } parameters }
            ? parameters.AsValueEnumerable().Select(x => x.Name.IdentifierName).ToImmutableHashSet()
            : [];
        var modifiers = attribute.Modifiers.ToDeclarationModifiers(diagnosticBag);
        return new SingleTypeDeclaration(
            DeclarationKind.Attribute,
            name,
            new SyntaxReference(attribute),
            modifiers,
            SourceLocation.Create(attribute.Identifier),
            memberNames,
            []
        )
        {
            Diagnostics = diagnosticBag.ToImmutableAndClear(),
        };
    }

    private SingleTypeDeclaration VisitClassDeclaration(ClassDeclarationSyntax @class)
    {
        using var diagnosticBag = DiagnosticBag.Create();
        var name = @class.Identifier.IdentifierName;

        var modifiers = @class.Modifiers.ToDeclarationModifiers(diagnosticBag);
        var members = VisitClassChildren(@class.Members);
        var memberNames = GetNonTypeMemberNames(@class.Members);
        return new SingleTypeDeclaration(
            DeclarationKind.Class,
            name,
            new SyntaxReference(@class),
            modifiers,
            SourceLocation.Create(@class.Identifier),
            memberNames,
            members
        )
        {
            Diagnostics = diagnosticBag.ToImmutableAndClear(),
        };
    }

    private SingleTypeDeclaration VisitConceptDeclaration(ConceptDeclarationSyntax concept)
    {
        using var diagnosticBag = DiagnosticBag.Create();
        var name = concept.Identifier.IdentifierName;

        var modifiers = concept.Modifiers.ToDeclarationModifiers(diagnosticBag);
        var members = VisitClassChildren(concept.Members);
        var memberNames = GetNonTypeMemberNames(concept.Members);
        return new SingleTypeDeclaration(
            DeclarationKind.Concept,
            name,
            new SyntaxReference(concept),
            modifiers,
            SourceLocation.Create(concept.Identifier),
            memberNames,
            members
        )
        {
            Diagnostics = diagnosticBag.ToImmutableAndClear(),
        };
    }

    private SingleTypeDeclaration VisitEnumDeclaration(EnumDeclarationSyntax @enum)
    {
        using var diagnosticBag = DiagnosticBag.Create();
        var name = @enum.Identifier.IdentifierName;

        var modifiers = @enum.Modifiers.ToDeclarationModifiers(diagnosticBag);
        var members = VisitClassChildren(@enum.Members);
        var memberNames = GetNonTypeMemberNames(@enum.Ordinals, @enum.Members);
        return new SingleTypeDeclaration(
            DeclarationKind.Enum,
            name,
            new SyntaxReference(@enum),
            modifiers,
            SourceLocation.Create(@enum.Identifier),
            memberNames,
            members
        )
        {
            Diagnostics = diagnosticBag.ToImmutableAndClear(),
        };
    }
}
