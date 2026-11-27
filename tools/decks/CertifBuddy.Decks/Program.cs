using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Extensions.Skills;

namespace CertifBuddy.Decks;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args is ["mcp"])
        {
            var builder = Host.CreateApplicationBuilder();
            builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
            builder.Services.AddSingleton<DeckDraftSession>();
            var server = builder.Services.AddMcpServer()
                .WithStdioServerTransport()
                .WithTools<DeckMcpTools>()
                .WithTools<DeckDatabaseTools>()
                .WithRequestFilters(filters => filters.AddListToolsFilter(next => async (request, cancellationToken) =>
                {
                    var result = await next(request, cancellationToken);
                    result.Tools = result.Tools.Select(DeckMcpSchema.MakePortable).ToArray();
                    return result;
                }));
#pragma warning disable MCPEXP005
            server.WithSkillPackages([DeckSkill.Create()]);
#pragma warning restore MCPEXP005
            await builder.Build().RunAsync();
            return 0;
        }

        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        using var input = new StreamReader(Console.OpenStandardInput(), utf8, detectEncodingFromByteOrderMarks: false);
        using var output = new StreamWriter(Console.OpenStandardOutput(), utf8) { NewLine = "\n", AutoFlush = true };
        using var error = new StreamWriter(Console.OpenStandardError(), utf8) { NewLine = "\n", AutoFlush = true };
        return DeckTool.Run(args, output, error, input);
    }
}
