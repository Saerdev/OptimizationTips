using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.AspNetCore.Components.WebAssembly.Services;
using OptimizationTips.Web;
using OptimizationTips.Web.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddSingleton<LazyAssemblyLoader>();
builder.Services.AddSingleton<AppState>();
builder.Services.AddScoped<LessonService>();
builder.Services.AddSingleton<CSharpRunner>();
builder.Services.AddScoped<JsRunner>();
builder.Services.AddScoped<CodeRunner>();
builder.Services.AddScoped<ProgressService>();
builder.Services.AddScoped<RunGuard>();

await builder.Build().RunAsync();
