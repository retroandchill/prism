// @file DiagnosticCategoryBuilder.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Collections.Immutable;
using Cysharp.Text;
using Humanizer;
using Microsoft.CodeAnalysis;
using Prism.SourceGenerator.Models.Attributes;
using Prism.SourceGenerator.Models.Resolved;
using Prism.SourceGenerator.Utilities;
using Retro.SourceGeneratorUtilities.Utilities.Errors;

namespace Prism.SourceGenerator.Resolution;

internal static class DiagnosticCategoryBuilder
{
    private static readonly DiagnosticDescriptor ErrorParsingMessage = new(
        "PRISM1003",
        "Error parsing message format",
        "Unexpected error parsing message format: {0}",
        "Diagnostics",
        DiagnosticSeverity.Error,
        true
    );

    private static readonly DiagnosticDescriptor MustStartWithCreate = new(
        "PRISM1004",
        "Error parsing message format",
        "Diagnostic must start with 'Create'",
        "Diagnostics",
        DiagnosticSeverity.Error,
        true
    );

    public static DiagnosticResult<DiagnosticCategory> Build(INamedTypeSymbol categoryClass)
    {
        var info = categoryClass.GetDiagnosticCategoryAttributeInfo();
        var category = new DiagnosticCategory(info.Name, info.Prefix);

        ImmutableArray<Diagnostic>.Builder? builder = null;

        var nextCode = 1;
        foreach (var method in categoryClass.GetMembers().OfType<IMethodSymbol>())
        {
            if (!method.TryGetDiagnosticDescriptorAttributeInfo(out var descriptorInfo))
                continue;
            if (!method.Name.StartsWith("Create"))
            {
                builder ??= ImmutableArray.CreateBuilder<Diagnostic>();
                builder.Add(Diagnostic.Create(MustStartWithCreate, method.Locations[0]));
                continue;
            }

            var methodName = method.Name[6..];
            var resolvedDiagnostic = new DiagnosticInfo(
                methodName,
                nextCode++,
                descriptorInfo.Title ?? methodName.Humanize(),
                category,
                descriptorInfo.DefaultSeverity,
                descriptorInfo.MessageFormat,
                descriptorInfo.Explanation,
                descriptorInfo.HelpLink,
                [.. descriptorInfo.Tags]
            );

            var isOnInfo = method.ReturnType.ToDisplayString() == KnownTypes.DiagnosticInfo;
            resolvedDiagnostic.IsOnInfo = isOnInfo;
            var arguments = ResolveArguments(method, resolvedDiagnostic, isOnInfo);
            try
            {
                ResolveMessageParts(resolvedDiagnostic, arguments);
            }
            catch (Exception ex)
            {
                builder ??= ImmutableArray.CreateBuilder<Diagnostic>();
                builder.Add(Diagnostic.Create(ErrorParsingMessage, method.Locations[0], ex.Message));
            }

            category.AddDiagnostic(resolvedDiagnostic);
        }

        return new DiagnosticResult<DiagnosticCategory>(category, builder?.ToImmutable() ?? []);
    }

    private static FrozenDictionary<string, DiagnosticArgument> ResolveArguments(
        IMethodSymbol method,
        DiagnosticInfo diagnostic,
        bool isOnInfo
    )
    {
        var paramSkip = !isOnInfo ? 1 : 0;

        var dictionary = new Dictionary<string, DiagnosticArgument>();
        foreach (var arg in method.Parameters.Skip(paramSkip))
        {
            var resolvedArgument = new DiagnosticArgument(arg.Name, arg.Type, diagnostic);
            diagnostic.AddArgument(resolvedArgument);
            dictionary.Add(arg.Name, resolvedArgument);
        }
        return dictionary.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    private static void ResolveMessageParts(
        DiagnosticInfo diagnostic,
        FrozenDictionary<string, DiagnosticArgument> arguments
    )
    {
        using var currentTextSegment = ZString.CreateStringBuilder();

        var cursor = new TextCursor(diagnostic.Format);
        while (!cursor.IsAtEnd)
        {
            if (cursor.TryConsume('{'))
            {
                if (cursor.TryConsume('{'))
                {
                    currentTextSegment.Append('{');
                }
                else
                {
                    if (currentTextSegment.Length > 0)
                    {
                        diagnostic.AddMessagePart(new DiagnosticMessageTextPart(currentTextSegment.ToString()));
                        currentTextSegment.Clear();
                    }

                    var remaining = cursor.Remaining;
                    var start = cursor.Position;
                    while (cursor.Current != '}')
                    {
                        if (cursor.IsAtEnd)
                        {
                            throw new InvalidOperationException(
                                $"Unexpected end of file at position {cursor.Position}"
                            );
                        }

                        cursor.Advance();
                    }

                    var chunk = remaining[..(cursor.Position - start)].ToString();
                    if (!arguments.TryGetValue(chunk, out var arg))
                    {
                        throw new InvalidOperationException($"Unexpected argument name {chunk}");
                    }

                    cursor.Advance();
                    diagnostic.AddMessagePart(new DiagnosticMessageArgumentPart(arg));
                }
            }
            else if (cursor.TryConsume('}'))
            {
                if (cursor.TryConsume('}'))
                {
                    currentTextSegment.Append('}');
                }
                else
                {
                    throw new InvalidOperationException("Unmatched '}'");
                }
            }
            else
            {
                currentTextSegment.Append(cursor.Current);
                cursor.Advance();
            }
        }

        if (currentTextSegment.Length > 0)
        {
            diagnostic.AddMessagePart(new DiagnosticMessageTextPart(currentTextSegment.ToString()));
        }
    }
}
