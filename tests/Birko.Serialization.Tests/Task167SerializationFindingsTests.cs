using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Serialization;
using Birko.Serialization;
using Birko.Serialization.Json;
using Birko.Serialization.MessagePack;
using Birko.Serialization.Newtonsoft;
using Birko.Serialization.Protobuf;
using Birko.Serialization.Xml;
using Birko.Serialization.Yaml;
using FluentAssertions;
using MessagePack;
using ProtoBuf;
using Xunit;

namespace Birko.Serialization.Tests
{
    [XmlInclude(typeof(T167Derived))]
    public class T167Base
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
    }

    public class T167Derived : T167Base
    {
        public int Extra { get; set; }
    }

    [JsonPolymorphic]
    [JsonDerivedType(typeof(T167PolyDerived), "derived")]
    public class T167PolyBase
    {
        public string? Name { get; set; }
    }

    public class T167PolyDerived : T167PolyBase
    {
        public int Extra { get; set; }
    }

    public sealed record T167Key(string Code, int Part);

    public class T167WithList
    {
        public System.Collections.Generic.List<int> Items { get; set; } = new();
    }

    [JsonConverter(typeof(T167ShapeConverter))]
    public abstract class T167Shape
    {
        public string? Name { get; set; }
    }

    public sealed class T167Circle : T167Shape
    {
        public int Radius { get; set; }
    }

    /// <summary>A converter that owns the base's polymorphism with its own "kind" discriminator.</summary>
    public sealed class T167ShapeConverter : JsonConverter<T167Shape>
    {
        public override T167Shape? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var doc = JsonDocument.ParseValue(ref reader);
            return doc.RootElement.GetProperty("kind").GetString() == "circle"
                ? new T167Circle { Radius = doc.RootElement.GetProperty("radius").GetInt32() }
                : null;
        }

        public override void Write(Utf8JsonWriter writer, T167Shape value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteString("kind", "circle");
            writer.WriteNumber("radius", ((T167Circle)value).Radius);
            writer.WriteEndObject();
        }
    }

    /// <summary>A stream that hands out at most <c>chunk</c> bytes per read, as a network or pipe stream does.</summary>
    public sealed class T167TrickleStream(byte[] data, int chunk) : Stream
    {
        private int _position;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _position; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = Math.Min(Math.Min(count, chunk), data.Length - _position);
            Array.Copy(data, _position, buffer, offset, n);
            _position += n;
            return n;
        }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>A resolver that, like a source-generated context registering only the base, cannot describe the subtype.</summary>
    public sealed class T167BaseOnlyResolver : System.Text.Json.Serialization.Metadata.IJsonTypeInfoResolver
    {
        private readonly System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver _inner = new();

        public System.Text.Json.Serialization.Metadata.JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options) =>
            type == typeof(T167Derived) ? null : _inner.GetTypeInfo(type, options);
    }

    [ProtoContract]
    public class T167Proto
    {
        [ProtoMember(1)] public string? Name { get; set; }
    }

    /// <summary>TASK-167: the medium <c>serialization</c> findings, each test naming the finding and its mechanism.</summary>
    public class Task167SerializationFindingsTests
    {
        private static readonly ISerializer[] All =
        {
            new SystemJsonSerializer(), new NewtonsoftJsonSerializer(), new SystemXmlSerializer(),
            new YamlDotNetSerializer(), new MessagePackBinarySerializer(), new ProtobufBinarySerializer()
        };

        private static readonly byte[] Bom = { 0xEF, 0xBB, 0xBF };

        // ── SH-M261 (narrower) ──

        /// <summary>SH-M261: caller-supplied reader settings are used as given, and .NET's own defaults already prohibit
        /// a DTD with no resolver, so <c>new XmlReaderSettings()</c> does not reopen it. A contract pin.</summary>
        [Fact]
        public void Default_caller_reader_settings_still_refuse_a_DTD()
        {
            var s = new SystemXmlSerializer(new XmlWriterSettings { Indent = true }, new XmlReaderSettings());
            const string xml = "<?xml version=\"1.0\"?><!DOCTYPE T167Base [<!ENTITY a \"x\">]><T167Base><Name>&a;</Name></T167Base>";

            var act = () => s.Deserialize<T167Base>(xml);

            act.Should().Throw<InvalidOperationException>().WithInnerException<XmlException>();
        }

        // ── SH-M262 ──

        /// <summary>SH-M262: the default MessagePack options carry the untrusted-data profile (hash-collision and depth
        /// protection), because this is the codec for payloads another process produced.</summary>
        [Fact]
        public void MessagePack_defaults_to_the_untrusted_data_profile()
        {
            var options = (MessagePackSerializerOptions)typeof(MessagePackBinarySerializer)
                .GetField("_options", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .GetValue(new MessagePackBinarySerializer())!;

            options.Security.HashCollisionResistant.Should().BeTrue();
            options.Security.MaximumObjectGraphDepth.Should().Be(MessagePackSecurity.UntrustedData.MaximumObjectGraphDepth);
        }

        // ── SH-M263 / SH-M264 / SH-M267 ──

        /// <summary>SH-M263/M264: a stream write started with a UTF-8 byte-order mark the byte read path parsed as U+FEFF.
        /// Now the stream write has none, and bytes captured from it read back through the byte path.</summary>
        [Theory]
        [InlineData("newtonsoft")]
        [InlineData("yaml")]
        public void A_stream_capture_has_no_BOM_and_reads_back_through_the_byte_path(string which)
        {
            ISerializer s = which == "yaml" ? new YamlDotNetSerializer() : new NewtonsoftJsonSerializer();
            using var stream = new MemoryStream();
            s.Serialize(stream, new T167Base { Name = "a" });
            var bytes = stream.ToArray();

            bytes.Take(3).Should().NotEqual(Bom);
            s.DeserializeFromBytes<T167Base>(bytes)!.Name.Should().Be("a");
        }

        /// <summary>SH-M263/M264: bytes a producer wrote with a byte-order mark read through the byte path of every text
        /// serializer.</summary>
        [Theory]
        [InlineData("newtonsoft")]
        [InlineData("yaml")]
        [InlineData("stj")]
        public void Bytes_with_a_BOM_read_through_the_byte_path(string which)
        {
            ISerializer s = which switch
            {
                "yaml" => new YamlDotNetSerializer(),
                "stj" => new SystemJsonSerializer(),
                _ => new NewtonsoftJsonSerializer()
            };
            var bytes = Bom.Concat(s.SerializeToBytes(new T167Base { Name = "a" })).ToArray();

            s.DeserializeFromBytes<T167Base>(bytes)!.Name.Should().Be("a");
        }

        /// <summary>SH-M267: invalid UTF-8 decoded to U+FFFD and deserialized "successfully" with a corrupted string.
        /// The byte path now refuses it.</summary>
        [Theory]
        [InlineData("newtonsoft")]
        [InlineData("yaml")]
        public void Invalid_UTF8_is_refused_not_replaced(string which)
        {
            ISerializer s = which == "yaml" ? new YamlDotNetSerializer() : new NewtonsoftJsonSerializer();
            var text = which == "yaml" ? "name: ab" : "{\"name\":\"ab\"}";
            var bytes = Encoding.UTF8.GetBytes(text).ToList();
            bytes.Insert(text.IndexOf('b'), 0xC3); // a lead byte with no continuation: invalid UTF-8

            var act = () => s.DeserializeFromBytes<T167Base>(bytes.ToArray());

            act.Should().Throw<DecoderFallbackException>();
        }

        // ── SH-M265 ──

        /// <summary>SH-M265 (the user's decision, after TASK-167's merge gate): System.Text.Json and MessagePack write a
        /// derived object passed as its base with the base's members only, so a base-typed reference limits what is
        /// written; Newtonsoft and YAML write the runtime type, as their libraries do. A pin of documented behaviour.</summary>
        [Theory]
        [InlineData("stj", 0)]
        [InlineData("msgpack", 0)]
        [InlineData("newtonsoft", 7)]
        [InlineData("yaml", 7)]
        public void A_derived_object_passed_as_its_base_is_written_as_documented(string which, int expectedExtra)
        {
            ISerializer s = which switch
            {
                "stj" => new SystemJsonSerializer(),
                "newtonsoft" => new NewtonsoftJsonSerializer(),
                "yaml" => new YamlDotNetSerializer(),
                _ => new MessagePackBinarySerializer()
            };
            T167Base value = new T167Derived { Name = "a", Extra = 7 };

            var bytes = s.SerializeToBytes(value);

            s.DeserializeFromBytes<T167Derived>(bytes)!.Extra.Should().Be(expectedExtra);
        }

        /// <summary>SH-M265: a declared type with System.Text.Json polymorphism keeps its discriminator — written only when
        /// serializing as that type — so it still reads back as the derived type.</summary>
        [Fact]
        public void A_polymorphic_base_keeps_its_discriminator()
        {
            var s = new SystemJsonSerializer();
            T167PolyBase value = new T167PolyDerived { Name = "a", Extra = 7 };

            var read = s.Deserialize<T167PolyBase>(s.Serialize(value));

            read.Should().BeOfType<T167PolyDerived>().Which.Extra.Should().Be(7);
        }

        /// <summary>SH-M265: XML writes as <c>T</c>, which writes a derived type <c>T</c> declares with [XmlInclude] whole
        /// (xsi:type), and it reads back as that type. A contract pin.</summary>
        [Fact]
        public void Xml_writes_a_declared_derived_type_whole()
        {
            var s = new SystemXmlSerializer();
            T167Base value = new T167Derived { Name = "a", Extra = 7 };

            s.Deserialize<T167Base>(s.Serialize(value)).Should().BeOfType<T167Derived>().Which.Extra.Should().Be(7);
        }

        // ── SH-M266 ──

        /// <summary>SH-M266: Newtonsoft and YAML answered an empty payload with null, indistinguishable from a written null
        /// or a truncated read. They refuse it now, as System.Text.Json and MessagePack do, on every read path.</summary>
        [Theory]
        [InlineData("newtonsoft", "")]
        [InlineData("newtonsoft", "  \n")]
        [InlineData("yaml", "")]
        [InlineData("yaml", "  \n")]
        public void An_empty_text_payload_is_refused(string which, string payload)
        {
            ISerializer s = which == "yaml" ? new YamlDotNetSerializer() : new NewtonsoftJsonSerializer();

            s.Invoking(x => x.Deserialize<T167Base>(payload)).Should().Throw<InvalidDataException>();
            s.Invoking(x => x.DeserializeFromBytes<T167Base>(Encoding.UTF8.GetBytes(payload))).Should().Throw<InvalidDataException>();
            s.Invoking(x => x.Deserialize<T167Base>(new MemoryStream(Encoding.UTF8.GetBytes(payload)))).Should().Throw<InvalidDataException>();
        }

        /// <summary>SH-M266: empty bytes are a valid protobuf message, so Protobuf reads them as a default object. A pin.</summary>
        [Fact]
        public void Protobuf_reads_empty_bytes_as_a_default_object()
        {
            new ProtobufBinarySerializer().DeserializeFromBytes<T167Proto>(Array.Empty<byte>()).Should().NotBeNull();
        }

        // ── SH-M268 ──

        /// <summary>SH-M268 (the user's decision): a null graph is written in the format's null form and reads back as
        /// null, through the generic and stream overloads too.</summary>
        [Theory]
        [InlineData("stj")]
        [InlineData("newtonsoft")]
        [InlineData("xml")]
        [InlineData("yaml")]
        [InlineData("msgpack")]
        public void A_null_graph_round_trips_as_null(string which)
        {
            ISerializer s = which switch
            {
                "stj" => new SystemJsonSerializer(),
                "newtonsoft" => new NewtonsoftJsonSerializer(),
                "xml" => new SystemXmlSerializer(),
                "yaml" => new YamlDotNetSerializer(),
                _ => new MessagePackBinarySerializer()
            };
            T167Base? none = null;

            s.Deserialize<T167Base>(s.Serialize(none)).Should().BeNull();
            s.DeserializeFromBytes<T167Base>(s.SerializeToBytes(none)).Should().BeNull();
            using var stream = new MemoryStream();
            s.Serialize(stream, none);
            stream.Position = 0;
            s.Deserialize<T167Base>(stream).Should().BeNull();
        }

        /// <summary>SH-M268: Protobuf has no null form (zero bytes read back as an object), so it keeps refusing one.</summary>
        [Fact]
        public void Protobuf_refuses_a_null_graph()
        {
            var s = new ProtobufBinarySerializer();
            T167Proto? none = null;

            s.Invoking(x => x.Serialize(none)).Should().Throw<ArgumentNullException>();
        }

        // ── SH-M269 ──

        /// <summary>Calls <paramref name="call"/> and returns what it threw at the call, or the Task it returned.</summary>
        private static (Exception? Thrown, Task? Task) AtCall(Func<Task> call)
        {
            try { return (null, call()); }
            catch (Exception e) { return (e, null); }
        }

        /// <summary>SH-M269: a null argument throws at the call in every serializer.</summary>
        [Fact]
        public void An_async_null_argument_throws_at_the_call()
        {
            foreach (var s in All)
            {
                AtCall(() => s.SerializeAsync(null!, new T167Proto())).Thrown.Should().BeOfType<ArgumentNullException>(s.GetType().Name);
                AtCall(() => s.DeserializeAsync<T167Proto>(null!)).Thrown.Should().BeOfType<ArgumentNullException>(s.GetType().Name);
            }
        }

        /// <summary>SH-M269: a cancelled token arrives in the returned Task in every serializer — XML, Protobuf, YAML and
        /// MessagePack's writes used to throw at the call, outside a caller's <c>try { await t; }</c>.</summary>
        [Fact]
        public void An_async_cancelled_token_arrives_in_the_task()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            foreach (var s in All)
            {
                var write = AtCall(() => s.SerializeAsync(new MemoryStream(), new T167Proto { Name = "a" }, cts.Token));
                var read = AtCall(() => s.DeserializeAsync<T167Proto>(new MemoryStream(), cts.Token));
                write.Thrown.Should().BeNull(s.GetType().Name);
                read.Thrown.Should().BeNull(s.GetType().Name);
                write.Task!.IsCanceled.Should().BeTrue(s.GetType().Name);
                read.Task!.IsCanceled.Should().BeTrue(s.GetType().Name);
            }
        }

        /// <summary>SH-M269: a payload that cannot be read faults the returned Task rather than throwing at the call.</summary>
        [Fact]
        public async Task An_async_read_failure_arrives_in_the_task()
        {
            foreach (var s in All.Where(x => x is not ProtobufBinarySerializer))
            {
                var read = AtCall(() => s.DeserializeAsync<T167Proto>(new MemoryStream(new byte[] { 0x01, 0x02, 0xFF })));
                read.Thrown.Should().BeNull(s.GetType().Name);
                Exception? failure = null;
                try { await read.Task!; } catch (Exception e) { failure = e; }
                failure.Should().NotBeNull(s.GetType().Name);
            }
        }

        // ── SH-M270 ──

        /// <summary>SH-M270: <c>WriteIndented</c> indented every overload except <c>Serialize&lt;T&gt;(stream)</c>, which
        /// alone read the separate writer options. Omitted writer options now follow the serializer options.</summary>
        [Fact]
        public void WriteIndented_governs_the_generic_stream_write()
        {
            var s = new SystemJsonSerializer(new JsonSerializerOptions { WriteIndented = true });
            using var stream = new MemoryStream();

            s.Serialize(stream, new T167Base { Name = "a" });

            Encoding.UTF8.GetString(stream.ToArray()).Should().Contain("\n");
        }

        /// <summary>SH-M270: writer options passed alone governed only <c>Serialize&lt;T&gt;(stream)</c>; they now govern
        /// every write.</summary>
        [Fact]
        public void Writer_options_govern_every_write()
        {
            var s = new SystemJsonSerializer(null, new JsonWriterOptions { Indented = true });
            var value = new T167Base { Name = "a" };

            s.Serialize(value).Should().Contain("\n");
            s.Serialize((object)value).Should().Contain("\n");
            Encoding.UTF8.GetString(s.SerializeToBytes(value)).Should().Contain("\n");
        }

        // ── SH-M271 ──

        /// <summary>SH-M271: Newtonsoft's default dropped null-valued properties while System.Text.Json wrote them; both
        /// write them now, so the two Format.Json serializers produce the same shape.</summary>
        [Fact]
        public void The_two_JSON_serializers_write_nulls_alike()
        {
            var value = new T167Base { Name = "a", Description = null };

            new NewtonsoftJsonSerializer().Serialize(value).Should().Contain("\"description\":null");
            new SystemJsonSerializer().Serialize(value).Should().Contain("\"description\":null");
        }

        // ── SH-M272 ──

        /// <summary>SH-M272: Protobuf's untyped writes named no type (binding T to System.Object); they go by the object's
        /// own type now, as every other serializer's untyped write does, and read back by the caller's Type.</summary>
        [Fact]
        public void Protobuf_untyped_write_round_trips_by_the_runtime_type()
        {
            var s = new ProtobufBinarySerializer();
            object value = new T167Proto { Name = "a" };

            var bytes = s.SerializeToBytes(value);

            ((T167Proto)s.DeserializeFromBytes(bytes, typeof(T167Proto))!).Name.Should().Be("a");
        }

        // ── SH-M273 ──

        /// <summary>SH-M273: the string overloads of the binary serializers return base64, and say so; a text format's
        /// string content type is its content type.</summary>
        [Fact]
        public void The_string_content_type_says_base64_for_binary_formats()
        {
            ((ISerializer)new MessagePackBinarySerializer()).StringContentType.Should().Be("application/x-msgpack+base64");
            ((ISerializer)new ProtobufBinarySerializer()).StringContentType.Should().Be("application/x-protobuf+base64");
            ((ISerializer)new SystemJsonSerializer()).StringContentType.Should().Be("application/json");
            ((ISerializer)new SystemXmlSerializer()).StringContentType.Should().Be("application/xml");
            ((ISerializer)new YamlDotNetSerializer()).StringContentType.Should().Be("application/yaml");
        }

        // ── SH-M274 ──

        /// <summary>SH-M274: Newtonsoft's DeserializeAsync moved the read to a pool thread through Task.Run. It now reads on
        /// the caller's thread, as the other sync-wrapped serializers do, so the Task is complete when it returns.</summary>
        [Fact]
        public void Newtonsoft_DeserializeAsync_reads_on_the_callers_thread()
        {
            var s = new NewtonsoftJsonSerializer();
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("{\"name\":\"a\"}"));

            var task = s.DeserializeAsync<T167Base>(stream);

            task.IsCompletedSuccessfully.Should().BeTrue();
            task.Result!.Name.Should().Be("a");
        }

        // ── TASK-167's merge gate ──

        /// <summary>The untrusted-data profile refuses a dictionary keyed by a type MessagePack has no hardened comparer
        /// for; the default falls back to the key's own comparer, so such payloads still read.</summary>
        [Fact]
        public void MessagePack_reads_a_dictionary_keyed_by_a_custom_type()
        {
            var s = new MessagePackBinarySerializer();
            var value = new System.Collections.Generic.Dictionary<T167Key, int> { [new T167Key("a", 1)] = 7 };

            var read = s.DeserializeFromBytes<System.Collections.Generic.Dictionary<T167Key, int>>(s.SerializeToBytes(value));

            read![new T167Key("a", 1)].Should().Be(7);
        }

        /// <summary>The strict decoder is for reading only: a string holding a lone surrogate is written as it was.
        /// (YamlDotNet's own emitter refuses an orphaned surrogate, before and after this change, so YAML is not here.)</summary>
        [Fact]
        public void A_lone_surrogate_is_still_written()
        {
            ISerializer s = new NewtonsoftJsonSerializer();
            var value = new T167Base { Name = "abc\uD83D" };

            s.Invoking(x => x.SerializeToBytes(value)).Should().NotThrow();
            s.Invoking(x => x.Serialize(new MemoryStream(), value)).Should().NotThrow();
        }

        /// <summary>XML's untyped overloads refuse a null graph: the element is named for the type, and a null has none.
        /// The generic overloads write it (see A_null_graph_round_trips_as_null).</summary>
        [Fact]
        public void Xml_refuses_an_untyped_null()
        {
            var s = new SystemXmlSerializer();

            s.Invoking(x => x.Serialize((object?)null)).Should().Throw<ArgumentNullException>();
            s.Invoking(x => x.SerializeToBytes((object?)null)).Should().Throw<ArgumentNullException>();
            s.Invoking(x => x.Serialize(new MemoryStream(), (object?)null)).Should().Throw<ArgumentNullException>();
        }

        /// <summary>The empty-stream check peeks, so the caller's reader settings still govern the first token.</summary>
        [Fact]
        public void Newtonsoft_stream_reads_apply_the_callers_date_handling()
        {
            var s = new NewtonsoftJsonSerializer(new global::Newtonsoft.Json.JsonSerializerSettings
            {
                DateParseHandling = global::Newtonsoft.Json.DateParseHandling.None
            });
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("  \"2020-01-01T00:00:00+02:00\""));

            s.Deserialize<string>(stream).Should().Be("2020-01-01T00:00:00+02:00");
        }

        /// <summary>A resolver that cannot describe the runtime type (a source-generated context registering only the
        /// base) gets the object written as <c>T</c>, as before, rather than a NotSupportedException.</summary>
        [Fact]
        public void A_subtype_the_resolver_cannot_describe_is_written_as_T()
        {
            var s = new SystemJsonSerializer(new JsonSerializerOptions { TypeInfoResolver = new T167BaseOnlyResolver() });
            T167Base value = new T167Derived { Name = "a", Extra = 7 };

            var json = s.Serialize(value);

            json.Should().Contain("\"Name\":\"a\"").And.NotContain("Extra");
        }

        /// <summary>SH-M270 on the async path, which streams again: the writer options govern it too.</summary>
        [Fact]
        public async Task Writer_options_govern_the_async_write()
        {
            var s = new SystemJsonSerializer(null, new JsonWriterOptions { Indented = true });
            using var stream = new MemoryStream();

            await s.SerializeAsync(stream, new T167Base { Name = "a" });

            Encoding.UTF8.GetString(stream.ToArray()).Should().Contain("\n");
        }

        // ── TASK-167's merge gate, second pass ──

        /// <summary>A converter that owns <c>T</c>'s polymorphism keeps the write: the object is not written by its
        /// runtime type's reflection contract, which would lose the converter's discriminator.</summary>
        [Fact]
        public void A_converter_on_the_base_keeps_the_write()
        {
            var s = new SystemJsonSerializer();
            T167Shape value = new T167Circle { Radius = 3 };

            var json = s.Serialize(value);

            json.Should().Contain("\"kind\":\"circle\"");
            s.Deserialize<T167Shape>(json).Should().BeOfType<T167Circle>().Which.Radius.Should().Be(3);
        }

        /// <summary>A LINQ iterator passed as <c>IEnumerable&lt;X&gt;</c> is written as a collection, not as the iterator
        /// type's members.</summary>
        [Theory]
        [InlineData("stj")]
        [InlineData("msgpack")]
        public void A_lazy_sequence_passed_as_IEnumerable_is_written_as_a_collection(string which)
        {
            ISerializer s = which == "stj" ? new SystemJsonSerializer() : new MessagePackBinarySerializer();
            var source = new System.Collections.Generic.List<int> { 1, 2, 3 };
            System.Collections.Generic.IEnumerable<int> lazy = source.Where(x => x > 1);

            var read = s.DeserializeFromBytes<int[]>(s.SerializeToBytes(lazy));

            read.Should().Equal(2, 3);
        }

        private sealed class T167Hidden : T167Base
        {
            public int Secret { get; set; }
        }

        /// <summary>A non-public runtime type is written as <c>T</c>, as before, rather than failing in the resolver.</summary>
        [Fact]
        public void A_non_public_subtype_is_written_as_T()
        {
            var s = new MessagePackBinarySerializer();
            T167Base value = new T167Hidden { Name = "a", Secret = 1 };

            s.DeserializeFromBytes<T167Base>(s.SerializeToBytes(value))!.Name.Should().Be("a");
        }

        /// <summary>Writer options given only to indent keep the caller's encoder and depth.</summary>
        [Fact]
        public void Writer_options_keep_the_callers_encoder_and_depth()
        {
            var s = new SystemJsonSerializer(
                new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, MaxDepth = 256 },
                new JsonWriterOptions { Indented = true });
            var json = s.Serialize(new T167Base { Name = "é<" });

            json.Should().Contain("é<").And.Contain("\n");
            object deep = 1;
            for (var i = 0; i < 100; i++) deep = new[] { deep };
            s.Invoking(x => x.Serialize(deep)).Should().NotThrow();
        }

        /// <summary>The empty-stream check reads rather than peeks, so a stream that hands out whitespace first and the
        /// document in a later short read is not refused as empty.</summary>
        [Fact]
        public void A_trickling_stream_is_not_mistaken_for_an_empty_one()
        {
            var s = new NewtonsoftJsonSerializer();
            var bytes = Encoding.UTF8.GetBytes("\n  {\"name\":\"a\"}");

            s.Deserialize<T167Base>(new T167TrickleStream(bytes, 3))!.Name.Should().Be("a");
        }

        // ── TASK-167's merge gate, third pass ──

        /// <summary>Indentation is the writer options' to decide when they are given, in both directions (SH-M270).</summary>
        [Fact]
        public void Writer_options_decide_indentation_both_ways()
        {
            var off = new SystemJsonSerializer(new JsonSerializerOptions { WriteIndented = true }, new JsonWriterOptions { Indented = false });
            var on = new SystemJsonSerializer(new JsonSerializerOptions { WriteIndented = false }, new JsonWriterOptions { Indented = true });
            using var stream = new MemoryStream();

            off.Serialize(stream, new T167Base { Name = "a" });

            Encoding.UTF8.GetString(stream.ToArray()).Should().NotContain("\n");
            off.Serialize(new T167Base { Name = "a" }).Should().NotContain("\n");
            on.Serialize(new T167Base { Name = "a" }).Should().Contain("\n");
        }

        /// <summary>A converter added to the caller's options after construction reaches the writes as well as the reads.</summary>
        [Fact]
        public void Options_finished_after_construction_reach_the_writes()
        {
            var options = new JsonSerializerOptions();
            var s = new SystemJsonSerializer(options, new JsonWriterOptions { Indented = true });
            options.Converters.Add(new JsonStringEnumConverter());

            s.Serialize(new { Day = DayOfWeek.Monday }).Should().Contain("Monday");
        }

        /// <summary>A stream starting with a UTF-8 BOM is still decoded strictly: invalid bytes after it are refused.</summary>
        [Theory]
        [InlineData("newtonsoft")]
        [InlineData("yaml")]
        public void A_BOM_does_not_turn_strict_stream_decoding_off(string which)
        {
            ISerializer s = which == "yaml" ? new YamlDotNetSerializer() : new NewtonsoftJsonSerializer();
            var text = which == "yaml" ? "name: ab" : "{\"name\":\"ab\"}";
            var bytes = Bom.Concat(Encoding.UTF8.GetBytes(text)).ToList();
            bytes.Insert(3 + text.IndexOf('b'), 0xC3);

            s.Invoking(x => x.Deserialize<T167Base>(new MemoryStream(bytes.ToArray()))).Should().Throw<DecoderFallbackException>();
            s.Deserialize<T167Base>(new MemoryStream(Bom.Concat(Encoding.UTF8.GetBytes(text)).ToArray()))!.Name.Should().Be("ab");
        }

        /// <summary>A subtype from a dynamic assembly — what an EF Core or Castle lazy-loading proxy is — is written as
        /// <c>T</c>, so the proxy's own members (its loader) are not.</summary>
        [Theory]
        [InlineData("stj")]
        [InlineData("msgpack")]
        public void A_proxy_subtype_is_written_as_T(string which)
        {
            ISerializer s = which == "stj" ? new SystemJsonSerializer() : new MessagePackBinarySerializer();
            var proxyType = T167Proxy.Build();
            var value = (T167Base)Activator.CreateInstance(proxyType)!;
            value.Name = "a";
            proxyType.GetProperty("Loader")!.SetValue(value, "secret");

            var bytes = s.SerializeToBytes(value);

            Encoding.UTF8.GetString(bytes).Should().NotContain("secret");
            s.DeserializeFromBytes<T167Base>(bytes)!.Name.Should().Be("a");
        }
    }

    /// <summary>Emits a public subclass of <see cref="T167Base"/> with a <c>Loader</c> property in a dynamic assembly.</summary>
    internal static class T167Proxy
    {
        private static Type? _type;

        public static Type Build()
        {
            if (_type is not null) return _type;
            var asm = System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(
                new System.Reflection.AssemblyName("T167Proxies"), System.Reflection.Emit.AssemblyBuilderAccess.Run);
            var tb = asm.DefineDynamicModule("T167Proxies").DefineType("T167BaseProxy",
                System.Reflection.TypeAttributes.Public | System.Reflection.TypeAttributes.Class, typeof(T167Base));
            var field = tb.DefineField("_loader", typeof(string), System.Reflection.FieldAttributes.Private);
            var prop = tb.DefineProperty("Loader", System.Reflection.PropertyAttributes.None, typeof(string), null);
            const System.Reflection.MethodAttributes acc = System.Reflection.MethodAttributes.Public
                | System.Reflection.MethodAttributes.SpecialName | System.Reflection.MethodAttributes.HideBySig;
            var get = tb.DefineMethod("get_Loader", acc, typeof(string), Type.EmptyTypes);
            var gi = get.GetILGenerator();
            gi.Emit(System.Reflection.Emit.OpCodes.Ldarg_0);
            gi.Emit(System.Reflection.Emit.OpCodes.Ldfld, field);
            gi.Emit(System.Reflection.Emit.OpCodes.Ret);
            var set = tb.DefineMethod("set_Loader", acc, null, new[] { typeof(string) });
            var si = set.GetILGenerator();
            si.Emit(System.Reflection.Emit.OpCodes.Ldarg_0);
            si.Emit(System.Reflection.Emit.OpCodes.Ldarg_1);
            si.Emit(System.Reflection.Emit.OpCodes.Stfld, field);
            si.Emit(System.Reflection.Emit.OpCodes.Ret);
            prop.SetGetMethod(get);
            prop.SetSetMethod(set);
            return _type = tb.CreateType();
        }
    }

    /// <summary>TASK-167's merge gate, fourth pass.</summary>
    public class Task167FourthPassTests
    {
        /// <summary>Newtonsoft writes nulls (SH-M271) but reads as it always did, so an explicit null does not overwrite an
        /// initializer.</summary>
        [Fact]
        public void Newtonsoft_reads_an_explicit_null_without_overwriting_an_initializer()
        {
            var s = new NewtonsoftJsonSerializer();

            s.Deserialize<T167WithList>("{\"items\":null}")!.Items.Should().NotBeNull();
            s.Deserialize<T167WithList>(new MemoryStream(Encoding.UTF8.GetBytes("{\"items\":null}")))!.Items.Should().NotBeNull();
        }

        /// <summary>An untyped Protobuf write of a top-level list round-trips by the list's type.</summary>
        [Fact]
        public void Protobuf_untyped_write_of_a_list_round_trips()
        {
            var s = new ProtobufBinarySerializer();
            object value = new System.Collections.Generic.List<T167Proto> { new() { Name = "a" }, new() { Name = "b" } };

            var read = (System.Collections.Generic.List<T167Proto>)s.DeserializeFromBytes(s.SerializeToBytes(value),
                typeof(System.Collections.Generic.List<T167Proto>))!;

            read.Select(x => x.Name).Should().Equal("a", "b");
        }

        /// <summary>The custom-key comparer fallback is decided once per key type: many dictionaries read fine.</summary>
        [Fact]
        public void Many_custom_key_dictionaries_read()
        {
            var s = new MessagePackBinarySerializer();
            var value = Enumerable.Range(0, 200)
                .Select(i => new System.Collections.Generic.Dictionary<T167Key, int> { [new T167Key("k", i)] = i }).ToList();

            var read = s.DeserializeFromBytes<System.Collections.Generic.List<System.Collections.Generic.Dictionary<T167Key, int>>>(
                s.SerializeToBytes(value))!;

            read.Should().HaveCount(200);
            read[199][new T167Key("k", 199)].Should().Be(199);
        }

        /// <summary>The shared helper is public, so an extension serializer imported into another aggregator assembly than
        /// Birko.Serialization can still reach it.</summary>
        [Fact]
        public void The_shared_helper_is_reachable_from_another_assembly()
        {
            typeof(SerializerSupport).IsPublic.Should().BeTrue();
        }
    }
}
