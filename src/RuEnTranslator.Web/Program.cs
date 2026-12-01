using RuEnTranslator.Core;
using RuEnTranslator.Web.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var modelRoot = Environment.GetEnvironmentVariable("RUEN_MODELS_DIR");
if (string.IsNullOrWhiteSpace(modelRoot))
{
    modelRoot = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "..", "models"));
}

builder.Services.AddRuEnTranslatorCore(options =>
{
    options.ModelRootDirectory = modelRoot;
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
