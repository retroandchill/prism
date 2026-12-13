// @file LookupOptions.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cysharp.Text;
using Singulink.Enums;
using ZLinq;

namespace Prism.Compiler.Binding;

[Flags]
internal enum LookupCandidateKinds : byte
{
    None = 0,
    Namespace = 1 << 0,
    Type = 1 << 1,
    Value = 1 << 2,
    Callable = 1 << 3,
    Label = 1 << 4,

    NamespaceOrType = Namespace | Type,
    ValueOrCallable = Value | Callable,
    AnyNonLabel = Namespace | Type | Value | Callable,
    Any = AnyNonLabel | Label,
}

[Flags]
internal enum LookupConstraints : ushort
{
    None = 0,
    MustBeInvocableIfMember = 1 << 0,
    MustBeInstance = 1 << 1,
    MustNotBeInstance = 1 << 2,
    MustNotBeParameter = 1 << 3,
    IncludeLesserArityFunctions = 1 << 4,
    UseBaseReferenceAccessibility = 1 << 5,
    AttributeTypeOnly = 1 << 6,
    MustBeConstructibleIfType = 1 << 7,
}

internal readonly struct LookupOptions
{
    private readonly LookupCandidateKinds _consideredKinds;
    private readonly LookupCandidateKinds _acceptedKinds;
    private readonly LookupConstraints _constraints;

    public LookupOptions(
        LookupCandidateKinds consideredKinds,
        LookupCandidateKinds acceptedKinds,
        LookupConstraints constraints = LookupConstraints.None
    )
    {
        Validate(consideredKinds, acceptedKinds, constraints);
        _consideredKinds = consideredKinds;
        _acceptedKinds = acceptedKinds;
        _constraints = constraints;
    }

    public LookupOptions(LookupCandidateKinds acceptedKinds, LookupConstraints constraints = LookupConstraints.None)
    {
        _consideredKinds = LookupCandidateKinds.Any;
        _acceptedKinds = acceptedKinds;
        _constraints = constraints;
    }

    [Conditional("DEBUG")]
    private static void Validate(
        LookupCandidateKinds consideredKinds,
        LookupCandidateKinds acceptedKinds,
        LookupConstraints constraints
    )
    {
        if ((acceptedKinds & ~consideredKinds) != 0)
        {
            throw new ArgumentException("Accepted kinds must be a subset of considered kinds.", nameof(acceptedKinds));
        }

        if (acceptedKinds == LookupCandidateKinds.None)
        {
            throw new ArgumentException("Accepted kinds must not be empty.", nameof(acceptedKinds));
        }

        const LookupCandidateKinds label = LookupCandidateKinds.Label;
        if (consideredKinds.HasFlag(label) && consideredKinds != label)
        {
            throw new ArgumentException(
                "Label lookup cannot be combined with other considered kinds.",
                nameof(consideredKinds)
            );
        }

        if (acceptedKinds.HasFlag(label) && acceptedKinds != label)
        {
            throw new ArgumentException(
                "Label lookup cannot be combined with other accepted kinds.",
                nameof(acceptedKinds)
            );
        }

        const LookupConstraints instanceConstraints =
            LookupConstraints.MustBeInstance | LookupConstraints.MustNotBeInstance;
        if ((constraints & instanceConstraints) == instanceConstraints)
        {
            throw new ArgumentException(
                "Lookup constraints cannot require both instance and non-instance symbols.",
                nameof(constraints)
            );
        }

        if (
            constraints.HasFlag(LookupConstraints.AttributeTypeOnly)
            && !acceptedKinds.HasFlag(LookupCandidateKinds.Type)
        )
        {
            throw new ArgumentException(
                "AttributeTypeOnly requires accepted kinds to include Type.",
                nameof(acceptedKinds)
            );
        }
    }

    public static LookupOptions NamespacesOrTypesOnly(LookupConstraints constraints = LookupConstraints.None)
    {
        return new LookupOptions(
            LookupCandidateKinds.NamespaceOrType,
            LookupCandidateKinds.NamespaceOrType,
            constraints
        );
    }

    public static LookupOptions NamespacesOnly(LookupConstraints constraints = LookupConstraints.None)
    {
        return new LookupOptions(LookupCandidateKinds.NamespaceOrType, LookupCandidateKinds.Namespace, constraints);
    }

    public static LookupOptions TypesOnly(LookupConstraints constraints = LookupConstraints.None)
    {
        return new LookupOptions(LookupCandidateKinds.NamespaceOrType, LookupCandidateKinds.Type, constraints);
    }

    public static LookupOptions ValuesOnly(LookupConstraints constraints = LookupConstraints.None)
    {
        return new LookupOptions(LookupCandidateKinds.Value, constraints);
    }

    public static LookupOptions CallablesOnly(LookupConstraints constraints = LookupConstraints.None)
    {
        return new LookupOptions(LookupCandidateKinds.ValueOrCallable, constraints);
    }

    public static LookupOptions CallableOrConstructible(LookupConstraints constraints = LookupConstraints.None)
    {
        return new LookupOptions(
            LookupCandidateKinds.ValueOrCallable | LookupCandidateKinds.Type,
            constraints | LookupConstraints.MustBeInvocableIfMember | LookupConstraints.MustBeConstructibleIfType
        );
    }

    public static LookupOptions TypeOrValue(LookupConstraints constraints = LookupConstraints.None)
    {
        return new LookupOptions(LookupCandidateKinds.Type | LookupCandidateKinds.Value, constraints);
    }

    public static LookupOptions LabelsOnly(LookupConstraints constraints = LookupConstraints.None)
    {
        return new LookupOptions(LookupCandidateKinds.Label, constraints);
    }

    public bool Considers(LookupCandidateKinds kinds)
    {
        return _consideredKinds.HasAllFlags(kinds);
    }

    public bool ConsidersAny(LookupCandidateKinds kinds)
    {
        return _consideredKinds.HasAnyFlag(kinds);
    }

    public bool OnlyConsiders(LookupCandidateKinds kinds)
    {
        return _consideredKinds == kinds;
    }

    public bool Accepts(LookupCandidateKinds kinds)
    {
        return _acceptedKinds.HasAllFlags(kinds);
    }

    public bool HasConstraints(LookupConstraints constraint)
    {
        return _constraints.HasAllFlags(constraint);
    }
}

internal static class LookupCandidateKindExtensions
{
    public static string ToDisplayString(this LookupCandidateKinds kinds)
    {
        var result = new List<string>();
        if (kinds.HasFlag(LookupCandidateKinds.Namespace))
            result.Add("namespace");
        if (kinds.HasFlag(LookupCandidateKinds.Type))
            result.Add("type");
        if (kinds.HasFlag(LookupCandidateKinds.Value))
            result.Add("value");
        if (kinds.HasFlag(LookupCandidateKinds.Callable))
            result.Add("callable");

        switch (result.Count)
        {
            case 0:
                return "none";
            case 1:
                return result[0];
            case 2:
                return $"{result[0]} or {result[2]}";
        }

        using var builder = ZString.CreateStringBuilder();
        foreach (var (i, str) in result.AsValueEnumerable().Index())
        {
            if (i > 0)
            {
                builder.Append(i == result.Count - 1 ? ", or " : ", ");
            }

            builder.Append(str);
        }

        return builder.ToString();
    }
}
