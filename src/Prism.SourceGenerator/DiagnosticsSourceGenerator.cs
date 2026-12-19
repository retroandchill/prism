using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Prism.Diagnostics;
using Prism.SourceGenerator.Emitters;
using Prism.SourceGenerator.Mappers;
using Prism.SourceGenerator.Resolution;
using Retro.SourceGeneratorUtilities.Utilities.Errors;
using SyntaxKind = Microsoft.CodeAnalysis.CSharp.SyntaxKind;

namespace Prism.SourceGenerator;

[Generator]
public class DiagnosticsSourceGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor MustBeTopLevel = new(
        "PRISM1001",
        "Must Be Top Level",
        "Diagnostic category class '{0}' must be top level",
        "Diagnostics",
        DiagnosticSeverity.Error,
        true
    );
    private static readonly DiagnosticDescriptor MustBePartial = new(
        "PRISM1002",
        "Must Be Partial",
        "Diagnostic category class '{0}' must be partial",
        "Diagnostics",
        DiagnosticSeverity.Error,
        true
    );

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var diagnosticMethods = context.SyntaxProvider.ForAttributeWithMetadataName(
            typeof(DiagnosticCategoryAttribute).FullName!,
            static (n, _) => n is ClassDeclarationSyntax,
            static (ctx, _) =>
                (Syntax: (ClassDeclarationSyntax)ctx.TargetNode, Symbol: (INamedTypeSymbol)ctx.TargetSymbol)
        );

        context.RegisterSourceOutput(diagnosticMethods, (ctx, p) =>
        {
            Execute(ctx, p.Syntax, p.Symbol);
        });
    }

    private static void Execute(
        SourceProductionContext context,
        ClassDeclarationSyntax syntax,
        INamedTypeSymbol categoryClass
    )
    {
        if (categoryClass.ContainingType is not null)
        {
            context.ReportDiagnostic(Diagnostic.Create(MustBeTopLevel, syntax.GetLocation(), categoryClass));
            return;
        }

        if (!syntax.Modifiers.Any(m => m.IsKind(SyntaxKind.PartialKeyword)))
        {
            context.ReportDiagnostic(Diagnostic.Create(MustBePartial, syntax.GetLocation(), categoryClass));
            return;
        }

        var category = DiagnosticCategoryBuilder.Build(categoryClass);
        context.ReportDiagnostics(category);

        var csharpModel = category.Result.ToCSharp();

        using var writer = new CodeWriter();
        writer.WriteLine("#nullable enable");
        writer.WriteLine($"namespace {categoryClass.ContainingNamespace};");
        writer.WriteLine();
        writer.WriteLine($"partial class {categoryClass.Name}");

        using (writer.EnterBlockScope())
        {
            foreach (var diagnostic in csharpModel.Diagnostics)
            {
                writer.EmitDiagnosticDescriptorConstant(diagnostic);
                writer.WriteLine();
            }

            writer.EmitDiagnosticFactories(csharpModel);
        }

        context.AddSource($"{categoryClass.Name}.g.cs", writer.ToString());
    }
}
