using Microsoft.AI.Foundry.Local;

namespace FoundryWebApi.AI;

/// <summary>
/// Starts Foundry Local INSIDE this app. No CLI, no winget, no admin rights.
/// Steps: start the manager, get hardware drivers, download the model (first run only),
/// load it, then start the local OpenAI-style service.
/// Only used when AI:Provider is "Local".
/// </summary>
public static class FoundryLocalStarter
{
    private static Func<Task>? _stop;

    /// <summary>Returns the endpoint and model ID that the OpenAI client should use.</summary>
    public static async Task<(string Endpoint, string ModelId)> StartAsync(
        LocalSettings settings, ILogger logger)
    {
        var config = new Configuration
        {
            AppName = "foundry-webapi-demo",
            LogLevel = Microsoft.AI.Foundry.Local.LogLevel.Warning,
            Web = new Configuration.WebService { Urls = settings.WebUrl }
        };

        // 1. Start Foundry Local
        await FoundryLocalManager.CreateAsync(config, logger);
        var manager = FoundryLocalManager.Instance;

        // 2. Download hardware drivers (execution providers) for this machine.
        //    Only needed once. On a PC without GPU or NPU, there may be nothing to download.
        logger.LogInformation("Checking hardware acceleration packages...");
        await manager.DownloadAndRegisterEpsAsync((epName, percent) =>
            Console.Write($"\r  {epName,-30} {percent,6:F1}%"));
        Console.WriteLine();

        // 3. Find the model in the catalog by its short name (alias)
        var catalog = await manager.GetCatalogAsync();
        var model = await catalog.GetModelAsync(settings.ModelAlias)
                    ?? throw new InvalidOperationException(
                        $"Model '{settings.ModelAlias}' was not found in the Foundry Local catalog.");

        // 4. Download the model. Skipped if it is already on disk.
        logger.LogInformation("Getting model {Alias} (downloads on first run only)...", settings.ModelAlias);
        await model.DownloadAsync(progress =>
            Console.Write($"\r  Model download: {progress,6:F1}%"));
        Console.WriteLine();

        // 5. Load the model into memory
        logger.LogInformation("Loading model {Id}...", model.Id);
        await model.LoadAsync();

        // 6. Start the local OpenAI-style service
        await manager.StartWebServiceAsync();
        logger.LogInformation("Foundry Local is ready at {Url}", settings.WebUrl);

        _stop = async () =>
        {
            await manager.StopWebServiceAsync();
            await model.UnloadAsync();
        };

        // The OpenAI client needs the full model ID, not the alias.
        return (settings.WebUrl.TrimEnd('/') + "/v1", model.Id);
    }

    public static Task StopAsync() => _stop?.Invoke() ?? Task.CompletedTask;
}
