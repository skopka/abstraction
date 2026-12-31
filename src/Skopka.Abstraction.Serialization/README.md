# Skopka.Abstraction.Serialization

Serialization-related primitives and helpers.

Currently this package provides one feature: `Optional<T>` (tri-state wrapper: Missing / Null / Value) plus JSON integration.

## Install

```bash
dotnet add package Skopka.Abstraction.Serialization
```

## Optional<T> overview

`Optional<T>` helps you distinguish:

- Missing (property not present)
- Null (property present and set to null)
- Value (property present with value)

## Documentation

- [Source documentation](https://github.com/skopka/abstraction/blob/v0.3.2/documentation/Optional.md)

Version 0.3.2 preserves the Data, OperationResult and Serialization APIs.

Guides and API reference

- [Product overview (English)](https://products.skopka.ru/en/abstraction/index.html)
- [English guide](https://products.skopka.ru/guides/en/abstraction.html)
- [Russian guide](https://products.skopka.ru/guides/ru/abstraction.html)
- [API reference](https://products.skopka.ru/api/abstraction/index.html)

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
