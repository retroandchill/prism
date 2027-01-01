// @file LoadedProject.cs
//
// @copyright Copyright (c) 2027 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Prism.Build.Workspaces;

namespace Prism.LanguageServer.Models;

public sealed class LoadedProject
{
    public required string RootPath { get; init; }

    public required Project Project { get; init; }
}
