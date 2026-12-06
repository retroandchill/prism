// @file LookupOptions.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Cysharp.Text;
using Singulink.Enums;
using ZLinq;

namespace Prism.Compiler.Binding;

[Flags]
internal enum LookupOptions : uint
{
    Default = 0,
    NamespacesOrTypesOnly = 1 << 0,
    MustBeInvocableIfMember = 1 << 1,
    MustBeInstance = 1 << 2,
    MustNotBeInstance = 1 << 3,
    MustNotBeNamespace = 1 << 4,
    AllFunctionsOfLesserArity = 1 << 5,
    AttributeTypesOnly = (1 << 6) | NamespacesOrTypesOnly,
    LabelsOnly = 1 << 7,
    UseBaseReferenceAccessibility = 1 << 8,
    MustNotBeParameter = 1 << 9,
}

internal static class LookupOptionsExtensions
{
    extension(LookupOptions options)
    {
        public string ToDisplayString()
        {
            var result = new List<string>();
            if (options.HasFlag(LookupOptions.Namespace))
                result.Add("namespace");
            if (options.HasFlag(LookupOptions.Type))
                result.Add("type");
            if (options.HasFlag(LookupOptions.Value))
                result.Add("value");
            if (options.HasFlag(LookupOptions.Callable))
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
