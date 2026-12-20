# CLAUDE.md

ModComponents is a family of Blazor components that depend on nothing but Blazor. `ModComponents.DataGrid` is the first package. The design lives in the "LC Data Grid - Core" document (claude.ai artifact B3L95TZyFiUH11cRNvBQM6); its Parts 1 to 16 are the roadmap and its "Version 0.1 scope" section says what is built now. Author and copyright: Paul Van Gundy. MIT.

## Commands

```bash
dotnet test tests/ModComponents.DataGrid.Tests                  # net9.0, net10.0 and net11.0; add -f net10.0 for one
dotnet test tests/ModComponents.DataGrid.Tests -f net10.0 --filter "FullyQualifiedName~ModDataGridTests"
dotnet run --project samples/WasmStandalone --urls http://localhost:5301
MODGRID_CHROMIUM_CHANNEL=chrome dotnet test tests/ModComponents.DataGrid.BrowserTests   # real browsers; starts the sample itself
MODGRID_BROWSERS=chromium,firefox,webkit dotnet test tests/ModComponents.DataGrid.BrowserTests   # needs `playwright.ps1 install` first
dotnet pack src/ModComponents.DataGrid -c Release
```

`TreatWarningsAsErrors` is on and `GenerateDocumentationFile` is on, so a public member without an XML comment fails the build. The package is trim and AOT analyzed with zero warnings; keep it that way.

## Rules enforced by tests

`ArchitectureTests` fail the suite instead of waiting for review:

- The public surface is exactly the reviewed list. Making a type public means editing `ReviewedPublicTypes` and thinking about it, because every public type is a commitment. Watch for accidental ones: a `_Imports.razor` in the package project creates a public `_Imports` class, so put `@using` lines in each component instead.
- The package references only Blazor and the framework. Anything that needs an outside library is a separate optional package (Excel, Agent, Server).
- The stylesheet keeps to its namespace: classes start with `mod-`, properties with `--mod-` (or `--_` for private ones), all inside `@layer mod.tokens, mod.components`.

## Conventions

- Every `.razor` component has a `.razor.cs` code-behind that declares its public surface and XML comments. Logic stays out of `@code`.
- Pure logic (sorting, column layout, formatting) lives in `Internal/` as static or internal classes and is unit tested without Blazor.
- CSS is plain, no Tailwind. A token built from other tokens is built on `.mod-grid`, not `:root`, because a `var()` on `:root` resolves with the root's theme and a wrapper's theme would not reach it. An app override of a built token is read with a fallback (`var(--mod-focus-ring, ...)`).
- Every visual property is a token. When a property is added, add its token in the same change.
- `Virtualize.RefreshDataAsync` loads rows but does not render them. Render after it.
- Format numbers that go into CSS or attributes with the invariant culture.
- The `ItemComparer` of `Virtualize` exists only on .NET 11. The grid passes it by attribute splat under `#if NET11_0_OR_GREATER`, with BL0011 suppressed for net11.0 only.
- The net10.0 floor of `Microsoft.AspNetCore.Components.Web` is 10.0.16 because 10.0.0 to 10.0.15 pull a `Microsoft.Extensions.Validation` with a known advisory. Re-check the floors when bumping.
- Keyboard: the grid root is the one tab stop and the active cell is `aria-activedescendant`, set only while that cell is in the loaded window (a reference to a cell that is not in the page fails axe). Keys are decided in `mod-datagrid.js` because `preventDefault` must happen synchronously; the cell arithmetic is `Internal/GridNavigation`. bUnit cannot see Virtualize rows, so call the internal `HandleKeyAsync` for header-level tests and use the browser tests for rows.
- Sizes in the grid CSS are `rem` so rows follow the text size; only the 44 px touch floor is in pixels.
- Browser behavior (focus, scroll, sticky, touch, contrast, axe) is covered only by `ModComponents.DataGrid.BrowserTests`. bUnit cannot see it.
