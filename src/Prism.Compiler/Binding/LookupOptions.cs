// @file LookupOptions.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Singulink.Enums;

namespace Prism.Compiler.Binding;

[Flags]
internal enum LookupOptions : uint
{
    Default = 0,
    NamespacesOrTypesOnly = 1 << 0,
    MustBeInvocableIfMember = 1 << 1,
    MustBeValue = 1 << 2,
    MustBeInstance = 1 << 3,
    MustNotBeInstance = 1 << 4,
    MustNotBeNamespace = 1 << 5,
    AllFunctionsOfLesserArity = 1 << 6,
    AttributeTypesOnly = (1 << 7) | NamespacesOrTypesOnly,
    LabelsOnly = 1 << 8,
    UseBaseReferenceAccessibility = 1 << 9,
    MustNotBeParameter = 1 << 10,
}

internal static class LookupOptionsExtensions
{
    extension(LookupOptions options)
    {
        public bool AreValid
        {
            get
            {
                if (options == LookupOptions.Default)
                {
                    return true;
                }

                if (options.HasFlag(LookupOptions.LabelsOnly))
                {
                    return options == LookupOptions.LabelsOnly;
                }

                const LookupOptions mustBeAndNotBeInstance =
                    LookupOptions.MustBeInstance | LookupOptions.MustNotBeInstance;
                if (options.HasAllFlags(mustBeAndNotBeInstance))
                {
                    return false;
                }

                if (
                    options.HasAnyFlag(LookupOptions.MustNotBeNamespace)
                    && options.HasAnyFlag(LookupOptions.NamespacesOrTypesOnly)
                )
                {
                    return false;
                }

                var onlyOptions =
                    options & (LookupOptions.NamespacesOrTypesOnly | LookupOptions.AllFunctionsOfLesserArity);
                return onlyOptions.OnlyOneBitSet;
            }
        }

        private bool OnlyOneBitSet => (options & (options - 1)) == 0;

        public void ThrowIfInvalid()
        {
            if (!options.AreValid)
                throw new ArgumentException("Invalid lookup options");
        }

        public bool CanConsiderMembers
        {
            get { return !options.HasAllFlags(LookupOptions.NamespacesOrTypesOnly | LookupOptions.LabelsOnly); }
        }

        public bool CanConsiderLocals =>
            !options.HasAllFlags(LookupOptions.NamespacesOrTypesOnly | LookupOptions.LabelsOnly);

        public bool IsAttributeTypeLookup =>
            (options & LookupOptions.AttributeTypesOnly) == LookupOptions.AttributeTypesOnly;
    }
}
