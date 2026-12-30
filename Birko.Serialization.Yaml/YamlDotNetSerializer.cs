using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Birko.Serialization.Yaml
{
    /// <summary>
    /// YAML serializer using YamlDotNet. Produces human-readable text suitable for
    /// configuration files, CI manifests, and document interchange.
    /// </summary>
    /// <remarks>
    /// Requires NuGet package: YamlDotNet.
    /// Default: camelCase naming, default scalar style, and a <b>lenient</b> reader: a key with no matching member is ignored
    /// (<c>IgnoreUnmatchedProperties</c>), so a misspelled key leaves its member at its default and the load still succeeds.
    /// For a strict reader of configuration, pass a deserializer built without it. Pass a custom
    /// <see cref="YamlDotNet.Serialization.ISerializer"/> / <see cref="YamlDotNet.Serialization.IDeserializer"/> via the
    /// constructor to override either (TASK-191: SH-L248 documented the leniency, SH-L249 named the YamlDotNet interfaces the
    /// crefs meant).
    /// </remarks>
    public class YamlDotNetSerializer : Birko.Serialization.ISerializer
    {
        private readonly YamlDotNet.Serialization.ISerializer _yamlSerializer;
        private readonly YamlDotNet.Serialization.IDeserializer _yamlDeserializer;

        public YamlDotNetSerializer(
            YamlDotNet.Serialization.ISerializer? serializer = null,
            YamlDotNet.Serialization.IDeserializer? deserializer = null)
        {
            _yamlSerializer = serializer ?? new SerializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .Build();
            _yamlDeserializer = deserializer ?? new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();
        }

        public string ContentType => "application/yaml";

        public SerializationFormat Format => SerializationFormat.Yaml;

        public string Serialize(object? value) => _yamlSerializer.Serialize(value, value?.GetType() ?? typeof(object));

        // SH-M265: YAML writes the object's own type; SH-M268: a null graph is the empty document "--- ", read back as null.
        public string Serialize<T>(T value) => _yamlSerializer.Serialize(value, value?.GetType() ?? typeof(T));

        public object? Deserialize(string data, Type type)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(type);
            return _yamlDeserializer.Deserialize(SerializerSupport.RequireDocument(data, "YAML"), type);
        }

        public T? Deserialize<T>(string data)
        {
            ArgumentNullException.ThrowIfNull(data);
            return _yamlDeserializer.Deserialize<T>(SerializerSupport.RequireDocument(data, "YAML"));
        }

        public byte[] SerializeToBytes(object? value) => SerializerSupport.Utf8.GetBytes(Serialize(value));

        public byte[] SerializeToBytes<T>(T value) => SerializerSupport.Utf8.GetBytes(Serialize(value));

        // SH-M264/M267: the byte path skips a byte-order mark and refuses bytes that are not UTF-8.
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

        // SH-M264: stream writes carry no byte-order mark, so a stream capture reads back through the byte path.
        public void Serialize(Stream stream, object? value)
        {
            ArgumentNullException.ThrowIfNull(stream);
            using var writer = SerializerSupport.Writer(stream);
            _yamlSerializer.Serialize(writer, value, value?.GetType() ?? typeof(object));
            writer.Flush();
        }

        public void Serialize<T>(Stream stream, T value)
        {
            ArgumentNullException.ThrowIfNull(stream);
            using var writer = SerializerSupport.Writer(stream);
            _yamlSerializer.Serialize(writer, value, value?.GetType() ?? typeof(T));
            writer.Flush();
        }

        // SH-M266: the stream is read as text first, so an empty one is refused like an empty string.
        public object? Deserialize(Stream stream, Type type)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(type);
            using var reader = SerializerSupport.Reader(stream);
            return Deserialize(reader.ReadToEnd(), type);
        }

        public T? Deserialize<T>(Stream stream)
        {
            ArgumentNullException.ThrowIfNull(stream);
            using var reader = SerializerSupport.Reader(stream);
            return Deserialize<T>(reader.ReadToEnd());
        }

        // CR-L365: YamlDotNet has no async API, so these run synchronously. SH-M269: a cancelled token and a failure
        // arrive in the returned Task; a null argument is thrown at the call.
        public Task SerializeAsync(Stream stream, object? value, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return SerializerSupport.Run(() => Serialize(stream, value), cancellationToken);
        }

        public Task SerializeAsync<T>(Stream stream, T value, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return SerializerSupport.Run(() => Serialize(stream, value), cancellationToken);
        }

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
    }
}
