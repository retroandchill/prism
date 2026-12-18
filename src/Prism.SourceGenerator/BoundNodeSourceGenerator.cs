// @file BoundNodeSourceGenerator.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis;
using Prism.SourceGenerator.Utilities;
using ZLinq;

namespace Prism.SourceGenerator;

[Generator]
public sealed class BoundNodeSourceGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor Descriptor = new(
        "PRISM0001",
        "BoundNodeSourceGenerator",
        "Cannot find a matching property for {0}",
        "BoundNodeSourceGenerator",
        DiagnosticSeverity.Error,
        true
    );

    private readonly ConcurrentDictionary<
        INamedTypeSymbol,
        (IMethodSymbol, ImmutableArray<IPropertySymbol>)
    > _childrenCache = new(SymbolEqualityComparer.Default);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var provider = context.CompilationProvider.SelectMany(
            (c, _) =>
            {
                return c.GetSymbolsWithName("BoundNode", SymbolFilter.Type)
                    .OfType<INamedTypeSymbol>()
                    .Where(s => s.IsClosed);
            }
        );

        context.RegisterSourceOutput(provider, Execute);
    }

    private void Execute(SourceProductionContext context, INamedTypeSymbol underlyingType)
    {
        var allChildren = GetAllChildren(underlyingType, context.CancellationToken).ToImmutableArray();

        using var codeWriter = new CodeWriter();
        foreach (var child in allChildren)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (GenerateChildHelperMethods(codeWriter, child, context))
            {
                context.AddSource($"{child.Name}.g.cs", codeWriter.ToString());
            }

            codeWriter.Clear();
        }

        CreateBoundTreeRewriter(codeWriter, underlyingType, allChildren);
        context.AddSource("BoundTreeRewriter.g.cs", codeWriter.ToString());
    }

    private static IEnumerable<INamedTypeSymbol> GetAllChildren(
        INamedTypeSymbol baseType,
        CancellationToken cancellationToken
    )
    {
        Debug.Assert(baseType.IsClosed);
        var closedDerivedTypeInfo = baseType.GetClosedDerivedTypeInfo(cancellationToken);

        foreach (var type in closedDerivedTypeInfo.ClosedDerivedTypes)
        {
            yield return type;

            if (!type.IsClosed)
                continue;

            foreach (var childType in GetAllChildren(type, cancellationToken))
            {
                yield return childType;
            }
        }
    }

    private bool GenerateChildHelperMethods(
        CodeWriter codeWriter,
        INamedTypeSymbol type,
        SourceProductionContext context
    )
    {
        codeWriter.WriteLine("#nullable enable");
        codeWriter.WriteLine($"namespace {type.ContainingNamespace};");
        codeWriter.WriteLine();

        codeWriter.WriteLine($"partial class {type.Name}");
        using var blockScope = codeWriter.EnterBlockScope();

        if (!type.IsAbstract)
            return GenerateConcreteHelperMethods(codeWriter, type, context);

        codeWriter.WriteLine($"public abstract override {type.Name} WithErrors();");

        if (!IsOrDerivedFromBoundExpression(type))
            return true;
        var typeProperty = GetAllMembers(type).OfType<IPropertySymbol>().FirstOrDefault(m => m.Name == "Type");
        Debug.Assert(typeProperty is not null);

        var @override = type.Name == "BoundExpression" ? "" : " override";
        codeWriter.WriteLine($"public abstract{@override} {type.Name} WithType({typeProperty!.Type} type);");

        return true;
    }

    private static bool IsOrDerivedFromBoundExpression(INamedTypeSymbol type)
    {
        for (var t = type; t is not null; t = t.BaseType)
        {
            if (t.Name == "BoundExpression")
                return true;
        }

        return false;
    }

    private bool GenerateConcreteHelperMethods(
        CodeWriter codeWriter,
        INamedTypeSymbol type,
        SourceProductionContext context
    )
    {
        if (!GetTargetConstructorAndProperties(type, context, out var targetConstructor, out var matchingProperties))
            return false;

        _childrenCache.TryAdd(
            type,
            (targetConstructor, ImmutableCollectionsMarshal.AsImmutableArray(matchingProperties))
        );

        CreateWithErrorsBody(codeWriter, type, matchingProperties);

        if (IsOrDerivedFromBoundExpression(type))
        {
            codeWriter.WriteLine();
            CreateWithTypeMethod(codeWriter, type, matchingProperties);
        }

        codeWriter.WriteLine();
        CreateUpdateMethod(codeWriter, type, targetConstructor, matchingProperties);

        return true;
    }

    private static bool GetTargetConstructorAndProperties(
        INamedTypeSymbol type,
        SourceProductionContext context,
        out IMethodSymbol targetConstructor,
        out IPropertySymbol[] matchingProperties
    )
    {
        targetConstructor = type.GetMembers()
            .OfType<IMethodSymbol>()
            .Where(m => m.MethodKind == MethodKind.Constructor)
            .OrderByDescending(m => m.Parameters.Length)
            .First();

        matchingProperties = new IPropertySymbol[targetConstructor.Parameters.Length];
        var missingMatch = false;
        foreach (var (i, param) in targetConstructor.Parameters.AsValueEnumerable().Index())
        {
            var property = GetAllMembers(type)
                .OfType<IPropertySymbol>()
                .FirstOrDefault(p => p.Name.Equals(param.Name, StringComparison.OrdinalIgnoreCase));

            if (property is not null)
            {
                matchingProperties[i] = property;
            }
            else
            {
                missingMatch = true;
                context.ReportDiagnostic(Diagnostic.Create(Descriptor, param.Locations[0], param.Name));
            }
        }

        return !missingMatch;
    }

    private static IEnumerable<ISymbol> GetAllMembers(INamedTypeSymbol type)
    {
        while (true)
        {
            foreach (var member in type.GetMembers())
                yield return member;

            if (type.BaseType is null)
                yield break;

            type = type.BaseType;
        }
    }

    private static void CreateWithErrorsBody(
        CodeWriter codeWriter,
        INamedTypeSymbol type,
        IPropertySymbol[] matchingProperties
    )
    {
        codeWriter.WriteLine($"public override {type.Name} WithErrors()");
        using var methodScope = codeWriter.EnterBlockScope();
        codeWriter.WriteLine("if (HasErrors)");
        using (codeWriter.EnterIndentationScope())
            codeWriter.WriteLine("return this;");

        codeWriter.WriteLine();
        codeWriter.Write($"return new {type.Name}(");
        foreach (var (i, property) in matchingProperties.AsValueEnumerable().Index())
        {
            if (i > 0)
                codeWriter.Write(", ");

            codeWriter.Write($"{property.Name}");
        }
        codeWriter.WriteLine(")");
        using (codeWriter.EnterBlockScope(true))
        {
            codeWriter.WriteLine("HasErrors = true");
        }
    }

    private static void CreateWithTypeMethod(
        CodeWriter codeWriter,
        INamedTypeSymbol type,
        IPropertySymbol[] matchingProperties
    )
    {
        var typeProperty = GetAllMembers(type).OfType<IPropertySymbol>().FirstOrDefault(m => m.Name == "Type");
        Debug.Assert(typeProperty is not null);

        codeWriter.WriteLine($"public override {type.Name} WithType({typeProperty!.Type} type)");
        using var methodScope = codeWriter.EnterBlockScope();

        var typeIndex = matchingProperties.ToList().IndexOf(typeProperty);
        if (typeIndex == -1)
        {
            codeWriter.WriteLine(
                $"throw new InvalidOperationException(\"{type.Name} does not have a Type property that can be independently set.\");"
            );
            return;
        }

        codeWriter.WriteLine("if (ReferenceEquals(Type, type))");
        using (codeWriter.EnterIndentationScope())
        {
            codeWriter.WriteLine("return this;");
        }

        codeWriter.Write($"return new {type.Name}(");
        foreach (var (i, property) in matchingProperties.AsValueEnumerable().Index())
        {
            if (i > 0)
                codeWriter.Write(", ");

            if (SymbolEqualityComparer.Default.Equals(property, typeProperty))
            {
                codeWriter.Write("type");
            }
            else
            {
                codeWriter.Write($"{property.Name}");
            }
        }
        codeWriter.WriteLine(")");
        using (codeWriter.EnterBlockScope(true))
        {
            codeWriter.WriteLine("HasErrors = HasErrors");
        }
    }

    private static void CreateUpdateMethod(
        CodeWriter codeWriter,
        INamedTypeSymbol type,
        IMethodSymbol targetConstructor,
        IPropertySymbol[] matchingProperties
    )
    {
        codeWriter.Write($"public {type.Name} Update(");
        foreach (var (i, param) in targetConstructor.Parameters.AsValueEnumerable().Skip(2).Index())
        {
            if (i > 0)
                codeWriter.Write(", ");

            codeWriter.Write($"{param.Type} {param.Name}");
        }
        codeWriter.WriteLine(")");
        using var methodScope = codeWriter.EnterBlockScope();

        codeWriter.Write("if (");
        foreach (
            var (i, (param, property)) in targetConstructor
                .Parameters.AsValueEnumerable()
                .Zip(matchingProperties.AsValueEnumerable())
                .Skip(2)
                .Index()
        )
        {
            if (i > 0)
                codeWriter.Write(" && ");

            if (param.Type.IsReferenceType)
            {
                codeWriter.Write($"ReferenceEquals({property.Name}, {param.Name})");
            }
            else
            {
                codeWriter.Write($"{property.Name} == {param.Name}");
            }
        }
        codeWriter.WriteLine(")");
        using (codeWriter.EnterIndentationScope())
        {
            codeWriter.WriteLine("return this;");
        }

        codeWriter.WriteLine();

        codeWriter.Write($"return new {type.Name}(");
        foreach (
            var (i, (param, property)) in targetConstructor
                .Parameters.AsValueEnumerable()
                .Zip(matchingProperties.AsValueEnumerable())
                .Index()
        )
        {
            if (i > 0)
                codeWriter.Write(", ");

            if (i > 1)
            {
                codeWriter.Write($"{param.Name}");
            }
            else
            {
                codeWriter.Write($"{property.Name}");
            }
        }
        codeWriter.WriteLine(")");
        using (codeWriter.EnterBlockScope(true))
        {
            codeWriter.WriteLine("HasErrors = HasErrors");
        }
    }

    private void CreateBoundTreeRewriter(
        CodeWriter codeWriter,
        INamedTypeSymbol baseType,
        ImmutableArray<INamedTypeSymbol> types
    )
    {
        codeWriter.WriteLine("#nullable enable");
        codeWriter.WriteLine("using System.Diagnostics.CodeAnalysis;");
        codeWriter.WriteLine();
        codeWriter.WriteLine("namespace Prism.BoundTree;");
        codeWriter.WriteLine();
        codeWriter.WriteLine("internal abstract partial class BoundTreeRewriter");
        using var classScope = codeWriter.EnterBlockScope();

        const string speculativeName = "BoundSpeculativeExpression";
        var boundSpeculativeExpression = types.FirstOrDefault(t => t.Name == speculativeName);

        var boundExpression = types.FirstOrDefault(t => t.Name == "BoundExpression");
        var boundStatement = types.FirstOrDefault(t => t.Name == "BoundStatement");

        var nonSpeculative = types.Where(t => !t.IsDerivedFrom(boundSpeculativeExpression)).ToImmutableArray();
        var concreteChildren = nonSpeculative.Where(t => !t.IsAbstract).ToImmutableArray();

        codeWriter.WriteLine("[return: NotNullIfNotNull(nameof(node))]");
        codeWriter.WriteLine($"public {baseType}? Visit({baseType}? node)");
        using (codeWriter.EnterBlockScope())
        {
            EmitConcreteVisitExpression(concreteChildren, boundSpeculativeExpression);
        }

        codeWriter.WriteLine();

        foreach (var child in nonSpeculative)
        {
            codeWriter.WriteLine("[return: NotNullIfNotNull(nameof(node))]");
            var thisBase = GetBaseThis(child);
            codeWriter.WriteLine($"public {thisBase}? Visit({child}? node)");
            using var methodScope = codeWriter.EnterBlockScope();

            if (!child.IsAbstract)
            {
                codeWriter.WriteLine("if (node is null)");
                using (codeWriter.EnterIndentationScope())
                {
                    codeWriter.WriteLine("return null;");
                }

                codeWriter.WriteLine();
                var nameSpan = child.Name.AsSpan()[5..];
                codeWriter.WriteLine($"return Visit{nameSpan}(node);");
                continue;
            }

            var children = concreteChildren.Where(c => c.IsDerivedFrom(child)).ToImmutableArray();
            EmitConcreteVisitExpression(
                children,
                child.IsDerivedFrom(boundSpeculativeExpression) ? boundSpeculativeExpression : null
            );
        }

        foreach (var child in concreteChildren)
        {
            var nameSpan = child.Name.AsSpan()[5..];
            var thisBase = GetBaseThis(child);
            codeWriter.WriteLine($"protected virtual {thisBase} Visit{nameSpan}({child} node)");
            using var methodScope = codeWriter.EnterBlockScope();

            if (!_childrenCache.TryGetValue(child, out var result))
            {
                codeWriter.WriteLine("throw new NotImplementedException();");
                continue;
            }

            var (_, matchingProperties) = result;

            foreach (var property in matchingProperties.AsValueEnumerable().Skip(2))
            {
                if (!ShouldVisitType(property.Type, out var visitMethodName))
                    continue;

                codeWriter.WriteLine($"var new{property.Name} = {visitMethodName}(node.{property.Name});");
            }

            codeWriter.Write("return node.Update(");
            foreach (var (i, property) in matchingProperties.AsValueEnumerable().Skip(2).Index())
            {
                if (i > 0)
                    codeWriter.Write(", ");

                if (!ShouldVisitType(property.Type, out _))
                {
                    codeWriter.Write($"node.{property.Name}");
                }
                else
                {
                    var propBase = GetBaseThis((INamedTypeSymbol)property.Type);
                    if (!SymbolEqualityComparer.Default.Equals(propBase, property.Type))
                    {
                        codeWriter.Write($"({property.Type}) ");
                    }

                    codeWriter.Write($"new{property.Name}");
                }
            }
            codeWriter.WriteLine(");");
        }

        return;

        bool ShouldVisitType(ITypeSymbol typeSymbol, [NotNullWhen(true)] out string? visitMethodName)
        {
            if (typeSymbol is not INamedTypeSymbol namedTypeSymbol)
            {
                visitMethodName = null;
                return false;
            }

            if (namedTypeSymbol.IsDerivedFrom(baseType))
            {
                visitMethodName = "Visit";
                return true;
            }

            if (typeSymbol.Name.EndsWith("Symbol"))
            {
                visitMethodName = $"Visit{typeSymbol.Name}";
                return true;
            }

            if (typeSymbol.Name.StartsWith("ImmutableArray"))
            {
                visitMethodName = "VisitList";
                return true;
            }

            visitMethodName = null;
            return false;
        }

        void EmitConcreteVisitExpression(
            ImmutableArray<INamedTypeSymbol> namedTypeSymbols,
            INamedTypeSymbol? speculative
        )
        {
            codeWriter.WriteLine("return node switch");
            using var switchScope = codeWriter.EnterBlockScope(true);
            codeWriter.WriteLine("null => null,");
            foreach (var child in namedTypeSymbols)
            {
                var nameSpan = child.Name.AsSpan()[5..];
                codeWriter.WriteLine($"{child} n => Visit{nameSpan}(n),");
            }

            if (speculative is not null)
            {
                codeWriter.WriteLine(
                    $"{speculative} => throw new InvalidOperationException("
                        + $"\"Speculative expressions should not live long enough to get here\"),"
                );
            }
        }

        INamedTypeSymbol? GetBaseThis(INamedTypeSymbol child)
        {
            return child.IsDerivedFrom(boundExpression) ? boundExpression
                : child.IsDerivedFrom(boundStatement) ? boundStatement
                : child;
        }
    }
}
