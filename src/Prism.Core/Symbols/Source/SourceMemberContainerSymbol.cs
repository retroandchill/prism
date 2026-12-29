// @file MemberContainerSymbolData.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Prism.Binding;
using Prism.Diagnostics;
using Prism.Utils;
using ZLinq;

namespace Prism.Symbols.Source;

internal static class SourceMemberContainerSymbol
{
    public static void ValidateMembers(string name, ImmutableArray<Symbol> members, BindingContext context)
    {
        if (members.Length == 1)
            return;

        Dictionary<OverloadSignature, List<Symbol>>? overloads = null;
        foreach (var member in members)
        {
            if (member is not FunctionSymbol function)
            {
                break;
            }

            overloads ??= new Dictionary<OverloadSignature, List<Symbol>>();
            var signature = OverloadSignature.Create(function);
            var list = overloads.GetOrAdd(signature, () => []);
            list.Add(function);
        }

        if (overloads is null)
        {
            ReportDuplicateDefinitions(name, members.AsSpan(), context);
        }
        else
        {
            foreach (var (_, functions) in overloads)
            {
                if (functions.Count == 1)
                    continue;

                ReportDuplicateDefinitions(name, CollectionsMarshal.AsSpan(functions), context);
            }
        }
    }

    private static void ReportDuplicateDefinitions(string name, ReadOnlySpan<Symbol> members, BindingContext context)
    {
        var primaryMemberLocations = members[0].Locations.AsSpan();
        var primaryLocation = primaryMemberLocations[0];
        context.Diagnostics?.Add(
            Diagnostic.DuplicateDeclaration(
                primaryLocation,
                [
                    .. primaryMemberLocations[1..],
                    .. members[1..].AsValueEnumerable().SelectMany(x => x.Locations.AsValueEnumerable()),
                ],
                name
            )
        );
    }
}
