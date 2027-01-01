using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OmniSharp.Extensions.LanguageServer.Protocol.Server;
using OmniSharp.Extensions.LanguageServer.Server;
using Prism;
using Prism.LanguageServer.Handlers;
using Prism.LanguageServer.Services;

var server = await LanguageServer.From(options =>
    options
        .WithInput(Console.OpenStandardInput())
        .WithOutput(Console.OpenStandardOutput())
        .ConfigureLogging(builder =>
            builder.AddLanguageProtocolLogging().AddFilter(_ => true).SetMinimumLevel(LogLevel.Trace)
        )
        .WithServices(ConfigureServices)
        .WithHandler<TextDocumentSyncHandler>()
);

await server.WaitForExit;

return;

static void ConfigureServices(IServiceCollection services)
{
    services
        .AddSingleton<SyntaxTreeManager>()
        .AddSingleton<WorkspaceManager>()
        .AddSingleton<IOnLanguageServerInitialized>(p => p.GetRequiredService<WorkspaceManager>())
        .AddSingleton<WorkspaceProjectLoader>()
        .AddSingleton(_ => CompilationContext.CreateDefault());
}
