# Birko.Telemetry.AspNetCore

Correlation-ID middleware for ASP.NET Core hosts using Birko telemetry. It reads `X-Correlation-Id` from the request (or
generates a GUID), sets it as `Activity` baggage (`correlation-id`) and echoes it in the response.

## Usage

Import `Birko.Telemetry` and this projitems:

```xml
<Import Project="$(BirkoSrc)\Birko.Telemetry\Birko.Telemetry.projitems" Label="Shared" />
<Import Project="$(BirkoSrc)\Birko.Telemetry.AspNetCore\Birko.Telemetry.AspNetCore.projitems" Label="Shared" />
```

```csharp
using Birko.Telemetry;

builder.Services.AddBirkoTelemetry(options =>
{
    options.EnableCorrelationId = true;
    options.CorrelationIdHeaderName = "X-Correlation-Id";
});

var app = builder.Build();
app.UseBirkoCorrelationId();
```

## Dependencies

- Birko.Telemetry
- Microsoft.AspNetCore.App (FrameworkReference, supplied by the host)

## Running tests

```bash
cd tests/Birko.Telemetry.AspNetCore.Tests
dotnet test --nologo
```

## License

MIT — see the repository's root LICENSE.
