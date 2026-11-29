using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Prism.Compiler.Binding;
using Prism.Diagnostics;
using Prism.Semantic.Symbols;
using Prism.Syntax;
using ZLinq;

namespace Prism.Compiler.Symbols.Source;

internal sealed class SourceFunctionSymbol(
    Compilation compilation,
    MemberContainerSymbol containingSymbol,
    FunctionDeclarationSyntax syntax
) : SourceFunctionSymbolBase(compilation, containingSymbol, syntax)
{
    public override string Name => Syntax.Identifier.IdentifierName;

    public override string MetadataName
    {
        get
        {
            if (field is not null)
                return field;

            Interlocked.CompareExchange(ref field, ProduceMetadataName(Syntax.SyntaxTree), null);
            return field;
        }
    }

    public override FunctionKind Kind => FunctionKind.Ordinary;

    public new FunctionDeclarationSyntax Syntax => Unsafe.As<FunctionDeclarationSyntax>(base.Syntax);

    protected override Location NameLocation => Syntax.Identifier.Location;

    public override bool IsDefaultDefined => false;

    public override bool IsGeneric => Syntax.GenericParameters is not null;

    protected override TypeSymbol ComputeReturnType(BindingContext context)
    {
        var compilation = DeclaringCompilation;
        Debug.Assert(compilation is not null);

        if (Syntax.ReturnType is null)
        {
            // Omitting the return type just results in void
            return compilation.GetSpecialType(SpecialType.Void);
        }

        var semanticModel = compilation.GetSemanticModel(Syntax.SyntaxTree);
        var binder = semanticModel.GetBinder(Syntax);
        return binder.ResolveType(Syntax.ReturnType.Type, context);
    }

    protected override TypeSymbol ComputeReceiverType(TypeSymbol containerType)
    {
        var compilation = DeclaringCompilation;
        Debug.Assert(compilation is not null);

        if (Syntax.RefQualifier is null)
        {
            return compilation.CreateReferenceTypeSymbol(containerType);
        }

        return Syntax.RefQualifier.Value.Kind switch
        {
            SyntaxKind.MutableKeyword => compilation.CreateReferenceTypeSymbol(containerType, true),
            SyntaxKind.ValueKeyword => containerType,
            _ => throw new InvalidOperationException("Invalid ref qualifier"),
        };
    }

    protected override ImmutableArray<ParameterSymbol> ComputeParameters(BindingContext context)
    {
        var source = Syntax.Parameters.Parameters;
        return CreateParametersFromSource(source, context);
    }

    protected override ImmutableArray<GenericParameterSymbol> ComputeGenericParameters(BindingContext context)
    {
        if (Syntax.GenericParameters is not { Parameters: { Count: > 0 } parameters })
            return [];

        var result = new GenericParameterSymbol[parameters.Count];

        var seenNames = new HashSet<string>();
        foreach (var (i, parameter) in parameters.AsValueEnumerable().Index())
        {
            GenericParameterSymbol symbol = parameter switch
            {
                TypeParameterSyntax typeParam => new SourceTypeParameterSymbol(
                    DeclaringCompilation,
                    typeParam,
                    PublicSymbol,
                    i
                ).PublicSymbol,
                ConstantParameterSyntax constParam => new SourceConstantParameterSymbol(
                    DeclaringCompilation,
                    constParam,
                    PublicSymbol,
                    i
                ).PublicSymbol,
            };
            result[i] = symbol;

            if (!seenNames.Add(symbol.Name))
            {
                context.ReportDiagnostic(Diagnostic.DuplicateDeclaration(symbol.FirstLocation(), symbol.Name));
            }
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(result);
    }

    protected override void FunctionChecks(BindingContext context)
    {
        var compilation = DeclaringCompilation;
        Debug.Assert(compilation is not null);
        var intrinsicAttribute = compilation.GetWellKnownAttribute(WellKnownAttribute.Intrinsic);

        switch (this)
        {
            case { IsExtern: true, Syntax.Body: not null }:
                context.ReportDiagnostic(Diagnostic.ExternFunctionWithBody(Syntax.Location, Name));
                break;
            case { IsExtern: false, Syntax.Body: null }
                when GetAttributes().All(a => a.Attribute != intrinsicAttribute):
                context.ReportDiagnostic(Diagnostic.FunctionWithoutBody(Syntax.Location, Name));
                break;
        }
    }
}
