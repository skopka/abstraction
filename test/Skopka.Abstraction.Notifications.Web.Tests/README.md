# Optional browser test

The loopback HTTP and SignalR tests always run. To run the Playwright browser scenario, install Playwright separately and set `SKOPKA_BROWSER_TESTS=1` and `NODE_PATH` to its node_modules directory. Set `PLAYWRIGHT_EXECUTABLE_PATH` to an installed Chromium executable if Playwright's own browser is unavailable. Then run `dotnet test` for this project. The browser test is an opt-in no-op when the flag is absent; the default suite does not require Node or a browser.
