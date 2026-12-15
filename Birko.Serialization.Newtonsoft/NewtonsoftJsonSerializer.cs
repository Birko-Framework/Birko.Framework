using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace Birko.Serialization.Newtonsoft
{
    /// <summary>
    /// JSON serializer using Newtonsoft.Json. Useful when interoperating with APIs or libraries
    /// that require Newtonsoft-specific features (e.g., JsonProperty attributes, custom converters).
    /// </summary>
    /// <remarks>
    /// The default settings write camelCase names and null-valued properties, as <c>SystemJsonSerializer</c> does, so the
    /// two <see cref="SerializationFormat.Json"/> serializers read each other's output alike (SH-M271; they used to
    /// drop nulls). Writes are UTF-8 with no byte-order mark; reads skip one, refuse bytes that are not UTF-8 and refuse
    /// an empty payload (SH-M263, SH-M266, SH-M267).
    /// </remarks>
    public class NewtonsoftJsonSerializer : ISerializer
    {
        private readonly JsonSerializerSettings _settings;
        private readonly JsonSerializerSettings _readSettings;

        public NewtonsoftJsonSerializer(JsonSerializerSettings? settings = null)
        {
            _settings = settings ?? new JsonSerializerSettings
            {
                ContractResolver = new global::Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver(),
                NullValueHandling = NullValueHandling.Include,
                Formatting = Formatting.None
            };
            // Newtonsoft applies NullValueHandling to reads too: Include would let {"items":null} overwrite an
            // initializer such as `= new()`. The default reads as it always did (Ignore); caller settings apply as given.
            _readSettings = settings ?? new JsonSerializerSettings
            {
                ContractResolver = _settings.ContractResolver,
                NullValueHandling = NullValueHandling.Ignore,
                Formatting = Formatting.None
            };
        }

        public string ContentType => "application/json";

        public SerializationFormat Format => SerializationFormat.Json;

        public string Serialize(object? value) => JsonConvert.SerializeObject(value, _settings);

        // SH-M265: Newtonsoft writes the object's own type, as the decision asks of every serializer.
        public string Serialize<T>(T value) => JsonConvert.SerializeObject(value, _settings);

        public object? Deserialize(string data, Type type)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(type);
            return JsonConvert.DeserializeObject(SerializerSupport.RequireDocument(data, "JSON"), type, _readSettings);
        }

        public T? Deserialize<T>(string data)
        {
            ArgumentNullException.ThrowIfNull(data);
            return JsonConvert.DeserializeObject<T>(SerializerSupport.RequireDocument(data, "JSON"), _readSettings);
        }

        public byte[] SerializeToBytes(object? value) => SerializerSupport.Utf8.GetBytes(Serialize(value));

        public byte[] SerializeToBytes<T>(T value) => SerializerSupport.Utf8.GetBytes(Serialize(value));

        public object? DeserializeFromBytes(byte[] data, Type type)
        {
            ArgumentNullException.ThrowIfNull(data);
            return Deserialize(SerializerSupport.DecodeUtf8(data), type);
        }

        public T? DeserializeFromBytes<T>(byte[] data)
        {
            ArgumentNullException.ThrowIfNull(data);
            return Deserialize<T>(SerializerSupport.DecodeUtf8(data));
        }

        public void Serialize(Stream stream, object? value)
        {
            ArgumentNullException.ThrowIfNull(stream);
            Write(stream, value);
        }

        public void Serialize<T>(Stream stream, T value)
        {
            ArgumentNullException.ThrowIfNull(stream);
            Write(stream, value);
        }

        public object? Deserialize(Stream stream, Type type)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(type);
            return Read(stream, (serializer, reader) => serializer.Deserialize(reader, type));
        }

        public T? Deserialize<T>(Stream stream)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return Read(stream, (serializer, reader) => serializer.Deserialize<T>(reader));
        }

        public Task SerializeAsync(Stream stream, object? value, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return SerializerSupport.Start(() => WriteAsync(stream, value, cancellationToken), cancellationToken);
        }

        public Task SerializeAsync<T>(Stream stream, T value, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return SerializerSupport.Start(() => WriteAsync(stream, value, cancellationToken), cancellationToken);
        }

        // SH-M274: Newtonsoft has no async read. The read runs on the caller's thread, as every other sync-wrapped
        // serializer does, with the token observed before it starts — no Task.Run, which surfaced a pre-cancelled token
        // as TaskCanceledException and could not interrupt the read anyway.
        public Task<object?> DeserializeAsync(Stream stream, Type type, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(type);
            return SerializerSupport.Run(() => Deserialize(stream, type), cancellationToken);
        }

        public Task<T?> DeserializeAsync<T>(Stream stream, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return SerializerSupport.Run(() => Deserialize<T>(stream), cancellationToken);
        }

        private void Write(Stream stream, object? value)
        {
            using var streamWriter = SerializerSupport.Writer(stream);
            using var jsonWriter = new JsonTextWriter(streamWriter);
            JsonSerializer.Create(_settings).Serialize(jsonWriter, value);
            jsonWriter.Flush();
        }

        // CR-L361: Newtonsoft has no truly-async serialize path; the write is synchronous and the flush async.
        private async Task WriteAsync(Stream stream, object? value, CancellationToken cancellationToken)
        {
            using var streamWriter = SerializerSupport.Writer(stream);
            using var jsonWriter = new JsonTextWriter(streamWriter);
            JsonSerializer.Create(_settings).Serialize(jsonWriter, value);
            await jsonWriter.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        private TResult Read<TResult>(Stream stream, Func<JsonSerializer, JsonTextReader, TResult> read)
        {
            using var streamReader = SerializerSupport.Reader(stream);
            // SH-M266: an empty stream is refused as the string and byte paths refuse it. Checked on characters, not by
            // reading a token: the serializer applies the caller's reader settings (date and float parsing, culture) only
            // when it starts reading, so a token read here would be parsed with Newtonsoft's defaults.
            var document = SerializerSupport.RequireDocument(streamReader, "JSON");
            using var jsonReader = new JsonTextReader(document);
            return read(JsonSerializer.Create(_readSettings), jsonReader);
        }
    }
}
