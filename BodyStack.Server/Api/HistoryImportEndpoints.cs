using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Imports;

namespace BodyStack.Server.Api;

/// <summary>The import of everything an account ever recorded. Its progress is also sent live.</summary>
public static class HistoryImportEndpoints
{
    public static void MapHistoryImportEndpoints(this IEndpointRouteBuilder api)
    {
        var import = api.MapGroup("/history-import");

        import.MapGet("/", async (CurrentAccount current, HistoryImports imports, CancellationToken cancellationToken) =>
            await imports.GetAsync((await current.GetAsync()).Id, cancellationToken));

        // Also goes on with an import that was stopped or gave up.
        import.MapPost("/", async (CurrentAccount current, HistoryImports imports, CancellationToken cancellationToken) =>
        {
            await imports.StartAsync(await current.GetAsync(), cancellationToken);
            return Results.Accepted();
        });

        import.MapPost("/stop", async (CurrentAccount current, HistoryImports imports, CancellationToken cancellationToken) =>
        {
            await imports.StopAsync((await current.GetAsync()).Id, cancellationToken);
            return Results.NoContent();
        });
    }
}
