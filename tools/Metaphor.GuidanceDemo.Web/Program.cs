using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;

// The guidance demo's browser host (#2408): starts the Blazor runtime with no components, then tells the page it can
// call GuidanceInterop's [JSInvokable] methods. Blazor.start() resolves before this runs, and a call made earlier finds
// no app assembly loaded (README.md, Observed).
var host = WebAssemblyHostBuilder.CreateDefault(args).Build();
await host.Services.GetRequiredService<IJSRuntime>().InvokeVoidAsync("guidanceDemoReady").ConfigureAwait(false);
await host.RunAsync().ConfigureAwait(false);
