using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MessagePack;
using MessagePack.Resolvers;

namespace Birko.Serialization.MessagePack
{
    /// <summary>
    /// MessagePack binary serializer. Provides compact binary serialization for high-performance scenarios.
    /// </summary>
    /// <remarks>
    /// Requires NuGet package: MessagePack.
    /// Default: ContractlessStandardResolver (no [MessagePackObject] attributes needed) with the untrusted-data profile
    /// (SH-M262): this is the queue and job payload codec, fed bytes another process produced, so the default carries
    /// MessagePack's object-graph depth limit and hash-collision-resistant comparers. Where MessagePack has no such
    /// comparer — a dictionary or set keyed by the caller's own type, which <see cref="MessagePackSecurity.UntrustedData"/>
    /// refuses with <see cref="TypeAccessException"/> — the type's default comparer is used, so those payloads read as they
    /// did (TASK-167's merge gate). The profile limits nesting to 500 levels (it was unlimited before TASK-167), so a
    /// deeper payload — one enqueued before the upgrade included — is refused; pass options with a larger
    /// <c>MaximumObjectGraphDepth</c> for one. A custom-key collection has <b>no hash-flood protection</b>: a payload can collide
    /// its keys through the key type's own <c>GetHashCode</c>. Pass options with
    /// <see cref="MessagePackSecurity.UntrustedData"/> to refuse those key types instead. Options passed to the constructor replace the default whole — resolver and security
    /// alike — so add <c>WithSecurity</c> to them when the input is not trusted.
    /// </remarks>
    public class MessagePackBinarySerializer : ISerializer
    {
        private readonly MessagePackSerializerOptions _options;

        public MessagePackBinarySerializer(MessagePackSerializerOptions? options = null)
        {
            _options = options ?? MessagePackSerializerOptions.Standard
                .WithResolver(ContractlessStandardResolver.Instance)
                .WithSecurity(UntrustedKeysAllowed.Instance);
        }

        public string ContentType => "application/x-msgpack";

        /// <summary>SH-M273: the string overloads return base64 text, not raw MessagePack.</summary>
        public string StringContentType => "application/x-msgpack+base64";

        public SerializationFormat Format => SerializationFormat.MessagePack;

        // SH-M268: a null graph is the nil byte (C0), read back as null.
        public string Serialize(object? value) => Convert.ToBase64String(SerializeToBytes(value));

        public string Serialize<T>(T value) => Convert.ToBase64String(SerializeToBytes(value));

        public object? Deserialize(string data, Type type)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(type);
            return MessagePackSerializer.Deserialize(type, Convert.FromBase64String(data), _options);
        }

        public T? Deserialize<T>(string data)
        {
            ArgumentNullException.ThrowIfNull(data);
            return MessagePackSerializer.Deserialize<T>(Convert.FromBase64String(data), _options);
        }

        public byte[] SerializeToBytes(object? value) => MessagePackSerializer.Serialize(TypeOf(value), value, _options);

        public byte[] SerializeToBytes<T>(T value) => MessagePackSerializer.Serialize(TypeOf(value), value, _options);

        public object? DeserializeFromBytes(byte[] data, Type type)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(type);
            return MessagePackSerializer.Deserialize(type, data, _options);
        }

        public T? DeserializeFromBytes<T>(byte[] data)
        {
            ArgumentNullException.ThrowIfNull(data);
            return MessagePackSerializer.Deserialize<T>(data, _options);
        }

        // CR-L358: MessagePackSerializer has native (Type, Stream, options) overloads, so we serialize/
        // deserialize straight against the stream — no intermediate byte[]/MemoryStream copy of the payload.
        public void Serialize(Stream stream, object? value)
        {
            ArgumentNullException.ThrowIfNull(stream);
            MessagePackSerializer.Serialize(TypeOf(value), stream, value, _options);
        }

        public void Serialize<T>(Stream stream, T value)
        {
            ArgumentNullException.ThrowIfNull(stream);
            MessagePackSerializer.Serialize(TypeOf(value), stream, value, _options);
        }

        public object? Deserialize(Stream stream, Type type)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(type);
            return MessagePackSerializer.Deserialize(type, stream, _options);
        }

        public T? Deserialize<T>(Stream stream)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return MessagePackSerializer.Deserialize<T>(stream, _options);
        }

        // CR-L359: the native async stream overloads take the CancellationToken, so it flows through the
        // actual serialize/deserialize work. SH-M269: a cancelled token and a failure arrive in the returned Task.
        public Task SerializeAsync(Stream stream, object? value, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return SerializerSupport.Start(
                () => MessagePackSerializer.SerializeAsync(TypeOf(value), stream, value, _options, cancellationToken), cancellationToken);
        }

        public Task SerializeAsync<T>(Stream stream, T value, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return SerializerSupport.Start(
                () => MessagePackSerializer.SerializeAsync(TypeOf(value), stream, value, _options, cancellationToken), cancellationToken);
        }

        public Task<object?> DeserializeAsync(Stream stream, Type type, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(type);
            return SerializerSupport.Start(
                () => MessagePackSerializer.DeserializeAsync(type, stream, _options, cancellationToken).AsTask(), cancellationToken);
        }

        public Task<T?> DeserializeAsync<T>(Stream stream, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return SerializerSupport.Start(
                async () => (T?)await MessagePackSerializer.DeserializeAsync<T>(stream, _options, cancellationToken).ConfigureAwait(false),
                cancellationToken);
        }

        private static Type TypeOf(object? value) => value?.GetType() ?? typeof(object);

        /// <summary>
        /// SH-M265 (the user's decision, after TASK-167's merge gate): the generic overloads write as <c>T</c>, as they
        /// always did, so a base-typed reference limits what is written.
        /// </summary>
        private static Type TypeOf<T>(T value) => typeof(T);

        /// <summary>
        /// <see cref="MessagePackSecurity.UntrustedData"/>, except that a hash-collection key type MessagePack has no
        /// collision-resistant comparer for gets its default comparer instead of a <see cref="TypeAccessException"/>.
        /// </summary>
        private sealed class UntrustedKeysAllowed : MessagePackSecurity
        {
            public static readonly UntrustedKeysAllowed Instance = new(UntrustedData);

            private UntrustedKeysAllowed(MessagePackSecurity copyFrom) : base(copyFrom) { }

            protected override MessagePackSecurity Clone() => new UntrustedKeysAllowed(this);

            // MessagePack asks for a comparer for every collection it creates; the answer is computed once per key type,
            // so a payload of many custom-key dictionaries does not throw and catch once per dictionary.
            protected override System.Collections.Generic.IEqualityComparer<T> GetHashCollisionResistantEqualityComparer<T>() =>
                Comparers<T>.Value ??= Resolve<T>();

            private System.Collections.Generic.IEqualityComparer<T> Resolve<T>()
            {
                try
                {
                    return base.GetHashCollisionResistantEqualityComparer<T>();
                }
                catch (TypeAccessException)
                {
                    return System.Collections.Generic.EqualityComparer<T>.Default;
                }
            }

            private static class Comparers<T>
            {
                public static System.Collections.Generic.IEqualityComparer<T>? Value;
            }
        }
    }
}
