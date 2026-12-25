using Elsa.Studio.Authentication.Abstractions.Models;
using Elsa.Studio.Authentication.ElsaIdentity.BlazorWasm.Extensions;
using Elsa.Studio.Authentication.ElsaIdentity.HttpMessageHandlers;
using Elsa.Studio.Authentication.ElsaIdentity.UI.Extensions;
using Elsa.Studio.Authentication.UI.Extensions;
using Elsa.Studio.Contracts;
using Elsa.Studio.Core.BlazorWasm.Extensions;
using Elsa.Studio.Dashboard.Extensions;
using Elsa.Studio.Extensions;
using Elsa.Studio.Localization.BlazorWasm.Extensions;
using Elsa.Studio.Localization.Models;
using Elsa.Studio.Models;
using Elsa.Studio.Shell;
using Elsa.Studio.Shell.Extensions;
using Elsa.Studio.Translations;
using Elsa.Studio.Workflows.Designer.Extensions;
using Elsa.Studio.Workflows.Extensions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
builder.RootComponents.RegisterCustomElsaStudioElements();

// Çizim ekranı, aynı adresteki Elsa API'sine bağlanır.
var backend = new BackendApiConfig
{
    ConfigureBackendOptions = o => o.Url = new Uri(new Uri(builder.HostEnvironment.BaseAddress), "elsa/api"),
    ConfigureHttpClientBuilder = o => o.AuthenticationHandler = typeof(ElsaIdentityAuthenticatingApiHttpMessageHandler)
};

builder.Services.AddStudioAuthenticationMode(o => o.Provider = StudioAuthenticationProvider.ElsaIdentity);
builder.Services.AddElsaIdentity();
builder.Services.AddElsaIdentityUI();
builder.Services.AddCore();
builder.Services.AddShell();
builder.Services.AddAuthenticationUI();
builder.Services.AddRemoteBackend(backend);
builder.Services.AddDashboardModule(backend);
builder.Services.AddWorkflowsModule();
builder.Services.AddLocalizationModule(new LocalizationConfig
{
    ConfigureLocalizationOptions = o => { o.DefaultCulture = "tr-TR"; o.SupportedCultures = ["tr-TR", "en-US"]; }
});
builder.Services.AddTranslations();

var app = builder.Build();
await app.UseElsaLocalization();
await app.Services.GetRequiredService<IStartupTaskRunner>().RunStartupTasksAsync();
await app.RunAsync();
