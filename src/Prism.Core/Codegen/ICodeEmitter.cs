// @file ICodeModuleBuilder.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Binding;
using Prism.Mir;

namespace Prism.Codegen;

internal interface ICodeEmitter : IDisposable
{
    Task<EmitResult> EmitAsync(Module mirModule, BindingContext context, CancellationToken cancellationToken = default);
}
