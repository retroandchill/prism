// @file CompilationContext.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.IO.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Prism.Codegen;
using Prism.Codegen.Llvm;
using Prism.Codegen.Mir;
using Prism.Metadata;
using Prism.References;
using Prism.Utils;

namespace Prism;

public sealed class CompilationContext : IDisposable
{
    private readonly IServiceProvider _serviceProvider;

    private static readonly FileSystem DefaultFilesystem = new();

    internal CompilationContext(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    internal ICodeEmitterFactory EmitterFactory
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, _serviceProvider, static p =>
                p.GetRequiredService<ICodeEmitterFactory>()
            );
        }
    }

    public IFileSystem FileSystem
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, _serviceProvider, static p =>
                p.GetRequiredService<IFileSystem>()
            );
        }
    }

    public IReferenceResolver ReferenceResolver
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, _serviceProvider, static p =>
                p.GetRequiredService<IReferenceResolver>()
            );
        }
    }

    internal IAssemblyLoader AssemblyLoader
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, _serviceProvider, static p =>
                p.GetRequiredService<IAssemblyLoader>()
            );
        }
    }

    internal IMirEmitterFactory MirEmitterFactory
    {
        get
        {
            return LazyComputation.LazyCompute(ref field, _serviceProvider, static p =>
                p.GetRequiredService<IMirEmitterFactory>()
            );
        }
    }

    public static CompilationContextBuilder CreateBuilder()
    {
        return new CompilationContextBuilder()
            .UseCodeEmitterFactory<LlvmCodeEmitterFactory>()
            .UseMirEmitterFactory<MirEmitterFactory>()
            .UseAssemblyLoader<DefaultAssemblyLoader>()
            .UseReferenceResolver<FileSystemReferenceResolver>()
            .UseFileSystem(DefaultFilesystem);
    }

    public static CompilationContext CreateDefault()
    {
        return CreateBuilder().Build();
    }

    public void Dispose()
    {
        if (_serviceProvider is IDisposable disposable)
            disposable.Dispose();
    }
}
