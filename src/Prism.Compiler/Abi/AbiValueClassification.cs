// @file AbiParameter.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace Prism.Abi;

public enum AbiValueClassification
{
    Ignore,
    Direct,
    CoerceToSingleRegister,
    CoerceToTwoRegisters,
    Indirect,
}
