// @file WellKnownAttribute.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace Prism.Compiler.Symbols;

internal enum WellKnownAttribute
{
    None = 0,
    CLinkage,
    Intrinsic,
    Inline,
}

internal static class WellKnownAttributeExtensions
{
    extension(WellKnownAttribute attribute)
    {
        public string MetadataName
        {
            get
            {
                return attribute switch
                {
                    WellKnownAttribute.None => throw new InvalidOperationException("Not a special attribute"),
                    WellKnownAttribute.CLinkage => $"{CommonNames.Std}::{CommonNames.Native}::{CommonNames.CLinkage}",
                    WellKnownAttribute.Intrinsic => $"{CommonNames.Std}::{CommonNames.Intrinsic}",
                    WellKnownAttribute.Inline => $"{CommonNames.Std}::{CommonNames.Inline}",
                    _ => throw new ArgumentOutOfRangeException(nameof(attribute), attribute, null),
                };
            }
        }
    }
}
