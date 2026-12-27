using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Prism.BoundTree;
using Prism.Compiler.Diagnostics;
using Prism.Compiler.Symbols;
using Prism.Diagnostics;
using Prism.Semantic;
using Prism.Semantic.Symbols;
using Prism.Syntax;
using Prism.Utils;
using ZLinq;

namespace Prism.Compiler.Binding.Semantics.OverloadResolution;

internal readonly record struct CallArgument(string? Name, BoundExpression Expression);

internal readonly record struct ResolvedOverload(FunctionSymbol Function, ImmutableArray<BoundExpression> Arguments);

internal readonly record struct ResolvedPropertyAccess(FunctionSymbol? Getter, FunctionSymbol? Setter);

internal sealed class OverloadResolver(IOverloadResolutionHost host)
{
    private readonly record struct OverloadMatchScore(
        int ConversionCost,
        int NakedInferenceCount,
        int NestedInferenceCount
    ) : IComparable<OverloadMatchScore>
    {
        public int CompareTo(OverloadMatchScore other)
        {
            var conversionCostComparison = ConversionCost.CompareTo(other.ConversionCost);
            if (conversionCostComparison != 0)
                return conversionCostComparison;
            var nakedInferenceCountComparison = NakedInferenceCount.CompareTo(other.NakedInferenceCount);
            return nakedInferenceCountComparison != 0
                ? nakedInferenceCountComparison
                : NestedInferenceCount.CompareTo(other.NestedInferenceCount);
        }
    }

    private struct MatchScoreBuilder
    {
        public int ConversionCost { get; set; }
        public int NakedInferenceCount { get; set; }
        public int NestedInferenceCount { get; set; }

        public OverloadMatchScore Build() => new(ConversionCost, NakedInferenceCount, NestedInferenceCount);
    }

    private readonly record struct OverloadResolutionResult(ResolvedOverload Match, OverloadMatchScore Score);

    private enum CandidateState
    {
        Unchecked,
        Rejected,
        Applicable,
    }

    private sealed class CandidateAnalysis
    {
        public required FunctionSymbol Function { get; init; }

        public FunctionSymbol ConstructedFunction
        {
            get => field ?? Function;
            set;
        }

        public required SyntaxNode CallSyntax { get; init; }

        public Location Location => CallSyntax.Location;

        public CandidateState State { get; set; } = CandidateState.Unchecked;
        public int? ReceiverRank { get; set; }

        public ImmutableArray<BoundExpression> MappedArguments { get; set; }

        public OverloadMatchScore Score { get; set; }

        public ImmutableArray<Diagnostic> Diagnostics { get; set; }

        public bool IsStructurallyCallable => ReceiverRank is not null && !MappedArguments.IsDefault;

        public bool IsApplicable => State == CandidateState.Applicable;

        public ResolvedOverload ResolvedOverload => new(ConstructedFunction, MappedArguments.NullToEmpty());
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
        var receiverForm = receiver?.ReceiverForm;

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
            var group in candidateAnalyses
                .Where(a => a.IsApplicable)
                .GroupBy(a => a.ReceiverRank)
                .OrderBy(g => g.Key)
                .SelectMany(a => a.GroupBy(b => b.Score).OrderByDescending(g => g.Key))
        )
        {
            var matches = group.ToImmutableArray();
            validAnalyses += matches.Length;
            firstValidCandidate ??= matches.FirstOrDefault();
            switch (matches.Length)
            {
                case 1:
                {
                    var candidate = matches[0];
                    context.Diagnostics?.AddRange(candidate.Diagnostics);
                    return candidate.ResolvedOverload;
                }
                case > 1:
                {
                    var match = matches[0].ResolvedOverload;
                    var realized = RealizeSpeculativeBindingForDiagnostics(arguments, context);
                    context.Diagnostics?.Add(
                        Diagnostic.AmbiguousOverloadDefined(overloadSyntax.Location, [.. realized.Select(a => a.Type)])
                    );
                    return match;
                }
            }
        }

        if (candidateAnalyses.Count == 1)
        {
            firstValidCandidate = candidateAnalyses[0];
            context.Diagnostics?.AddRange(firstValidCandidate.Diagnostics);
            return firstValidCandidate.ResolvedOverload;
        }

        if (validAnalyses > 0)
        {
            Debug.Assert(firstValidCandidate is not null);
            context.Diagnostics?.AddRange(firstValidCandidate.Diagnostics);
            return firstValidCandidate.ResolvedOverload;
        }

        var diagnosticArguments = RealizeSpeculativeBindingForDiagnostics(arguments, context);
        context.Diagnostics?.Add(
            hadStructurallyCallableCandidate
                ? Diagnostic.NoOverloadForArgTypes(
                    overloadSyntax.Location,
                    [.. diagnosticArguments.Select(x => x.Type)]
                )
                : Diagnostic.NoOverloadMatchingArgCount(overloadSyntax.Location, arguments.Length)
        );

        return new ResolvedOverload(candidates[0], diagnosticArguments);
    }

    public ResolvedPropertyAccess ResolvePropertyAccess(PropertySymbol property, BoundExpression receiver)
    {
        Debug.Assert(!property.IsStatic);

        var receiverForm = receiver.ReceiverForm;
        FunctionSymbol? selectedGetter = null;
        var getters = property.GetMethods;
        if (!getters.IsEmpty)
        {
            Span<(int Index, int Rank)> ranks = stackalloc (int, int)[getters.Length];
            var nextIndex = 0;
            foreach (var (i, getter) in getters.AsValueEnumerable().Index())
            {
                if (GetReceiverRank(receiverForm, getter.ReceiverQualifier) is { } rank)
                {
                    ranks[nextIndex++] = (i, rank);
                }
            }

            ranks = ranks[..nextIndex];
            if (!ranks.IsEmpty)
            {
                ranks.Sort((a, b) => a.Rank.CompareTo(b.Rank));
                selectedGetter = getters[ranks[0].Index];
            }
        }

        // ReSharper disable once InvertIf
        if (property.SetMethod is { } setter)
        {
            if (GetReceiverRank(receiverForm, setter.ReceiverQualifier) is not null)
            {
                return new ResolvedPropertyAccess(selectedGetter, setter);
            }
        }

        return new ResolvedPropertyAccess(selectedGetter, null);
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
        AnalyzeGenericParameters(analysis, explicitGenericArgs, bindingContext);
        AnalyzeParameters(
            analysis,
            arguments,
            candidate.Arity - explicitGenericArgs.Length,
            overloadSyntax,
            bindingContext
        );

        if (analysis.ConstructedFunction.IsGeneric)
        {
            var diagnostics = ConstraintChecker.CheckConstraints(analysis.ConstructedFunction);
            bindingContext.Diagnostics?.AddRange(
                diagnostics.Select(x => new Diagnostic(x.Diagnostic, overloadSyntax.Location))
            );
        }

        analysis.Diagnostics = bindingContext.CollectDiagnostics();
        if (analysis.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            analysis.State = CandidateState.Rejected;
        }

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
        var qualifier = analysis.Function.ReceiverQualifier;
        if (qualifier is not ReceiverQualifier.None)
        {
            Debug.Assert(
                receiverForm is not null,
                "We should have already filtered out instance calls in a static context"
            );
            if (GetReceiverRank(receiverForm.Value, qualifier) is not { } rank)
            {
                analysis.State = CandidateState.Rejected;
                context.Diagnostics?.Add(
                    Diagnostic.InvalidReferenceQualification(analysis.Location, analysis.Function)
                );
                return;
            }

            analysis.ReceiverRank = rank;
            return;
        }

        Debug.Assert(!hasExplicitReceiver, "Candidate does not accept an explicit receiver.");
        analysis.ReceiverRank = 0;
    }

    private void AnalyzeGenericParameters(
        CandidateAnalysis analysis,
        ImmutableArray<GenericArgument> explicitGenericArguments,
        BindingContext context
    )
    {
        if (explicitGenericArguments.Length == 0)
            return;

        Debug.Assert(analysis.Function.Arity >= explicitGenericArguments.Length);

        var builder = explicitGenericArguments.ToBuilder();
        var parameters = analysis.Function.GenericParameters;
        var cannotMatch = !BindingHelpers.CheckGenericParameterMatch(
            builder,
            host,
            parameters,
            explicitGenericArguments,
            context
        );

        if (!cannotMatch)
        {
            return;
        }

        var functionArity = analysis.Function.Arity;
        for (var i = explicitGenericArguments.Length; i < functionArity; i++)
        {
            builder.Add(parameters[i]);
        }

        analysis.ConstructedFunction = analysis.Function.Construct(builder.DrainToImmutable());
    }

    private void AnalyzeParameters(
        CandidateAnalysis analysis,
        ImmutableArray<CallArgument> arguments,
        int remainingGenericArguments,
        SyntaxNode overloadSyntax,
        BindingContext context
    )
    {
        var parameters = analysis.ConstructedFunction.Parameters;
        if (parameters.Length < arguments.Length)
        {
            analysis.State = CandidateState.Rejected;
            context.Diagnostics?.Add(
                Diagnostic.IncorrectNumberOfArguments(
                    overloadSyntax.Location,
                    arguments.Length,
                    analysis.Function.Parameters.Length
                )
            );
            return;
        }

        var mappedArguments = ArgumentMapper.TryMapArgumentsToParameters(
            host.Compilation,
            parameters,
            arguments,
            analysis.CallSyntax
        );
        if (mappedArguments is null)
        {
            analysis.State = CandidateState.Rejected;
            context.Diagnostics?.Add(
                Diagnostic.IncorrectNumberOfArguments(
                    overloadSyntax.Location,
                    arguments.Length,
                    analysis.Function.Parameters.Length
                )
            );
            return;
        }

        var mappedImmutable = ImmutableCollectionsMarshal.AsImmutableArray(mappedArguments);

        if (
            TryMatchOverload(analysis.ConstructedFunction, mappedImmutable, remainingGenericArguments, context)
            is not var (resolved, score)
        )
        {
            analysis.State = CandidateState.Rejected;
            return;
        }

        analysis.ConstructedFunction = resolved.Function;
        analysis.MappedArguments = resolved.Arguments;
        analysis.Score = score;
    }

    private static int? GetReceiverRank(ReceiverForm actual, ReceiverQualifier qualifier)
    {
        Debug.Assert(qualifier != ReceiverQualifier.None);

        // ReSharper disable SwitchExpressionHandlesSomeKnownEnumValuesWithExceptionInDefault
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
        // ReSharper restore SwitchExpressionHandlesSomeKnownEnumValuesWithExceptionInDefault
    }

    private OverloadResolutionResult? TryMatchOverload(
        FunctionSymbol overload,
        ImmutableArray<BoundExpression> arguments,
        int genericParametersToInfer,
        BindingContext context
    )
    {
        BoundExpression[]? remappedArgs = null;
        var score = new MatchScoreBuilder();
        var explicitCount = overload.Arity - genericParametersToInfer;
        InferenceSubstitutionMap? substitutionMap = null;
        foreach (var (i, argument) in arguments.AsValueEnumerable().Index())
        {
            var parameter = overload.Parameters[i];
            var parameterType = substitutionMap?.SubstituteType(
                parameter.Type,
                PassthroughSpecializationContext.Instance
            ) ?? parameter.Type;

            if (argument.Type == parameterType)
                continue;

            BoundExpression newExpression;
            bool isSpeculative;

            var mayNeedAdditionalTypeSubstitution =
                genericParametersToInfer > 0 && parameterType.IsOrContainsGenericParameters;
            var speculativeType = !mayNeedAdditionalTypeSubstitution ? parameterType : null;

            if (argument is BoundSpeculativeExpression speculative)
            {
                if (parameter.Type != speculative.DefaultType)
                {
                    score.ConversionCost++;
                }

                newExpression = host.ApplySpeculativeBinding(speculative, speculativeType, context);
                isSpeculative = true;
            }
            else
            {
                newExpression = argument;
                isSpeculative = false;
            }

            if (mayNeedAdditionalTypeSubstitution)
            {
                substitutionMap ??= new InferenceSubstitutionMap();
                if (
                    TryInferGenericArguments(
                        overload,
                        explicitCount,
                        parameterType,
                        newExpression.Type,
                        substitutionMap,
                        ref score
                    )
                )
                {
                    parameterType = newExpression.Type;
                }
            }

            var conversion = host.ClassifyConversion(newExpression.Type, parameterType);
            if (!isSpeculative && !conversion.IsIdentity)
            {
                score.ConversionCost++;
            }

            newExpression = host.AddConversion(newExpression, parameterType, conversion, context);

            if (remappedArgs is null)
            {
                remappedArgs = new BoundExpression[arguments.Length];
                arguments.CopyTo(remappedArgs);
            }

            remappedArgs[i] = newExpression;
        }

        if (substitutionMap is not null)
        {
            overload = overload.ConstructedFrom.Construct([
                .. overload.GenericArguments.Select(x =>
                    substitutionMap.SubstituteGenericArgument(x, PassthroughSpecializationContext.Instance)
                ),
            ]);
        }

        return remappedArgs is not null
            ? new OverloadResolutionResult(
                new ResolvedOverload(overload, ImmutableCollectionsMarshal.AsImmutableArray(remappedArgs)),
                score.Build()
            )
            : new OverloadResolutionResult(new ResolvedOverload(overload, arguments), score.Build());
    }

    private bool TryInferGenericArguments(
        FunctionSymbol overload,
        int explicitCount,
        TypeSymbol parameterType,
        TypeSymbol argumentType,
        InferenceSubstitutionMap substitutionMap,
        ref MatchScoreBuilder score,
        int depth = 0
    )
    {
        var originalParameterType = parameterType;
        parameterType = substitutionMap.SubstituteType(parameterType, PassthroughSpecializationContext.Instance);
        if (!parameterType.IsOrContainsGenericParameters)
            return !ReferenceEquals(parameterType, originalParameterType);

        while (true)
        {
            switch (parameterType)
            {
                case TypeParameterSymbol typeParam:
                {
                    if (
                        typeParam.Ordinal < explicitCount
                        || typeParam.ContainingFunction != overload.OriginalDefinition
                    )
                    {
                        return false;
                    }

                    if (depth == 0)
                    {
                        score.NakedInferenceCount++;
                    }
                    else
                    {
                        score.NestedInferenceCount++;
                    }

                    substitutionMap.TypeMapping.Add(typeParam, argumentType);
                    return true;
                }
                case NamedTypeSymbol { Arity: var arity1 } namedType:
                {
                    if (
                        argumentType is not NamedTypeSymbol { Arity: var arity2 } namedArg
                        || arity1 != arity2
                        || !namedType.ConstructedFrom.Equals(namedArg.ConstructedFrom)
                    )
                    {
                        return false;
                    }

                    var cumulativeResult = true;
                    foreach (
                        var (param, arg) in namedType
                            .GenericArguments.AsValueEnumerable()
                            .Zip(namedArg.GenericArguments.AsValueEnumerable())
                    )
                    {
                        cumulativeResult &= TryInferGenericArguments(
                            overload,
                            explicitCount,
                            param,
                            arg,
                            substitutionMap,
                            ref score,
                            depth + 1
                        );
                    }

                    return cumulativeResult;
                }
                case ReferenceTypeSymbol referenceType:
                    if (argumentType is not ReferenceTypeSymbol referenceArg)
                    {
                        return false;
                    }

                    parameterType = referenceType.ReferencedType;
                    argumentType = referenceArg.ReferencedType;
                    break;
                case NullableTypeSymbol nullableType:
                    if (argumentType is NullableTypeSymbol nullableArg)
                    {
                        argumentType = nullableArg.ElementType;
                    }

                    parameterType = nullableType.ElementType;
                    break;
                case ArrayTypeSymbol arrayType:
                {
                    if (argumentType is not ArrayTypeSymbol arrayArg)
                    {
                        return false;
                    }

                    var elementResult = TryInferGenericArguments(
                        overload,
                        explicitCount,
                        arrayType.ElementType,
                        arrayArg.ElementType,
                        substitutionMap,
                        ref score,
                        depth + 1
                    );
                    var sizeResult = TryInferGenericArguments(
                        overload,
                        explicitCount,
                        arrayType.Size,
                        arrayArg.Size,
                        substitutionMap,
                        ref score
                    );
                    return elementResult || sizeResult;
                }
                default:
                    return false;
            }

            depth++;
        }
    }

    private bool TryInferGenericArguments(
        FunctionSymbol overload,
        int explicitCount,
        GenericArgument parameterArg,
        GenericArgument argumentArg,
        InferenceSubstitutionMap substitutionMap,
        ref MatchScoreBuilder score,
        int depth
    )
    {
        return parameterArg switch
        {
            TypeSymbol type1 => argumentArg is TypeSymbol type2
                && TryInferGenericArguments(overload, explicitCount, type1, type2, substitutionMap, ref score, depth),
            ConstantParameterSymbol constParam1 => argumentArg.TryGetConstantExpression(out var expr)
                && TryInferGenericArguments(overload, explicitCount, constParam1, expr, substitutionMap, ref score),
            _ => false,
        };
    }

    private static bool TryInferGenericArguments(
        FunctionSymbol overload,
        int explicitCount,
        ConstantParameterSymbol constParam,
        ConstantExpression argumentArg,
        InferenceSubstitutionMap substitutionMap,
        ref MatchScoreBuilder score
    )
    {
        if (constParam.Ordinal < explicitCount || constParam.ContainingFunction != overload.OriginalDefinition)
        {
            return false;
        }

        score.NestedInferenceCount++;
        substitutionMap.ConstantMapping.Add(constParam, argumentArg);
        return true;
    }

    private bool TryInferGenericArguments(
        FunctionSymbol overload,
        int explicitCount,
        ArraySize parameterSize,
        ArraySize argumentSize,
        InferenceSubstitutionMap substitutionMap,
        ref MatchScoreBuilder score
    )
    {
        var originalSize = parameterSize;
        parameterSize = substitutionMap.SubstituteArraySize(parameterSize, PassthroughSpecializationContext.Instance);
        if (!parameterSize.ContainsGenericParameters)
            return originalSize != parameterSize;

        if (parameterSize is not ConstantParameterSymbol constParam)
            return false;

        if (constParam.Ordinal < explicitCount || constParam.ContainingFunction != overload.OriginalDefinition)
        {
            return false;
        }

        score.NestedInferenceCount++;
        substitutionMap.ConstantMapping.Add(
            constParam,
            argumentSize.ToConstantExpression(host.Compilation.PointerWidth)
        );
        return true;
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
}
