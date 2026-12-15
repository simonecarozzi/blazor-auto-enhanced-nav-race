#:package Microsoft.Playwright@1.*
#:property PublishAot=false
#:property JsonSerializerIsReflectionEnabledByDefault=true
// Drives the app in headless Chromium: navigates to /editor while the first WebAssembly page is still loading,
// then again after it finished, and reports whether the editor became interactive each time.
// Usage: dotnet run repro/Repro.cs [-- https://localhost:7092]
using Microsoft.Playwright;

var url = args.Length > 0 ? args[0] : "https://localhost:7092";
Microsoft.Playwright.Program.Main(["install", "chromium"]);

using var playwright = await Playwright.CreateAsync();
await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });

var early = await RunAsync(waitForData: false);
var late = await RunAsync(waitForData: true);

Console.WriteLine();
Console.WriteLine($"Navigate while the first page is loading: editor {(early ? "interactive" : "NEVER INTERACTIVE")}");
Console.WriteLine($"Navigate after the first page loaded:     editor {(late ? "interactive" : "NEVER INTERACTIVE")}");
return early && late ? 0 : 1;

async Task<bool> RunAsync(bool waitForData)
{
    await using var context = await browser.NewContextAsync(new() { BaseURL = url, IgnoreHTTPSErrors = true });
    var page = await context.NewPageAsync();
    page.Console += (_, m) => { if (m.Type is "error" or "warning") Console.WriteLine($"  [console.{m.Type}] {m.Text}"); };
    var renderer = page.Locator("#renderer");

    // First load runs on Server while the WebAssembly files download in the background
    await page.GotoAsync("/");
    await Assertions.Expect(renderer).ToHaveTextAsync("Server", new() { Timeout = 30_000 });
    await page.WaitForTimeoutAsync(8_000);

    // Second load: WebAssembly is cached, so Auto picks it and boots the runtime
    await page.GotoAsync("/");
    await Assertions.Expect(renderer).ToHaveTextAsync("WebAssembly", new() { Timeout = 60_000 });
    if (waitForData)
        await page.Locator("#item-count").WaitForAsync(new() { Timeout = 30_000 });

    Console.WriteLine($"{(waitForData ? "After" : "Before")} the grid's data: clicking New item");
    await page.Locator("#new-item").ClickAsync();
    await page.WaitForURLAsync("**/editor");

    try
    {
        await Assertions.Expect(renderer).ToHaveTextAsync("WebAssembly", new() { Timeout = 15_000 });
        Console.WriteLine($"  editor interactive, persisted value: {await page.Locator("#echo").TextContentAsync()}");
        return true;
    }
    catch (PlaywrightException)
    {
        Console.WriteLine($"  editor still says \"{await renderer.TextContentAsync()}\" after 15 s");
        // The collector in the client's Program.cs surfaces the swallowed exception in the console
        await page.WaitForTimeoutAsync(5_000);
        return false;
    }
}
