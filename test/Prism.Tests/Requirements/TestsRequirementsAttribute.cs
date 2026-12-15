// @file TestsRequirementsAttribute.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Prism.Tests.Requirements;

[AttributeUsage(AttributeTargets.Method)]
public class TestsRequirementsAttribute(params string[] requirements) : Attribute
{
    public ImmutableArray<string> Requirements { get; } = [.. requirements];
}
