using FoundryWebApi.AI;
using FoundryWebApi.Examples.Support;
using FoundryWebApi.Services;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// 1. If we run locally, start Foundry Local inside this app first.
//    It tells us the local endpoint and the model ID, and we put them into config.
//    For "Foundry", this block is skipped: endpoint and model come from appsettings.json.
var aiSettings = builder.Configuration.GetSection(AiSettings.SectionName).Get<AiSettings>() ?? new AiSettings();
if (aiSettings.Provider == "Local")
{
    using var loggerFactory = LoggerFactory.Create(b => b.AddConsole());
    var logger = loggerFactory.CreateLogger("FoundryLocal");

    var (endpoint, modelId) = await FoundryLocalStarter.StartAsync(aiSettings.Local, logger);

    builder.Configuration["AI:Local:Endpoint"] = endpoint;
    builder.Configuration["AI:Local:Model"] = modelId;
}

// 2. Read the "AI" section of appsettings.json
builder.Services.Configure<AiSettings>(builder.Configuration.GetSection(AiSettings.SectionName));

// 3. Register ONE IChatClient. The factory picks Foundry Local or Azure Foundry from config.
//    Controllers only ask for IChatClient, so they never change when you switch.
//    UseFunctionInvocation() lets the model call C# methods (tool calling, see Examples/Support).
builder.Services
    .AddChatClient(sp => ChatClientFactory.Create(sp.GetRequiredService<IOptions<AiSettings>>().Value))
    .UseFunctionInvocation()
    .UseLogging();

builder.Services.AddSingleton<ConversationStore>();
builder.Services.AddSingleton<OrderService>();
builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Serves the simple web page in wwwroot (http://localhost:5214)
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapControllers();

// 4. Stop Foundry Local cleanly when the app stops (Ctrl+C)
app.Lifetime.ApplicationStopping.Register(() => FoundryLocalStarter.StopAsync().GetAwaiter().GetResult());

app.Run();
