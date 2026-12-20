# ModComponents

Blazor components that depend on nothing but Blazor.

| Package | What it is |
| --- | --- |
| [`ModComponents.DataGrid`](src/ModComponents.DataGrid/README.md) | A virtualized data grid. Version 0.1 |

## Build and test

```powershell
dotnet test tests/ModComponents.DataGrid.Tests            # unit and component tests, all of net9.0, net10.0 and net11.0
dotnet run --project samples/WasmStandalone               # the sample, with a few thousand rows
```

Browser tests run the sample in real browsers with Playwright. They start the sample themselves.

```powershell
dotnet build tests/ModComponents.DataGrid.BrowserTests
pwsh tests/ModComponents.DataGrid.BrowserTests/bin/Debug/net10.0/playwright.ps1 install chromium firefox webkit
$env:MODGRID_BROWSERS = "chromium,firefox,webkit"
dotnet test tests/ModComponents.DataGrid.BrowserTests
```

To use an installed Chrome or Edge instead of the downloaded Chromium, set `MODGRID_CHROMIUM_CHANNEL` to `chrome` or `msedge`.

MIT licensed. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
