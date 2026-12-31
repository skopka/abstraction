# Changelog

## 0.3.2

- Release the packages under the MIT License. Earlier releases retain their original terms. The browser and React adapter is also licensed under MIT.
- No changes to public APIs or data formats.

## 0.3.1

- Support browser-wasm without a server runtime pack for Feedback.Blazor, Feedback.Web and Notifications.Web.
- Wait for persisted notification preferences before accepting edits and keep the save result visible across refreshes.
- Support existing MAUI view models with a bindable IsBusy indicator.

## 0.3.0

- Add Feedback.Core, Web, Blazor, Maui and the React adapter with localized operation states.
- Add Notifications.Core, EntityFrameworkCore, AspNetCore, SignalR, Web and six delivery adapters.
- Extend the meta-package with the two lightweight cores. All provider and framework dependencies stay optional.
- Add a local package consumer, HTTP, browser, concurrency and delivery tests. No automatic migration or deployment.


## 0.1.0

Initial release.

### Added

- **Skopka.Abstraction.OperationResult**
    - `OperationResult` / `OperationResult<T>` primitives
    - Structured `Error` model
    - Functional extensions: `Map`, `Bind`, `Match`, `Tap`, `TapError`, `Ensure`
    - LINQ support: `Select`, `SelectMany`, `Where`

- **Skopka.Abstraction.Serialization**
    - `Optional<T>` tri-state wrapper: Missing / Null / Value
    - System.Text.Json integration (`Skopka.Abstraction.Serialization.Json`): converter for `Optional<T>`

- **Skopka.Abstraction** (meta-package)
    - Single package that references all packages from this repository.

## 0.2.0

### Added

- **Skopka.Abstraction.Data**
  - Base64 / Base64Url helpers (`ToBase64`, `FromBase64`, `ToBase64Url`, `FromBase64Url`)
  - Support for `byte[]` and `ReadOnlySpan<byte>` encoding
  - URL-safe Base64 encoding without padding (`=`) and with `-`/`_` substitutions

## 0.2.1

### Fixed

- Use the Source Link implementation included with the .NET SDK to avoid Microsoft.Build.Tasks.Git 8.0.0 (GHSA-23fw-v26w-5fgq).
- Require .NET SDK 10.0.116 or a later patch in the 10.0.1xx band for source builds. Audit direct and transitive NuGet packages.
- Update the test SDK and xUnit adapter. Public APIs and runtime dependencies are unchanged.

## 0.2.2

- Publish the four packages through NuGet Trusted Publishing with GitHub OIDC.
- Include the build fixes from 0.2.1, which was tagged but never published to NuGet.org.
- Preserve the public API and runtime dependencies of 0.2.0.
