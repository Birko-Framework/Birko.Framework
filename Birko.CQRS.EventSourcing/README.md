# Birko.CQRS.EventSourcing

Name event-sourced events after the command that caused them.

## Features
- One pipeline step: every command runs inside a cause named after it.
- Only `[RecordInCause]` properties are recorded; queries are untouched.

## Usage
```csharp
services.AddCqrs().AddCommandCauses();
```

## Running tests
`dotnet test --nologo` from `tests/Birko.CQRS.EventSourcing.Tests/`.

## License
MIT — see the repository's root `LICENSE`.
