using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Prism.BoundTree;
using Prism.Diagnostics;
using Prism.Semantic.Symbols;
using Prism.Syntax;
using ZLinq;

namespace Prism.Compiler.Binding.Semantics.OverloadResolution;

internal readonly record struct CallArgument(string? Name, BoundExpression Expression);

internal readonly record struct ResolvedOverload(FunctionSymbol Function, ImmutableArray<BoundExpression> Arguments);

internal sealed class OverloadResolver(IOverloadResolutionHost host)
{
    private readonly record struct OverloadResolutionResult(ResolvedOverload Match, bool IsExact);

    private enum CandidateState
    {
        Unchecked,
        Rejected,
        Applicable,
    }

    private sealed class CandidateAnalysis
    {
        public required FunctionSymbol Function { get; init; }

        public required SyntaxNode CallSyntax { get; init; }

        public Location Location => CallSyntax.Location;

        public CandidateState State { get; set; } = CandidateState.Unchecked;
        public int? ReceiverRank { get; set; }

        public ImmutableArray<BoundExpression> MappedArguments { get; set; }

        public bool IsExact { get; set; }

        public ImmutableArray<Diagnostic> Diagnostics { get; set; }

        public bool IsStructurallyCallable => ReceiverRank is not null && !MappedArguments.IsDefault;

        public bool IsApplicable => State == CandidateState.Applicable;

        public ResolvedOverload ResolvedOverload
        {
            get
            {
                Debug.Assert(IsApplicable);
                return new ResolvedOverload(Function, MappedArguments);
            }
        }
    }

    private enum ReceiverForm
    {
        RValue,
        ImmutableReference,
        MutableReference,
    }

    private enum ReceiverQualifier
    {
        Value,
        Reference,
        MutableReference,
    }

    public ResolvedOverload ResolveInvocation(
        ImmutableArray<FunctionSymbol> candidates,
        BoundExpression? receiver,
        ImmutableArray<GenericArgument> explicitGenericArgs,
        ImmutableArray<CallArgument> arguments,
        SyntaxNode overloadSyntax,
        BindingContext context
    )
    {
        var hadStructurallyCallableCandidate = false;
        var candidateAnalyses = new List<CandidateAnalysis>();

        var hasExplicitReceiver = receiver is not null;
        receiver ??= host.TryGetImplicitReceiver();
        var receiverForm = GetReceiverForm(receiver);

        foreach (var overload in candidates)
        {
            var analysis = AnalyzeCandidate(
                overload,
                hasExplicitReceiver,
                receiverForm,
                explicitGenericArgs,
                arguments,
                overloadSyntax
            );
            hadStructurallyCallableCandidate = analysis.IsStructurallyCallable;
            candidateAnalyses.Add(analysis);
        }

        var validAnalyses = 0;
        CandidateAnalysis? firstValidCandidate = null;
        foreach (
            var group in candidateAnalyses.Where(a => a.IsApplicable).GroupBy(a => a.ReceiverRank).OrderBy(g => g.Key)
        )
        {
            var exactMatches = group.Where(a => a.IsExact).ToImmutableArray();
            validAnalyses += exactMatches.Length;
            firstValidCandidate ??= exactMatches.FirstOrDefault();
            switch (exactMatches.Length)
            {
                case 1:
                {
                    var candidate = exactMatches[0];
                    context.ReportDiagnostics(candidate.Diagnostics);
                    return candidate.ResolvedOverload;
                }
                case > 1:
                {
                    var match = exactMatches[0].ResolvedOverload;
                    context.ReportDiagnostic(
                        Diagnostic.AmbiguousOverloadDefined(overloadSyntax.Location, GetTypeNames(match.Arguments))
                    );
                    return match;
                }
            }

            var convertibleMatches = group.Where(a => !a.IsExact).ToImmutableArray();
            validAnalyses += convertibleMatches.Length;
            firstValidCandidate ??= convertibleMatches.FirstOrDefault();
            switch (convertibleMatches.Length)
            {
                case 1:
                {
                    var candidate = convertibleMatches[0];
                    context.ReportDiagnostics(candidate.Diagnostics);
                    return candidate.ResolvedOverload;
                }
                case > 1:
                {
                    var realized = RealizeSpeculativeBindingForDiagnostics(arguments, context);
                    context.ReportDiagnostic(
                        Diagnostic.AmbiguousOverloadDefined(overloadSyntax.Location, GetTypeNames(realized))
                    );
                    return convertibleMatches[0].ResolvedOverload;
                }
            }
        }

        if (validAnalyses > 0)
        {
            Debug.Assert(firstValidCandidate is not null);
            context.ReportDiagnostics(firstValidCandidate.Diagnostics);
            return firstValidCandidate.ResolvedOverload;
        }

        var diagnosticArguments = RealizeSpeculativeBindingForDiagnostics(arguments, context);
        context.ReportDiagnostic(
            hadStructurallyCallableCandidate
                ? Diagnostic.NoOverloadForArgTypes(overloadSyntax.Location, GetTypeNames(diagnosticArguments))
                : Diagnostic.NoOverloadMatchingArgCount(overloadSyntax.Location, arguments.Length)
        );

        return new ResolvedOverload(candidates[0], diagnosticArguments);
    }

    private CandidateAnalysis AnalyzeCandidate(
        FunctionSymbol candidate,
        bool hasExplicitReceiver,
        ReceiverForm? receiverForm,
        ImmutableArray<GenericArgument> explicitGenericArgs,
        ImmutableArray<CallArgument> arguments,
        SyntaxNode overloadSyntax
    )
    {
        using var bindingContext = BindingContext.Create();
        var analysis = new CandidateAnalysis { Function = candidate, CallSyntax = overloadSyntax };

        AnalyzeReceiver(analysis, hasExplicitReceiver, receiverForm, bindingContext);
        AnalyzeParameters(analysis, arguments, bindingContext);

        analysis.Diagnostics = bindingContext.CollectDiagnostics();
        if (analysis.State == CandidateState.Unchecked)
        {
            analysis.State = CandidateState.Applicable;
        }
        return analysis;
    }

    private static void AnalyzeReceiver(
        CandidateAnalysis analysis,
        bool hasExplicitReceiver,
        ReceiverForm? receiverForm,
        BindingContext context
    )
    {
        var qualifier = GetReceiverQualifier(analysis.Function);
        if (qualifier is not null)
        {
            Debug.Assert(
                receiverForm is not null,
                "We should have already filtered out instance calls in a static context"
            );
            if (GetReceiverRank(receiverForm.Value, qualifier.Value) is not { } rank)
            {
                analysis.State = CandidateState.Rejected;
                context.ReportDiagnostic(
                    Diagnostic.InvalidReferenceQualification(analysis.Location, analysis.Function.Name)
                );
                return;
            }

            analysis.ReceiverRank = rank;
            return;
        }

        Debug.Assert(!hasExplicitReceiver, "Candidate does not accept an explicit receiver.");
        analysis.ReceiverRank = 0;
    }

    private void AnalyzeParameters(
        CandidateAnalysis analysis,
        ImmutableArray<CallArgument> arguments,
        BindingContext context
    )
    {
        if (analysis.Function.Parameters.Length < arguments.Length)
        {
            analysis.State = CandidateState.Rejected;
            return;
        }

        var mappedArguments = ArgumentMapper.TryMapArgumentsToParameters(
            host.Compilation,
            analysis.Function.Parameters,
            arguments,
            analysis.CallSyntax
        );
        if (mappedArguments is null)
        {
            analysis.State = CandidateState.Rejected;
            return;
        }

        var mappedImmutable = ImmutableCollectionsMarshal.AsImmutableArray(mappedArguments);
        if (TryMatchOverload(analysis.Function, mappedImmutable, context) is not var (resolved, isExact))
        {
            analysis.State = CandidateState.Rejected;
            return;
        }

        analysis.MappedArguments = resolved.Arguments;
        analysis.IsExact = isExact;
    }

    private static ReceiverForm? GetReceiverForm(BoundExpression? expression)
    {
        return expression switch
        {
            null => null,
            { IsAddressable: false } => ReceiverForm.RValue,
            { IsAddressable: true, IsAssignable: false } => ReceiverForm.ImmutableReference,
            { IsAddressable: true, IsAssignable: true } => ReceiverForm.MutableReference,
        };
    }

    private static ReceiverQualifier? GetReceiverQualifier(FunctionSymbol symbol)
    {
        if (symbol.Kind == FunctionKind.Constructor)
            return null;

        return symbol.ReceiverType switch
        {
            null => null,
            ReferenceTypeSymbol { IsMutable: var mutable } => mutable
                ? ReceiverQualifier.MutableReference
                : ReceiverQualifier.Reference,
            _ => ReceiverQualifier.Value,
        };
    }

    private static int? GetReceiverRank(ReceiverForm actual, ReceiverQualifier qualifier)
    {
        return actual switch
        {
            ReceiverForm.RValue => qualifier switch
            {
                ReceiverQualifier.Value => 0,
                ReceiverQualifier.Reference => 1,
                ReceiverQualifier.MutableReference => null,
                _ => throw new ArgumentOutOfRangeException(nameof(qualifier), qualifier, null),
            },
            ReceiverForm.ImmutableReference => qualifier switch
            {
                ReceiverQualifier.Reference => 0,
                ReceiverQualifier.Value => 1,
                ReceiverQualifier.MutableReference => null,
                _ => throw new ArgumentOutOfRangeException(nameof(qualifier), qualifier, null),
            },
            ReceiverForm.MutableReference => qualifier switch
            {
                ReceiverQualifier.MutableReference => 0,
                ReceiverQualifier.Reference => 1,
                ReceiverQualifier.Value => 2,
                _ => throw new ArgumentOutOfRangeException(nameof(qualifier), qualifier, null),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(actual), actual, null),
        };
    }

    private OverloadResolutionResult? TryMatchOverload(
        FunctionSymbol overload,
        ImmutableArray<BoundExpression> arguments,
        BindingContext context
    )
    {
        BoundExpression[]? remappedArgs = null;
        var isExactMatch = true;
        foreach (var (i, argument) in arguments.AsValueEnumerable().Index())
        {
            var parameter = overload.Parameters[i];

            if (argument.Type == parameter.Type)
                continue;

            BoundExpression newExpression;
            bool isSpeculative;
            if (argument is BoundSpeculativeExpression speculative)
            {
                isExactMatch &= parameter.Type == speculative.DefaultType;
                newExpression = host.ApplySpeculativeBinding(speculative, parameter.Type, context);
                isSpeculative = true;
            }
            else
            {
                newExpression = argument;
                isSpeculative = false;
            }

            var conversion = host.ClassifyConversion(newExpression.Type, parameter.Type);
            if (!conversion.IsImplicit)
            {
                return null;
            }

            if (!isSpeculative)
            {
                isExactMatch &= conversion.IsIdentity;
            }

            newExpression = host.AddConversion(newExpression, parameter.Type, conversion, context);

            if (remappedArgs is null)
            {
                remappedArgs = new BoundExpression[arguments.Length];
                arguments.CopyTo(remappedArgs);
            }

            remappedArgs[i] = newExpression;
        }

        return remappedArgs is not null
            ? new OverloadResolutionResult(
                new ResolvedOverload(overload, ImmutableCollectionsMarshal.AsImmutableArray(remappedArgs)),
                isExactMatch
            )
            : new OverloadResolutionResult(new ResolvedOverload(overload, arguments), isExactMatch);
    }

    private ImmutableArray<BoundExpression> RealizeSpeculativeBindingForDiagnostics(
        ImmutableArray<CallArgument> arguments,
        BindingContext context
    )
    {
        var realized = new BoundExpression[arguments.Length];
        foreach (var (i, argument) in arguments.AsValueEnumerable().Index())
        {
            realized[i] = host.ApplySpeculativeBinding(argument.Expression, null, context);
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(realized);
    }

    private static string GetTypeNames(ImmutableArray<BoundExpression> arguments)
    {
        return string.Join(", ", arguments.Select(a => a.Type.Name));
    }
}
