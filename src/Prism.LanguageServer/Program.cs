using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OmniSharp.Extensions.LanguageServer.Server;
using Prism.LanguageServer.Handlers;
using Prism.LanguageServer.Services;

var server = await LanguageServer.From(options =>
    options
        .WithInput(Console.OpenStandardInput())
        .WithOutput(Console.OpenStandardOutput())
        .WithLoggerFactory(new LoggerFactory())
        .ConfigureLogging(builder => builder.AddLanguageProtocolLogging().SetMinimumLevel(LogLevel.Trace))
        .WithServices(ConfigureServices)
        .WithHandler<TextDocumentSyncHandler>()
);

await server.WaitForExit;

return;

static void ConfigureServices(IServiceCollection services)
{
    services.AddSingleton<SyntaxTreeManager>().AddSingleton<WorkspaceManager>().AddSingleton<WorkspaceProjectLoader>();
}
