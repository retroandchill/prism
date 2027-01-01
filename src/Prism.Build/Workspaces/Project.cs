using System.Runtime.InteropServices;
using Prism.Build.Manifest;
using Prism.Codegen;
using Prism.Configuration;
using Tomlyn;

namespace Prism.Build.Workspaces;

public readonly union ProjectResult(Project, string);

public sealed class Project
{
    private readonly CompilationContext _context;
    private readonly ProjectManifest _manifest;
    private readonly IProjectSourceProvider _sourceProvider;
    private Compilation? _compilation;
    private readonly DirectoryInfo _buildDir;

    internal Project(
        CompilationContext context,
        ProjectManifest manifest,
        IProjectSourceProvider sourceProvider,
        DirectoryInfo buildDir
    )
    {
        _context = context;
        _manifest = manifest;
        _sourceProvider = sourceProvider;
        _buildDir = buildDir;
    }

    public string Name => _manifest.Package.Name;

    public Compilation GetCompilation(CancellationToken cancellationToken)
    {
        if (_compilation is not null)
            return _compilation;

        Interlocked.CompareExchange(ref _compilation, ComputeCompilation(cancellationToken), null);
        return _compilation;
    }

    private Compilation ComputeCompilation(CancellationToken cancellationToken)
    {
        var trees = _sourceProvider.GetDocuments(cancellationToken);
        var settings = CompilationSettings.CurrentPlatform with
        {
            OutputKind = _manifest.Output.Kind,
            BuildingCoreLibrary = _manifest.Package.IsCoreLibrary,
        };

        if (_manifest.Package.IsCoreLibrary)
            return Compilation.Create(_context, _manifest.Package.Name, trees, settings: settings);

        var metadataReferences = new List<MetadataReference>();
        if (Environment.GetEnvironmentVariable("PRISM_CORELIB") is { } libPath && Path.Exists(libPath))
        {
            metadataReferences.Add(new LibraryReference(libPath));
        }
        else
        {
            metadataReferences.Add(new UnresolvedReference("prism-std"));
        }

        return Compilation.Create(_context, _manifest.Package.Name, trees, metadataReferences, settings);
    }

    private static string GetLinkLibraryExtension()
    {
        // TODO: It's a bit more complicated than this, especially when dynamic linking is involved, but this will do for now.
        return OperatingSystem.IsWindows() ? ".lib" : ".a";
    }

    public async Task<EmitResult> BuildAsync(CancellationToken cancellationToken)
    {
        var compilation = GetCompilation(cancellationToken);
        if (!_buildDir.Exists)
        {
            _buildDir.Create();
        }

        if (_manifest.Package.IsCoreLibrary)
        {
            return await compilation.EmitAsync(
                new CodeGenOptions { OutputDirectory = _buildDir.FullName },
                cancellationToken
            );
        }

        var linkLibraries = new List<string>();
        if (Environment.GetEnvironmentVariable("PRISM_CORELIB") is { } libPath && Path.Exists(libPath))
        {
            linkLibraries.Add(Path.ChangeExtension(libPath, GetLinkLibraryExtension()));
        }
        else
        {
            linkLibraries.Add($"prism-std{GetLinkLibraryExtension()}");
        }

        return await compilation.EmitAsync(
            new CodeGenOptions { OutputDirectory = _buildDir.FullName, LinkLibraries = [.. linkLibraries] },
            cancellationToken
        );
    }
}
