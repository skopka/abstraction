
# Skopka.Abstraction.Data

Small data helpers (currently: Base64 / Base64Url).

## Install

```bash
dotnet add package Skopka.Abstraction.Encoding
```

## Quick start

```c#
var bytes = Guid.NewGuid().ToByteArray();

var b64 = bytes.ToBase64();
var b64url = bytes.ToBase64Url();

var back1 = b64.FromBase64();
var back2 = b64url.FromBase64Url();
```

## Documentation

- [Source documentation](https://github.com/skopka/abstraction/blob/v0.3.2/documentation/Base64.md)

Version 0.3.2 preserves the Data, OperationResult and Serialization APIs.

Guides and API reference

- [Product overview (English)](https://products.skopka.ru/en/abstraction/index.html)
- [English guide](https://products.skopka.ru/guides/en/abstraction.html)
- [Russian guide](https://products.skopka.ru/guides/ru/abstraction.html)
- [API reference](https://products.skopka.ru/api/abstraction/index.html)

## License

[MIT](https://github.com/skopka/abstraction/blob/v0.3.2/LICENSE). Include the copyright and permission notice when redistributing this package.
