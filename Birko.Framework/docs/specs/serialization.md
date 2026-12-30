---
area: serialization
generated-at: 1a36dc20fa7191246a18a1e3acb6fd7567a15649
generated-on: 2026-12-15
sources:
  - ../Birko.Serialization.MessagePack/MessagePackBinarySerializer.cs
  - ../Birko.Serialization.Newtonsoft/NewtonsoftJsonSerializer.cs
  - ../Birko.Serialization.Protobuf/ProtobufBinarySerializer.cs
  - ../Birko.Serialization.Yaml/YamlDotNetSerializer.cs
  - ../Birko.Serialization/Core/ISerializer.cs
  - ../Birko.Serialization/Core/SerializationFormat.cs
  - ../Birko.Serialization/Core/SerializerSupport.cs
  - ../Birko.Serialization/Json/SystemJsonSerializer.cs
  - ../Birko.Serialization/Xml/SystemXmlSerializer.cs
# source-commits: omitted — since the monorepo migration (TASK-457) every source above is inside this
# repo, so `generated-at` covers them (regen step 5c). The old per-sibling shas no longer resolve here.
shaped-by: []
# Evidence pass ran 2026-10-12 over 325 feature-linked tasks: 59 resolved, 266 did not —
# polyrepo-era `pr:` shas the history import rewrote, or no reachable commit whose subject leads with the
# task id; 9 of those are refused by the state gate (todo/cancelled). Earlier entries kept append-only.
shaped-by-derived: true
shaped-by-unresolved: 266
---

# Serializer abstraction and format round-trip guarantees

## Purpose

`Birko.Serialization` defines one interface, `ISerializer`, that every serialization format in the
framework implements. It gives callers a single shape — serialize to a string, to a `byte[]`, or to a
`Stream`, synchronously or asynchronously, with a typed (`<T>`) or an untyped (`object` + `Type`)
overload for each — so that a component which needs to persist or transmit an object graph can be
handed a format at composition time rather than hard-coding one. Six implementations exist across five
sibling projects: `SystemJsonSerializer` and `SystemXmlSerializer` (in the dependency-free core
project), plus `NewtonsoftJsonSerializer`, `MessagePackBinarySerializer`, `ProtobufBinarySerializer`
and `YamlDotNetSerializer` in optional siblings that each pull in one third-party package. Consumers
include message-queue transports, job payload storage, workflow persistence and file-based stores.

The interface is a shape contract with a shared core of behaviour: every implementation writes a null graph in its
format's null form (Protobuf excepted), writes text as UTF-8 with no
byte-order mark and reads it strictly, refuses an empty text payload, and gives its async members one shape. Beyond that
core the implementations remain thin adapters over their libraries, and this document records where those still
differ.

## Requirements

### Requirement: Uniform serializer surface

The system SHALL expose every serialization format through `Birko.Serialization.ISerializer`, which
declares three identity members (`ContentType`, `StringContentType`, `Format`) and sixteen conversion members:
`Serialize` / `Deserialize` for `string`, `SerializeToBytes` / `DeserializeFromBytes` for `byte[]`, `Serialize` /
`Deserialize` for `Stream`, and `SerializeAsync` / `DeserializeAsync` for `Stream` — each of those eight in both an
untyped (`object?` value, `Type` target) and a generic (`T`) form. All four deserialization return shapes SHALL be
nullable (`object?`, `T?`). `StringContentType` SHALL have a default implementation returning `ContentType`, so an
implementation need not declare it.

#### Scenario: Every implementation covers the whole surface

- **Given** the six concrete types `SystemJsonSerializer`, `SystemXmlSerializer`, `NewtonsoftJsonSerializer`, `MessagePackBinarySerializer`, `ProtobufBinarySerializer`, `YamlDotNetSerializer`
- **When** each is assigned to an `ISerializer` variable
- **Then** it compiles, because each declares the eighteen members without a default, with no explicit-interface or `NotSupportedException` stubs; only the two binary serializers declare `StringContentType`

#### Scenario: A decoded null is a legitimate result, not an error

- **Given** any implementation and a payload that decodes to no value (for example the JSON text `null`)
- **When** `Deserialize<T>(data)` is called
- **Then** no implementation contains a throw for that case; the declared return type is `T?` and the caller must null-check

### Requirement: Format and content-type identification

The system SHALL report a fixed `SerializationFormat` and a fixed `ContentType` string per
implementation: `SystemJsonSerializer` → `Json` / `application/json`; `NewtonsoftJsonSerializer` →
`Json` / `application/json`; `MessagePackBinarySerializer` → `MessagePack` /
`application/x-msgpack`; `ProtobufBinarySerializer` → `Protobuf` / `application/x-protobuf`;
`SystemXmlSerializer` → `Xml` / `application/xml`; `YamlDotNetSerializer` → `Yaml` /
`application/yaml`. `StringContentType` SHALL equal `ContentType` for the four text formats and SHALL be
`application/x-msgpack+base64` / `application/x-protobuf+base64` for the two binary ones, whose string overloads return
base64. `SerializationFormat` SHALL enumerate exactly `Json`, `MessagePack`, `Protobuf`, `Xml`, `Yaml`.

#### Scenario: Content type is a constant expression-bodied property

- **Given** an instance of `MessagePackBinarySerializer`
- **When** `ContentType` is read twice, with different constructor options in between
- **Then** both reads return `"application/x-msgpack"` — the value is not derived from configuration

#### Scenario: Format cannot distinguish the two JSON implementations

- **Given** a `SystemJsonSerializer` and a `NewtonsoftJsonSerializer`
- **When** `Format` and `ContentType` are compared
- **Then** both report `SerializationFormat.Json` and `"application/json"`, so a caller selecting a serializer by `Format` cannot tell which JSON stack it will get; their default output agrees on camelCase names and null-valued properties (see "Null-valued properties")

#### Scenario: The message-queue adapter labels a string body by the string content type

- **Given** `new JsonMessageSerializer(new MessagePackBinarySerializer())`, whose message bodies are strings
- **When** its `ContentType` is read for the message header
- **Then** it is `application/x-msgpack+base64`, the serializer's `StringContentType` — not the raw-binary `application/x-msgpack`

### Requirement: Null arguments are rejected before any work; a null graph is written in the format's null form

The system SHALL reject `null` for `data`, `type` and `stream` with `ArgumentNullException`, via
`ArgumentNullException.ThrowIfNull`, on every conversion member. A `null` value SHALL be written in the format's null
form and SHALL read back as null: `SystemJsonSerializer` and `NewtonsoftJsonSerializer` write `null`,
`YamlDotNetSerializer` the empty document `--- `, `MessagePackBinarySerializer` the nil byte `C0`, and
`SystemXmlSerializer`'s generic overloads an element named for `T` carrying `xsi:nil="true"`. `ProtobufBinarySerializer`
SHALL reject a null value with `ArgumentNullException`, because protobuf has no null form: its zero-byte encoding reads
back as a default object. `SystemXmlSerializer`'s untyped overloads SHALL reject a null value with
`ArgumentNullException`, because XML names its root element after the type and an untyped null has none.

#### Scenario: A null graph round-trips as null

- **Given** any of the five implementations other than Protobuf
- **When** `Serialize<T>(null)`, `SerializeToBytes<T>(null)` or `Serialize<T>(stream, null)` is called and the result read back as `T`
- **Then** the read returns null

#### Scenario: Protobuf refuses a null graph

- **Given** a `ProtobufBinarySerializer`
- **When** any write member is called with a null value
- **Then** `ArgumentNullException` is thrown

#### Scenario: XML refuses an untyped null

- **Given** a `SystemXmlSerializer`
- **When** `Serialize((object?)null)`, `SerializeToBytes((object?)null)` or `Serialize(stream, (object?)null)` is called
- **Then** `ArgumentNullException` is thrown; `Serialize<T>(null)` writes the `xsi:nil` element

#### Scenario: Value types are never rejected

- **Given** a `SystemJsonSerializer`
- **When** `Serialize<int>(0)` is called
- **Then** serialization proceeds

### Requirement: Binary formats expose their string overloads as Base64

The system SHALL implement the `string`-returning members of `MessagePackBinarySerializer` and
`ProtobufBinarySerializer` as `Convert.ToBase64String` over the binary payload, and their
`string`-consuming members as `Convert.FromBase64String` followed by binary decoding, and SHALL say so through
`StringContentType` (`…+base64`). The text formats (`SystemJsonSerializer`, `NewtonsoftJsonSerializer`,
`SystemXmlSerializer`, `YamlDotNetSerializer`) SHALL return their native text form from the same members.

#### Scenario: MessagePack string round-trip goes via Base64

- **Given** a `MessagePackBinarySerializer` and a POCO
- **When** `Serialize(poco)` is called
- **Then** the returned string is the Base64 encoding of `MessagePackSerializer.Serialize(...)` output, and `Deserialize<T>(thatString)` decodes it back

#### Scenario: Malformed Base64 surfaces as FormatException, not a serialization error

- **Given** a `ProtobufBinarySerializer`
- **When** `Deserialize<T>("not base64!")` is called
- **Then** `Convert.FromBase64String` throws `FormatException` before protobuf-net is reached — the failure is not a protobuf error type

### Requirement: Per-implementation default configuration, replaceable wholesale

The system SHALL apply these defaults when the constructor's optional configuration argument is
omitted, and SHALL use a caller-supplied argument verbatim with no merging, no partial override and no
re-application of the defaults:

- `SystemJsonSerializer`: `JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = false }`, and `JsonWriterOptions` taken from the serializer options in use (`Indented`, `Encoder`, `IndentCharacter`, `IndentSize`, `NewLine`, `MaxDepth`)
- `NewtonsoftJsonSerializer`: `JsonSerializerSettings { ContractResolver = CamelCasePropertyNamesContractResolver, NullValueHandling = NullValueHandling.Include, Formatting = Formatting.None }`
- `MessagePackBinarySerializer`: `MessagePackSerializerOptions.Standard.WithResolver(ContractlessStandardResolver.Instance)` with the untrusted-data security profile (see "MessagePack defaults")
- `YamlDotNetSerializer`: a `SerializerBuilder` with `CamelCaseNamingConvention`, and a `DeserializerBuilder` with `CamelCaseNamingConvention` plus `IgnoreUnmatchedProperties()`
- `SystemXmlSerializer`: `XmlWriterSettings { Indent = false, OmitXmlDeclaration = false, Encoding = new UTF8Encoding(false) }` and `XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }`
- `ProtobufBinarySerializer`: **no configuration at all** — the type has no constructor and no fields

#### Scenario: Supplied XML reader settings are used as given and still refuse a DTD

- **Given** a caller who wants indented XML and constructs `new SystemXmlSerializer(new XmlWriterSettings { Indent = true }, new XmlReaderSettings())`
- **When** a `Deserialize` overload reads a document with a `<!DOCTYPE …>`
- **Then** the reader uses the caller's settings object, whose .NET defaults are `DtdProcessing.Prohibit` with no resolver, so the read fails; only settings that set `DtdProcessing.Parse` or a resolver turn DTD processing on

#### Scenario: Protobuf serializes with the type model it was given

- **Given** `new ProtobufBinarySerializer(model)` where `model` is a `RuntimeTypeModel` on which an unannotated type was registered
- **When** a value of that type is serialized and read back
- **Then** it round-trips through `model`, and protobuf-net's process-wide default model is untouched; with no model the
  serializer uses `RuntimeTypeModel.Default` (TASK-191, SH-L247)

#### Scenario: YAML ignores keys with no matching member

- **Given** a default-constructed `YamlDotNetSerializer` and YAML text carrying a key not present on `T`
- **When** `Deserialize<T>(yaml)` is called
- **Then** the extra key is ignored, because the default deserializer is built with `IgnoreUnmatchedProperties()`, as the
  class remarks say, with how to get a strict reader (TASK-191, SH-L248); no other implementation configures an
  equivalent, so their behaviour follows their own library's default and is not normalised

### Requirement: Null-valued properties are written by both JSON implementations

The system SHALL, in its default `NewtonsoftJsonSerializer` configuration, write null-valued properties
(`NullValueHandling.Include`), as the default `SystemJsonSerializer` does, so the two implementations that advertise
the same `Format` and `ContentType` produce the same members for the same object.

#### Scenario: The same POCO yields the same members

- **Given** a POCO with a non-null `Name` and a null `Description`
- **When** it is serialized by a default `NewtonsoftJsonSerializer` and by a default `SystemJsonSerializer`
- **Then** both outputs contain `"description":null`

### Requirement: XML declaration encoding agrees across all overloads

The system SHALL emit an XML declaration on every `SystemXmlSerializer` write path
(`OmitXmlDeclaration = false`), and the declared encoding SHALL be the same for the string overloads
as for the `byte[]` and `Stream` overloads. To achieve this the string overloads SHALL write through
the private `EncodedStringWriter`, a `StringWriter` subclass whose `Encoding` property returns
`_writerSettings.Encoding` rather than `StringWriter`'s inherent UTF-16.

#### Scenario: String and byte output declare the same encoding

- **Given** a default-constructed `SystemXmlSerializer`
- **When** `Serialize(value)` and `SerializeToBytes(value)` are both called
- **Then** both payloads begin with an `<?xml … encoding="utf-8"?>` declaration; without `EncodedStringWriter` the string overload would have declared `utf-16` while the bytes declared `utf-8`

#### Scenario: Byte output carries no byte-order mark

- **Given** a default-constructed `SystemXmlSerializer` whose writer encoding is `new UTF8Encoding(false)`
- **When** `SerializeToBytes(value)` is called
- **Then** the returned array starts at `<` (`0x3C`), with no `EF BB BF` preamble

### Requirement: XML reads are hardened against DTD and external entities by default

The system SHALL create every `SystemXmlSerializer` read path's `XmlReader` from
`_readerSettings`, whose default value sets `DtdProcessing = DtdProcessing.Prohibit` and
`XmlResolver = null`. This SHALL apply uniformly to the string, `byte[]`, `Stream` and async
deserialize overloads.

#### Scenario: A document with a DOCTYPE is refused

- **Given** a default-constructed `SystemXmlSerializer` and XML text containing a `<!DOCTYPE …>` declaration
- **When** `Deserialize<T>(xml)` is called
- **Then** the read fails rather than processing the DTD, because `DtdProcessing.Prohibit` is in force

### Requirement: A fresh XmlSerializer is constructed on every XML call

The system SHALL construct `new XmlSerializer(...)` inside each of the twelve `SystemXmlSerializer`
conversion members; it SHALL NOT hold or populate any serializer cache field.

#### Scenario: No cached serializer state exists

- **Given** the `SystemXmlSerializer` type
- **When** its fields are inspected
- **Then** only `_writerSettings` and `_readerSettings` exist; every conversion member constructs a new `XmlSerializer` for `typeof(T)`, the caller's `Type`, or an untyped value's own type (`typeof(object)` for a null)

### Requirement: Untyped overloads write by runtime type; generic overloads write as the declared type

The system SHALL write every untyped overload by the value's runtime type. The generic overloads of
`SystemJsonSerializer`, `MessagePackBinarySerializer`, `ProtobufBinarySerializer` and `SystemXmlSerializer` SHALL write
as `T`, so a base-typed reference limits what is written: a derived object passed as its base is written with the base's
members only (System.Text.Json, MessagePack), whole through declared subtypes (`[ProtoInclude]`, `[XmlInclude]`), or
refused (XML, an undeclared subtype). `NewtonsoftJsonSerializer` and `YamlDotNetSerializer` SHALL write the runtime
type, because their libraries do. `Serialize<TBase>(derived)` and `Serialize((object)derived)` are therefore not
equivalent in System.Text.Json and MessagePack. A null value is written as `T` (or `object` untyped).

#### Scenario: A base-typed reference limits what System.Text.Json and MessagePack write

- **Given** `class Derived : Base` with a member only `Derived` declares, and a `Derived` instance held as `Base`
- **When** `SerializeToBytes<Base>(instance)` is called on `SystemJsonSerializer` or `MessagePackBinarySerializer`
- **Then** the derived member is not written
- **And** `NewtonsoftJsonSerializer` and `YamlDotNetSerializer` write it

#### Scenario: A System.Text.Json polymorphic base keeps its discriminator

- **Given** `Base` carrying `[JsonPolymorphic]` and `[JsonDerivedType(typeof(Derived), "derived")]`
- **When** a `Derived` held as `Base` is written by `Serialize<Base>` and read by `Deserialize<Base>`
- **Then** the result is a `Derived` with its members

#### Scenario: XML writes a declared derived type whole

- **Given** `Base` carrying `[XmlInclude(typeof(Derived))]`
- **When** a `Derived` held as `Base` is written by `Serialize<Base>` and read by `Deserialize<Base>`
- **Then** the result is a `Derived` with its members

### Requirement: JsonWriterOptions govern every System.Text.Json write

The system SHALL let the writer options govern the formatting of every `SystemJsonSerializer` write — string, `byte[]`,
`Stream` and async — by folding them into a copy of the serializer options used for writing: `Indented`, `Encoder`,
`IndentCharacter`, `IndentSize`, `NewLine` and `MaxDepth` become `WriteIndented`, `Encoder`, `IndentCharacter`,
`IndentSize`, `NewLine` and `MaxDepth`, except that a writer value left at `JsonWriterOptions`' default (a null encoder, a
zero depth, the default indent character, size and new line) SHALL keep the serializer options' value; indentation
SHALL be the writer options' `Indented`, in both directions. The write copy SHALL be made on first write, so options the
caller finishes configuring after construction reach the writes. When the constructor is given no writer options the writes SHALL use the
serializer options as given. The writes SHALL use System.Text.Json's own string, UTF-8, stream and async stream APIs, so
a stream write streams; the reads SHALL use the serializer options as given.

#### Scenario: WriteIndented governs the generic stream write

- **Given** `new SystemJsonSerializer(new JsonSerializerOptions { WriteIndented = true })` — `writerOptions` omitted
- **When** the same value is written by `Serialize(stream, (object)value)` and by `Serialize<T>(stream, value)`
- **Then** both write indented JSON

#### Scenario: Writer options govern the string and byte overloads

- **Given** `new SystemJsonSerializer(null, new JsonWriterOptions { Indented = true })`
- **When** `Serialize(value)`, `SerializeToBytes(value)` or `SerializeAsync(stream, value)` is called
- **Then** the output is indented

#### Scenario: Writer options given only to indent keep the caller's encoder and depth

- **Given** serializer options with `JavaScriptEncoder.UnsafeRelaxedJsonEscaping` and `MaxDepth = 256`, and `new JsonWriterOptions { Indented = true }`
- **When** a value containing `é<` and a graph 100 levels deep are written
- **Then** the output is indented, `é<` is not escaped, and no depth error is thrown

#### Scenario: Writer options switch indentation off too

- **Given** serializer options with `WriteIndented = true` and `new JsonWriterOptions { Indented = false }`
- **When** a value is written by any overload
- **Then** the output is compact

### Requirement: Cancellation is observed before the work, and in the work where the library allows

The system SHALL observe `CancellationToken` on the async members as follows:

- every implementation SHALL check the token before any work, returning a cancelled `Task` for a cancelled token;
- `SystemJsonSerializer`: the token is forwarded to `JsonSerializer.SerializeAsync` / `DeserializeAsync` — cancellation
  can interrupt work in progress;
- `MessagePackBinarySerializer`: the token is forwarded to `MessagePackSerializer.SerializeAsync` / `DeserializeAsync`;
- `NewtonsoftJsonSerializer`: the token is forwarded to `FlushAsync` on the writes; the reads run synchronously;
- `SystemXmlSerializer`, `ProtobufBinarySerializer`, `YamlDotNetSerializer`: no async library API exists, so the work
  runs synchronously after the check, and a token cancelled after it has no effect.

#### Scenario: Pre-cancelled token stops the XML writer before any bytes are emitted

- **Given** a `SystemXmlSerializer` and a `CancellationToken` that is already cancelled
- **When** `SerializeAsync(stream, value, token)` is invoked
- **Then** the call returns a cancelled `Task` and the stream is untouched

#### Scenario: Cancelling mid-write is ignored by the sync-wrapped implementations

- **Given** a `YamlDotNetSerializer` and a token cancelled immediately after `SerializeAsync` begins
- **When** the serialization proceeds
- **Then** the write completes in full; the only token check happened before the work started

### Requirement: Async members throw a null argument at the call and report everything else in the Task

The system SHALL, on every `*Async` member of every implementation, throw `ArgumentNullException` for a null argument
at the call, before a `Task` exists (for Protobuf, a null value included), and SHALL report a cancelled token and every
failure of the work through the returned `Task` — never by throwing at the call. Where the library has no async API
(XML, YAML, Protobuf, Newtonsoft's reads) the work SHALL run on the caller's thread and the `Task` SHALL be complete
when the call returns.

#### Scenario: A null stream throws at the call

- **Given** any implementation
- **When** `SerializeAsync(null!, value)` or `DeserializeAsync<T>(null!)` is called without awaiting
- **Then** `ArgumentNullException` is thrown by the call itself

#### Scenario: A cancelled token and a failed read arrive in the Task

- **Given** any implementation
- **When** an async member is called with a cancelled token, or `DeserializeAsync<T>` with bytes that cannot be read
- **Then** the call returns a `Task` — cancelled, or faulted with the library's error — and throws nothing itself

### Requirement: The caller's stream is not taken over

The system SHALL NOT close or dispose a `Stream` passed by the caller. `NewtonsoftJsonSerializer` and
`YamlDotNetSerializer` SHALL construct their `StreamWriter` / `StreamReader` with `leaveOpen: true`.
`SystemJsonSerializer` SHALL pass the stream to System.Text.Json, which does not own it. `MessagePackBinarySerializer` and `ProtobufBinarySerializer` SHALL hand the
stream straight to their library. `SystemXmlSerializer` SHALL create its `XmlWriter` / `XmlReader`
from `_writerSettings` / `_readerSettings`. The writer settings are a copy of the caller's (or the defaults) with
`CloseOutput` always off, and with BOM-free UTF-8 in place of an encoding that would write a byte-order mark or is null
(TASK-191, SH-L240, SH-L244), so a caller's settings can neither close the stream nor bring back a BOM.

#### Scenario: A stream survives consecutive writes

- **Given** an open `MemoryStream` and a `NewtonsoftJsonSerializer`
- **When** `Serialize(stream, a)` is called and then `Serialize(stream, b)`
- **Then** the second call succeeds, because the first `StreamWriter` was created with `leaveOpen: true`

#### Scenario: Caller-supplied XML settings cannot close the stream

- **Given** `new SystemXmlSerializer(new XmlWriterSettings { Indent = true, CloseOutput = true })`
- **When** `Serialize(stream, value)` returns and its `using var xmlWriter` is disposed
- **Then** the caller's stream is still open, and neither it nor `SerializeToBytes` starts with `EF BB BF`

### Requirement: Text is written without a byte-order mark and read strictly

The system SHALL write `NewtonsoftJsonSerializer` and `YamlDotNetSerializer` text — stream and `byte[]` alike —
as UTF-8 with no byte-order mark — keeping the encoder's replacement fallback, so a string holding a lone surrogate is
written as before (YamlDotNet's own emitter refuses one) — and SHALL read their `byte[]` payloads skipping a leading
byte-order mark and throwing `DecoderFallbackException` on bytes that are not UTF-8; their stream reads detect a
byte-order mark and decode strictly too — the reader's encoding declares the UTF-8 preamble and its own
byte-order-mark detection is off, so a BOM does not swap in a lenient decoder, and a UTF-16 or UTF-32 BOM is not
honoured. `SystemJsonSerializer` SHALL read `byte[]` payloads skipping a leading byte-order mark.
`SystemXmlSerializer` SHALL use `new UTF8Encoding(false)` and leave decoding to `XmlReader`.

#### Scenario: Stream bytes and byte-array bytes are the same

- **Given** a `YamlDotNetSerializer` and a value
- **When** `SerializeToBytes(value)` is compared with the contents of a `MemoryStream` written by `Serialize(stream, value)`
- **Then** neither starts with `EF BB BF`

#### Scenario: Cross-overload transfer succeeds on the byte path

- **Given** bytes produced by `NewtonsoftJsonSerializer.Serialize(stream, value)`, or any text payload prefixed with `EF BB BF`
- **When** they are handed to `DeserializeFromBytes<T>(bytes)`
- **Then** the value reads back

### Requirement: Text formats go through a string on the byte path; binary and System.Text.Json do not

The system SHALL implement `NewtonsoftJsonSerializer` and `YamlDotNetSerializer` byte members as
text-then-UTF-8 conversions (`Serialize(value)` → strict UTF-8 bytes, and strict decoding → `Deserialize(text, …)`);
`YamlDotNetSerializer` SHALL also read a stream as text before parsing it. `SystemJsonSerializer` SHALL write UTF-8
bytes with `SerializeToUtf8Bytes` and read them with System.Text.Json's UTF-8 API. `SystemXmlSerializer` SHALL use a
`MemoryStream` with `XmlWriter` / `XmlReader`. `MessagePackBinarySerializer` and `ProtobufBinarySerializer` SHALL
operate on bytes natively.

#### Scenario: Invalid UTF-8 is refused, not replaced

- **Given** a `YamlDotNetSerializer` or `NewtonsoftJsonSerializer` and a `byte[]` that is not valid UTF-8
- **When** `DeserializeFromBytes<T>(bytes)` is called
- **Then** `DecoderFallbackException` is thrown; no replacement character reaches the parser

### Requirement: An empty text payload is refused

The system SHALL refuse an empty or whitespace payload with `InvalidDataException` on every read path of
`NewtonsoftJsonSerializer` and `YamlDotNetSerializer` (string, `byte[]`, `Stream`, async), as `SystemJsonSerializer`
and `MessagePackBinarySerializer` refuse it through their libraries. Newtonsoft's stream check SHALL read characters,
not a token, and hand the first non-blank one back to the parser, so the caller's reader settings (date and float
parsing, culture) still govern the first token; it SHALL use `Read`, which waits for more input, never `Peek`, which
answers end-of-input after a short read from a network or pipe stream. `ProtobufBinarySerializer` SHALL read empty bytes
as a default object, because they are a valid protobuf message.

#### Scenario: An empty payload is not a null

- **Given** a `NewtonsoftJsonSerializer` or `YamlDotNetSerializer`
- **When** `Deserialize<T>("")`, `DeserializeFromBytes<T>(Array.Empty<byte>())` or `Deserialize<T>(emptyStream)` is called
- **Then** `InvalidDataException` is thrown, so an empty payload is never confused with a written null

### Requirement: MessagePack streams without an intermediate copy and flows the token through the work

The system SHALL use MessagePack's native `(Type|T, Stream, options[, CancellationToken])` overloads
for all four stream members and both async pairs, so no intermediate `byte[]` or `MemoryStream` copy
of the payload is made and the cancellation token reaches the actual serialize/deserialize work.

#### Scenario: No buffering layer exists between the caller's stream and MessagePack

- **Given** a `MessagePackBinarySerializer` and a `Stream`
- **When** `Serialize(stream, (object)value)` is called
- **Then** the body is the single call `MessagePackSerializer.Serialize(type, stream, value, _options)` with the value's own type — no `MemoryStream`, no `ToArray()`, no `CopyTo`

### Requirement: MessagePack defaults are contractless and treat the payload as untrusted

The system SHALL default `MessagePackBinarySerializer` to
`MessagePackSerializerOptions.Standard.WithResolver(ContractlessStandardResolver.Instance).WithSecurity(MessagePackSecurity.UntrustedData)`,
meaning target types need no `[MessagePackObject]` / `[Key]` annotations and reads carry MessagePack's object-graph
depth limit (500 levels; a deeper payload is refused) and hash-collision-resistant comparers. Where MessagePack has no collision-resistant comparer for a hash
collection's key type — a key of the caller's own type, which `UntrustedData` refuses with `TypeAccessException` — the
key type's default comparer SHALL be used — so such a collection has no hash-flood protection; options carrying
`MessagePackSecurity.UntrustedData` refuse those key types instead. It SHALL NOT apply any LZ4 compression option. Options passed to the constructor
replace the default whole, security included.

#### Scenario: An unannotated POCO round-trips

- **Given** a plain public class with public properties and no MessagePack attributes
- **When** it is passed to `SerializeToBytes` and then `DeserializeFromBytes<T>`
- **Then** the round-trip succeeds, because the contractless resolver maps members by name

#### Scenario: The default carries the untrusted-data profile

- **Given** the `MessagePackBinarySerializer` constructor with `options` omitted
- **When** the constructed `_options` is inspected
- **Then** its `Security` is hash-collision resistant with `UntrustedData`'s maximum object-graph depth

#### Scenario: A dictionary keyed by the caller's own type still reads

- **Given** a default `MessagePackBinarySerializer` and a `Dictionary<CustomKey, int>` whose key is a record
- **When** it is written and read back
- **Then** the dictionary is restored, with no `TypeAccessException`

### Requirement: The Protobuf serializer is stateless and process-global

The system SHALL implement `ProtobufBinarySerializer` with no fields and no constructor, dispatching
every member to the static `ProtoBuf.Serializer` facade.

#### Scenario: Configuration is not per-instance

- **Given** two independently constructed `ProtobufBinarySerializer` instances
- **When** the same type is serialized by each
- **Then** the output is identical, because both resolve their type model from protobuf-net's process-global default

#### Scenario: Unannotated types are not supported

- **Given** a POCO with no `[ProtoContract]` / `[ProtoMember]` attributes
- **When** it is serialized
- **Then** the failure comes from protobuf-net's own type-model resolution; the implementation adds no fallback resolver of its own (unlike MessagePack's contractless default)

### Requirement: Protobuf writes by the object's own type and reads by the caller's Type

The system SHALL call `Serializer.Deserialize(type, stream)` in the untyped read overloads, supplying the caller's
`Type`, and SHALL write the untyped overloads through `Serializer.NonGeneric.Serialize(stream, value)`, which resolves
the value's runtime type; the generic overloads SHALL use `Serializer.Serialize<T>(stream, value)`.

#### Scenario: An object-typed write round-trips

- **Given** a `ProtobufBinarySerializer` and an `object`-typed reference to a `[ProtoContract]` instance
- **When** `SerializeToBytes(object value)` is read back with `DeserializeFromBytes(bytes, type)`
- **Then** the members are restored

### Requirement: No implementation moves work to the thread pool

The system SHALL run all serialization and deserialization on the calling thread, or via the underlying library's own
async I/O, in every implementation; `NewtonsoftJsonSerializer.DeserializeAsync` / `DeserializeAsync<T>` SHALL read
synchronously and return a completed `Task`.

#### Scenario: A Newtonsoft async read completes on the caller's thread

- **Given** a `NewtonsoftJsonSerializer` and a `MemoryStream` holding a document
- **When** `DeserializeAsync<T>(stream)` returns
- **Then** the returned `Task` has already completed successfully

### Requirement: Serializer instances hold only immutable configuration

The system SHALL declare every implementation's configuration fields `readonly` and SHALL NOT keep
per-call mutable state on the instance: `SystemXmlSerializer` constructs a new `XmlSerializer` per
call, `NewtonsoftJsonSerializer` constructs a new `JsonSerializer` per stream call,
`SystemJsonSerializer` holds its read options and a write copy carrying the writer options, and
`ProtobufBinarySerializer` holds nothing.

#### Scenario: One instance can serve concurrent callers

- **Given** a single `SystemJsonSerializer` shared by several threads
- **When** each thread calls `SerializeToBytes` concurrently
- **Then** no instance state is mutated — the only fields are the two readonly options objects, which are passed by reference to System.Text.Json
