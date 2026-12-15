using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Birko.MessageQueue.Serialization;
using Birko.Serialization;
using FluentAssertions;
using Xunit;

namespace Birko.MessageQueue.Tests.Serialization
{
    /// <summary>
    /// SH-M273 (TASK-167): message bodies are strings, so the adapter's header is what the serializer's string overloads
    /// produce. With a binary serializer that is base64 text, which used to go out labelled as raw binary.
    /// </summary>
    public class Task167StringContentTypeTests
    {
        [Fact]
        public void The_header_is_the_string_content_type()
        {
            new JsonMessageSerializer(new Base64Binary()).ContentType.Should().Be("application/x-binary+base64");
        }

        [Fact]
        public void A_text_serializer_keeps_its_content_type()
        {
            new JsonMessageSerializer().ContentType.Should().Be("application/json");
        }

        private sealed class Base64Binary : ISerializer
        {
            public string ContentType => "application/x-binary";
            public string StringContentType => "application/x-binary+base64";
            public SerializationFormat Format => SerializationFormat.MessagePack;
            public string Serialize(object? value) => throw new NotSupportedException();
            public string Serialize<T>(T value) => throw new NotSupportedException();
            public object? Deserialize(string data, Type type) => throw new NotSupportedException();
            public T? Deserialize<T>(string data) => throw new NotSupportedException();
            public byte[] SerializeToBytes(object? value) => throw new NotSupportedException();
            public byte[] SerializeToBytes<T>(T value) => throw new NotSupportedException();
            public object? DeserializeFromBytes(byte[] data, Type type) => throw new NotSupportedException();
            public T? DeserializeFromBytes<T>(byte[] data) => throw new NotSupportedException();
            public void Serialize(Stream stream, object? value) => throw new NotSupportedException();
            public void Serialize<T>(Stream stream, T value) => throw new NotSupportedException();
            public object? Deserialize(Stream stream, Type type) => throw new NotSupportedException();
            public T? Deserialize<T>(Stream stream) => throw new NotSupportedException();
            public Task SerializeAsync(Stream stream, object? value, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task SerializeAsync<T>(Stream stream, T value, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<object?> DeserializeAsync(Stream stream, Type type, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<T?> DeserializeAsync<T>(Stream stream, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        }
    }
}
