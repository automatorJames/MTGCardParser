using ArenaMonitor.Components;
using ArenaMonitor.Services;

// The arena monitor: what bot-training runs (arenas, evaluation fits) are doing and have done, and the machines playing
// them. It only reads: the runs' records under %LocalAppData%\MTGBotWorker\runs, keys.json and the workers' APIs, and
// the bot notes in the repository.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddSingleton<MonitorPaths>();
builder.Services.AddSingleton<RunStore>();
builder.Services.AddSingleton<Docs>();
builder.Services.AddSingleton<WorkerMonitor>();
builder.Services.AddHostedService(services => services.GetRequiredService<WorkerMonitor>());

var app = builder.Build();

if (!app.Environment.IsDevelopment())
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
