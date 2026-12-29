# Birko.Security.Desktop

The operating system's per-user secret store for desktop apps, as an `ISecretProvider`.

## Features
- Windows: Credential Manager (per user, this machine), no package.
- Linux and macOS: refused by name until built; never a plaintext fallback.
- Keys ignore case; values up to 2560 bytes of UTF-8.

## Usage
```csharp
ISecretProvider secrets = DesktopSecretProvider.ForCurrentUser("MyApp");
await secrets.SetSecretAsync("openai/api-key", key);
var stored = await secrets.GetSecretAsync("openai/api-key");
```

## Running tests
`dotnet test --nologo` from `tests/Birko.Security.Desktop.Tests/`.

## License
MIT — see the repository's root `LICENSE`.
