# Blazor Auto: a page reached by enhanced navigation never becomes interactive

Minimal repro for [dotnet/aspnetcore#70993](https://github.com/dotnet/aspnetcore/issues/70993) with
`InteractiveAuto` pages, a QuickGrid and `NavigationManager.NavigateTo`, on .NET 10.0.16.

## The bug

When the first page served by WebAssembly is still loading its data, an enhanced navigation to another page makes
that page's WebAssembly components fail their persistent state restore
(`Cannot update existing state: previous state has not been cleared or state is not initialized.`). The components
are added to the renderer but never rendered: the page stays a prerender with no event handlers, nothing is logged,
and only a full reload brings it back.

`WebAssemblyHost` clears the first page's restored state only after every initial root component finished
rendering, async lifecycle included. Until then any key no component has taken yet stays in
`PersistentComponentState`, and the navigation batch's `UpdateExistingState` throws. The add task that awaits it is
discarded, so the exception surfaces only as an unobserved task exception.

## What the app does

- `/` (Items): `InteractiveAuto` page with a QuickGrid whose `ItemsProvider` takes five seconds in the browser (an API
  call), a component with `[PersistentState]` shown under the grid once the data is there, and a **New item** button
  calling `NavigationManager.NavigateTo("/editor")`.
- `/editor`: `InteractiveAuto` page with a `[PersistentState]` value: `server` means it was restored, `client` that it
  never arrived.
- `NavMenu`: an `InteractiveAuto` component in the layout, as a real app's menu. **It is needed**: without an
  interactive component that survives the navigation, the destination's state is sent in a later batch than its add
  and the race cannot happen.
- The client's `Program.cs` logs unobserved task exceptions and runs a periodic `GC.Collect()`, only to make the
  swallowed exception visible in the browser console. The bug does not depend on it.

## Run it

```
dotnet run --project AutoNavRace --launch-profile https
```

### By hand

1. Open https://localhost:7092: the first load runs on Server ("Rendered by: Server") while the WebAssembly files
   download.
2. Reload the page: it now runs on WebAssembly.
3. Within five seconds, before the grid shows its rows, click **New item**.
4. The editor shows "Rendered by: Static" and never changes: typing and the button do nothing. The browser console
   shows the `UnobservedTaskException` after a couple of seconds.

Clicking **New item** after the rows appear gives a working editor with the persisted value `server`.

### Automated

With the app running, in another terminal:

```
dotnet run repro/Repro.cs
```

It drives headless Chromium through both cases (it installs Chromium for Playwright on the first run). Output:

```
Before the grid's data: clicking New item
  [console.error] UnobservedTaskException: System.AggregateException: TaskExceptionHolder_UnhandledException (Cannot update existing state: previous state has not been cleared or state is not initialized.)
  editor still says "Static" after 15 s
After the grid's data: clicking New item
  editor interactive, persisted value: server

Navigate while the first page is loading: editor NEVER INTERACTIVE
Navigate after the first page loaded:     editor interactive
```

## Expected

The editor becomes interactive in both cases, as it does when the navigation happens after the first page has
finished loading. If its state cannot be restored, it renders without it, or the failure is at least reported.
