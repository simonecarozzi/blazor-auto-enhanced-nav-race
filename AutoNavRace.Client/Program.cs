using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

// Not needed for the bug: only makes the swallowed exception visible in the browser console
TaskScheduler.UnobservedTaskException += (_, e) =>
    Console.Error.WriteLine($"UnobservedTaskException: {e.Exception}");
_ = CollectAsync();

await builder.Build().RunAsync();

static async Task CollectAsync()
{
    while (true)
    {
        await Task.Delay(2_000);
        GC.Collect();
    }
}
