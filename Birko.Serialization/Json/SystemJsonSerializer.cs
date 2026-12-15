using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Serialization.Json
{
    /// <summary>
    /// JSON serializer using System.Text.Json (built-in, no external dependencies).
    /// </summary>
    /// <remarks>
    /// The writer options govern the formatting of every write (SH-M270). They are folded into the serializer options
    /// the writes use — <c>Indented</c>, <c>Encoder</c>, <c>IndentCharacter</c>, <c>IndentSize</c>, <c>NewLine</c> and
    /// <c>MaxDepth</c> each have a serializer-options counterpart — so the stream writes still stream. Omitted, the writer
    /// options follow the serializer options. Reads use the serializer options as given.
    /// </remarks>
    public class SystemJsonSerializer : ISerializer
    {
        private readonly JsonSerializerOptions _options;
        private readonly JsonWriterOptions? _writerOptions;
        private JsonSerializerOptions? _writeOptionsCopy;

        /// <summary>
        /// The options the writes use: the serializer options themselves, or — with writer options — a copy carrying
        /// them, made on first write so the caller can finish configuring the options after construction, as before.
        /// </summary>
        private JsonSerializerOptions _writeOptions =>
            _writerOptions is not { } w ? _options : _writeOptionsCopy ??= WithWriter(_options, w);

        public SystemJsonSerializer(JsonSerializerOptions? options = null, JsonWriterOptions? writerOptions = null)
        {
            _options = options ?? new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = false
            };
            _writerOptions = writerOptions;
        }

        /// <summary>
        /// A write copy of <paramref name="options"/> carrying what <paramref name="w"/> sets. A writer value left at
        /// <see cref="JsonWriterOptions"/>'s default keeps the serializer options' value, so writer options given only to
        /// indent do not reset a caller's encoder, depth or indentation shape (TASK-167's merge gate). Indentation itself
        /// is the writer's to decide, either way: a bool has no "not set", and SH-M270 made the writer options govern.
        /// </summary>
        private static JsonSerializerOptions WithWriter(JsonSerializerOptions options, JsonWriterOptions w)
        {
            var defaults = new JsonWriterOptions();
            return new JsonSerializerOptions(options)
            {
                WriteIndented = w.Indented,
                Encoder = w.Encoder ?? options.Encoder,
                MaxDepth = w.MaxDepth == 0 ? options.MaxDepth : w.MaxDepth,
                IndentCharacter = w.IndentCharacter == defaults.IndentCharacter ? options.IndentCharacter : w.IndentCharacter,
                IndentSize = w.IndentSize == defaults.IndentSize ? options.IndentSize : w.IndentSize,
                NewLine = w.NewLine == defaults.NewLine ? options.NewLine : w.NewLine
            };
        }

        public string ContentType => "application/json";

        public SerializationFormat Format => SerializationFormat.Json;

        public string Serialize(object? value) => JsonSerializer.Serialize(value, TypeOf(value), _writeOptions);

        public string Serialize<T>(T value) => JsonSerializer.Serialize(value, TypeOf(value), _writeOptions);

        public object? Deserialize(string data, Type type)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(type);
            return JsonSerializer.Deserialize(data, type, _options);
        }

        public T? Deserialize<T>(string data)
        {
            ArgumentNullException.ThrowIfNull(data);
            return JsonSerializer.Deserialize<T>(data, _options);
        }

        public byte[] SerializeToBytes(object? value) => JsonSerializer.SerializeToUtf8Bytes(value, TypeOf(value), _writeOptions);

        public byte[] SerializeToBytes<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, TypeOf(value), _writeOptions);

        public object? DeserializeFromBytes(byte[] data, Type type)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(type);
            return JsonSerializer.Deserialize(WithoutBom(data), type, _options);
        }

        public T? DeserializeFromBytes<T>(byte[] data)
        {
            ArgumentNullException.ThrowIfNull(data);
            return JsonSerializer.Deserialize<T>(WithoutBom(data), _options);
        }

        public void Serialize(Stream stream, object? value)
        {
            ArgumentNullException.ThrowIfNull(stream);
            JsonSerializer.Serialize(stream, value, TypeOf(value), _writeOptions);
        }

        public void Serialize<T>(Stream stream, T value)
        {
            ArgumentNullException.ThrowIfNull(stream);
            JsonSerializer.Serialize(stream, value, TypeOf(value), _writeOptions);
        }

        public object? Deserialize(Stream stream, Type type)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(type);
            return JsonSerializer.Deserialize(stream, type, _options);
        }

        public T? Deserialize<T>(Stream stream)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return JsonSerializer.Deserialize<T>(stream, _options);
        }

        public Task SerializeAsync(Stream stream, object? value, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return SerializerSupport.Start(
                () => JsonSerializer.SerializeAsync(stream, value, TypeOf(value), _writeOptions, cancellationToken), cancellationToken);
        }

        public Task SerializeAsync<T>(Stream stream, T value, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return SerializerSupport.Start(
                () => JsonSerializer.SerializeAsync(stream, value, TypeOf(value), _writeOptions, cancellationToken), cancellationToken);
        }

        public Task<object?> DeserializeAsync(Stream stream, Type type, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(type);
            return SerializerSupport.Start(
                () => JsonSerializer.DeserializeAsync(stream, type, _options, cancellationToken).AsTask(), cancellationToken);
        }

        public Task<T?> DeserializeAsync<T>(Stream stream, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return SerializerSupport.Start(
                () => JsonSerializer.DeserializeAsync<T>(stream, _options, cancellationToken).AsTask(), cancellationToken);
        }

        private static Type TypeOf(object? value) => value?.GetType() ?? typeof(object);

        /// <summary>
        /// SH-M265 (the user's decision, after TASK-167's merge gate): the generic overloads write as <c>T</c>, as they
        /// always did, so a base-typed reference limits what is written — a derived object passed as its base is written
        /// with the base's members only. Newtonsoft and YAML write the runtime type instead; their libraries do.
        /// </summary>
        private static Type TypeOf<T>(T value) => typeof(T);

        private static ReadOnlySpan<byte> WithoutBom(byte[] data) =>
            data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF ? data.AsSpan(3) : data;
    }
}
