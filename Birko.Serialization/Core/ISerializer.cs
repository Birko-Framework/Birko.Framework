using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Serialization
{
    /// <summary>
    /// Unified serialization interface for the Birko Framework.
    /// Supports string, byte array, and stream serialization with typed and untyped overloads.
    /// </summary>
    /// <remarks>
    /// The contract every implementation keeps (TASK-167, the user's decisions):
    /// <list type="bullet">
    /// <item>A null graph is written in the format's null form and reads back as null (JSON <c>null</c>, YAML
    /// <c>--- </c>, MessagePack nil, XML <c>xsi:nil</c>). Protobuf has no null form — its zero bytes read back as an
    /// empty object — so it refuses one with <see cref="ArgumentNullException"/>.</item>
    /// <item><c>Serialize&lt;T&gt;</c> writes as <c>T</c> in System.Text.Json, MessagePack, Protobuf and XML, so a base-typed
    /// reference limits what is written (a derived object's extra members are not); Newtonsoft and YAML write the
    /// object's runtime type, because their libraries do (SH-M265, the user's decision).</item>
    /// <item>Text formats write UTF-8 with no byte-order mark, skip one on reading, and refuse bytes that are not
    /// UTF-8. An empty or whitespace text payload is refused (Protobuf excepted: empty bytes are a valid message).</item>
    /// <item>An async member throws a null argument at the call; a cancelled token and every failure of the work arrive
    /// in the returned Task. Where the library has no async API (XML, YAML, Protobuf, Newtonsoft's reads) the work runs
    /// synchronously on the caller's thread and the Task is already complete when it returns, so reading a slow stream
    /// blocks the caller; a UI thread should offload it (<c>Task.Run</c>).</item>
    /// </list>
    /// </remarks>
    public interface ISerializer
    {
        /// <summary>
        /// The content type this serializer produces (e.g., "application/json", "application/x-msgpack", "application/x-protobuf").
        /// </summary>
        string ContentType { get; }

        /// <summary>
        /// The content type of what the <b>string</b> overloads produce. The same as <see cref="ContentType"/> for a text
        /// format; a binary format's string overloads return base64 text, and answer its own type with <c>+base64</c>
        /// (SH-M273: sending that text labelled as raw binary misled any receiver decoding by content type).
        /// </summary>
        string StringContentType => ContentType;

        /// <summary>
        /// The serialization format identifier.
        /// </summary>
        SerializationFormat Format { get; }

        /// <summary>
        /// Serializes the value to a string.
        /// </summary>
        string Serialize(object? value);

        /// <summary>
        /// Serializes the typed value to a string.
        /// </summary>
        string Serialize<T>(T value);

        /// <summary>
        /// Deserializes the string to an object of the specified type.
        /// </summary>
        object? Deserialize(string data, Type type);

        /// <summary>
        /// Deserializes the string to a typed object.
        /// </summary>
        T? Deserialize<T>(string data);

        /// <summary>
        /// Serializes the value to a byte array.
        /// </summary>
        byte[] SerializeToBytes(object? value);

        /// <summary>
        /// Serializes the typed value to a byte array.
        /// </summary>
        byte[] SerializeToBytes<T>(T value);

        /// <summary>
        /// Deserializes the byte array to an object of the specified type.
        /// </summary>
        object? DeserializeFromBytes(byte[] data, Type type);

        /// <summary>
        /// Deserializes the byte array to a typed object.
        /// </summary>
        T? DeserializeFromBytes<T>(byte[] data);

        /// <summary>
        /// Serializes the value to a stream.
        /// </summary>
        void Serialize(Stream stream, object? value);

        /// <summary>
        /// Serializes the typed value to a stream.
        /// </summary>
        void Serialize<T>(Stream stream, T value);

        /// <summary>
        /// Deserializes the stream to an object of the specified type.
        /// </summary>
        object? Deserialize(Stream stream, Type type);

        /// <summary>
        /// Deserializes the stream to a typed object.
        /// </summary>
        T? Deserialize<T>(Stream stream);

        /// <summary>
        /// Serializes the value to a stream asynchronously.
        /// </summary>
        Task SerializeAsync(Stream stream, object? value, CancellationToken cancellationToken = default);

        /// <summary>
        /// Serializes the typed value to a stream asynchronously.
        /// </summary>
        Task SerializeAsync<T>(Stream stream, T value, CancellationToken cancellationToken = default);

        /// <summary>
        /// Deserializes the stream to an object of the specified type asynchronously.
        /// </summary>
        Task<object?> DeserializeAsync(Stream stream, Type type, CancellationToken cancellationToken = default);

        /// <summary>
        /// Deserializes the stream to a typed object asynchronously.
        /// </summary>
        Task<T?> DeserializeAsync<T>(Stream stream, CancellationToken cancellationToken = default);
    }
}
