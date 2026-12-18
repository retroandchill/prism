// @file BoundNodeSourceGenerator.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using Microsoft.CodeAnalysis;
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

    private static void Execute(SourceProductionContext context, INamedTypeSymbol underlyingType)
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

    private static bool GenerateChildHelperMethods(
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

    private static bool GenerateConcreteHelperMethods(
        CodeWriter codeWriter,
        INamedTypeSymbol type,
        SourceProductionContext context
    )
    {
        var targetConstructor = type.GetMembers()
            .OfType<IMethodSymbol>()
            .Where(m => m.MethodKind == MethodKind.Constructor)
            .OrderByDescending(m => m.Parameters.Length)
            .First();

        var matchingProperties = new IPropertySymbol[targetConstructor.Parameters.Length];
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

        if (missingMatch)
            return false;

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
}
