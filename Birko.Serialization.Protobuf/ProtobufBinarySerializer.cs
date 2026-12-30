using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ProtoBuf;
using ProtoBuf.Meta;

namespace Birko.Serialization.Protobuf
{
    /// <summary>
    /// Protocol Buffers binary serializer using protobuf-net.
    /// </summary>
    /// <remarks>
    /// Requires NuGet package: protobuf-net.
    /// Types must be annotated with [ProtoContract] / [ProtoMember] attributes.
    /// </remarks>
    public class ProtobufBinarySerializer : ISerializer
    {
        private readonly TypeModel _model;

        /// <summary>
        /// TASK-191, SH-L247: the type model to serialize with, so a consumer can register a type without changing protobuf-net's
        /// process-wide default model, which every other user shares. <see cref="RuntimeTypeModel.Default"/> unless given.
        /// </summary>
        public ProtobufBinarySerializer(TypeModel? model = null)
        {
            _model = model ?? RuntimeTypeModel.Default;
        }

        public string ContentType => "application/x-protobuf";

        /// <summary>SH-M273: the string overloads return base64 text, not raw protobuf.</summary>
        public string StringContentType => "application/x-protobuf+base64";

        public SerializationFormat Format => SerializationFormat.Protobuf;

        // SH-M268: protobuf has no null form — zero bytes read back as an empty object — so a null graph is refused.
        // SH-M272: the untyped writes go by the object's own type (Serializer.NonGeneric), never by System.Object. The
        // generic writes stay protobuf-net's Serialize<T>, which already writes a [ProtoInclude] subtype whole (SH-M265)
        // and keeps a collection T a collection.
        public string Serialize(object? value) => Convert.ToBase64String(SerializeToBytes(value));

        public string Serialize<T>(T value) => Convert.ToBase64String(SerializeToBytes(value));

        public object? Deserialize(string data, Type type)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(type);
            return DeserializeFromBytes(Convert.FromBase64String(data), type);
        }

        public T? Deserialize<T>(string data)
        {
            ArgumentNullException.ThrowIfNull(data);
            return DeserializeFromBytes<T>(Convert.FromBase64String(data));
        }

        public byte[] SerializeToBytes(object? value)
        {
            using var stream = new MemoryStream();
            Serialize(stream, value);
            return stream.ToArray();
        }

        public byte[] SerializeToBytes<T>(T value)
        {
            using var stream = new MemoryStream();
            Serialize(stream, value);
            return stream.ToArray();
        }

        // SH-M266: empty bytes are a valid protobuf message (every field default), so they read as a default object.
        public object? DeserializeFromBytes(byte[] data, Type type)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(type);
            using var stream = new MemoryStream(data);
            return _model.Deserialize(type, stream);
        }

        public T? DeserializeFromBytes<T>(byte[] data)
        {
            ArgumentNullException.ThrowIfNull(data);
            using var stream = new MemoryStream(data);
            return _model.Deserialize<T>(stream);
        }

        public void Serialize(Stream stream, object? value)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(value);
            _model.Serialize(stream, value);
        }

        public void Serialize<T>(Stream stream, T value)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(value);
            _model.Serialize<T>(stream, value);
        }

        public object? Deserialize(Stream stream, Type type)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(type);
            return _model.Deserialize(type, stream);
        }

        public T? Deserialize<T>(Stream stream)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return _model.Deserialize<T>(stream);
        }

        // CR-M245 / CR-L363: protobuf-net has no async API, so these run synchronously, without Task.Run. SH-M269: a
        // null argument (the graph included) is thrown at the call; a cancelled token and a failure arrive in the Task.
        public Task SerializeAsync(Stream stream, object? value, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(value);
            return SerializerSupport.Run(() => Serialize(stream, value), cancellationToken);
        }

        public Task SerializeAsync<T>(Stream stream, T value, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(value);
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
