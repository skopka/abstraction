# Skopka.Abstraction

A small collection of reusable .NET abstractions and primitives.

**0.3.2** is distributed under the [MIT License](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing the code. Earlier releases retain their original licenses.

[`Changelog`](CHANGELOG.md)

---

## Documentation

Version 0.3.2 preserves the Data, OperationResult and Serialization APIs.

Guides and API reference

- [Product overview (English)](https://products.skopka.ru/en/abstraction/index.html)
- [English guide](https://products.skopka.ru/guides/en/abstraction.html)
- [Russian guide](https://products.skopka.ru/guides/ru/abstraction.html)
- [API reference](https://products.skopka.ru/api/abstraction/index.html)

[Release documentation checklist](docs/releasing.md)

## Packages

### Skopka.Abstraction.OperationResult
A lightweight `OperationResult` / `OperationResult<T>` implementation for representing success/failure outcomes without using exceptions for flow control.

- Structured error model (`Error` with `Code`, `Message`, `Type`, optional `Details`)
- Functional composition: `Map`, `Bind`, `Match`, `Tap`, `TapError`, `Ensure`
- LINQ query syntax support (`Select`, `SelectMany`, `Where`)

Documentation:
- [`OperationResult`](documentation/OperationResult.md)

### Skopka.Abstraction.Serialization
Serialization-related primitives and helpers.

> This package is named **Serialization**.
> Currently it provides one feature: `Optional<T>` (tri-state wrapper: Missing vs Null vs Value) plus JSON support.

- `Optional<T>`: tri-state wrapper for partial updates and “presence” tracking
- System.Text.Json integration: `Skopka.Abstraction.Serialization.Json` (`OptionalJsonConverterFactory`)

Documentation:
- [`Serialization: Optional`](documentation/Optional.md)

### Skopka.Abstraction.Data
Data helpers.

> Currently it provides Base64 / Base64Url extension methods for `byte[]`, `ReadOnlySpan<byte>` and `string`.

- Base64 encoding/decoding
- Base64Url encoding/decoding (URL-safe, without padding)

Documentation:
- [`Encoding: Base64 / Base64Url`](documentation/Base64.md)

### Feedback and Notifications

Use **Feedback** for progress, confirmation, cancellation and safe localized results.
Use **Notifications** for a recipient's inbox, optional persistence, scheduling and delivery.
Install only the renderer or provider you need. The implementation is open source under MIT.

- [Installation, package matrix and working examples](documentation/Feedback-Notifications.md)
- [Установка и примеры на русском](documentation/Feedback-Notifications.ru.md)
- [Local browser demo](samples/LocalDemo/Program.cs) and [console example](samples/Console/Program.cs)
- [React and JavaScript](web/feedback/README.md)

### Skopka.Abstraction

The meta-package includes Data, Serialization, OperationResult, Feedback.Core
and Notifications.Core. Database, UI and delivery integrations are separate packages.

---

## License

Licensed under the **MIT License**. See the `LICENSE` file.
