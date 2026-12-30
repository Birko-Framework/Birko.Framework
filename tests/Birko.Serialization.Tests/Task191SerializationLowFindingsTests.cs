using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using Birko.Serialization.Protobuf;
using Birko.Serialization.Xml;
using FluentAssertions;
using ProtoBuf.Meta;
using Xunit;

namespace Birko.Serialization.Tests;

/// <summary>
/// TASK-191: the low spec-harvest findings in <c>serialization</c> fixed here. Verdicts for all 10 are in
/// SPEC-HARVEST-FINDINGS-2026-07-30.md.
/// </summary>
public class Task191SerializationLowFindingsTests
{
    public class Doc { public string? Name { get; set; } }

    public class Unannotated { public string? Name { get; set; } }

    private sealed class Tracking : MemoryStream
    {
        public bool Closed;
        protected override void Dispose(bool disposing) { Closed = true; base.Dispose(disposing); }
    }

    // ── SH-L240 / SH-L244 ──

    [Fact]
    public void Caller_settings_never_bring_back_a_BOM_or_close_the_callers_stream()
    {
        var serializer = new SystemXmlSerializer(new XmlWriterSettings { Indent = true, CloseOutput = true });

        var bytes = serializer.SerializeToBytes(new Doc { Name = "a" });
        bytes.Take(3).Should().NotEqual(new byte[] { 0xEF, 0xBB, 0xBF }, "the bytes carry no byte-order mark");

        var stream = new Tracking();
        serializer.Serialize(stream, new Doc { Name = "a" });
        stream.Closed.Should().BeFalse("the caller's stream is the caller's to close");
        stream.ToArray().Take(3).Should().NotEqual(new byte[] { 0xEF, 0xBB, 0xBF });
    }

    [Fact]
    public void A_null_encoding_in_the_callers_settings_writes_utf8()
    {
        var serializer = new SystemXmlSerializer(new XmlWriterSettings { Encoding = null! });
        var text = serializer.Serialize(new Doc { Name = "a" });
        text.Should().Contain("encoding=\"utf-8\"");
        Encoding.UTF8.GetString(serializer.SerializeToBytes(new Doc { Name = "b" })).Should().Contain("<Name>b</Name>");
    }

    // ── SH-L245 ──

    public struct Point { public int X { get; set; } }

    [Fact]
    public void A_nil_root_reads_as_default_for_a_value_type()
    {
        var serializer = new SystemXmlSerializer();
        const string nilPoint = "<?xml version=\"1.0\"?><Point xsi:nil=\"true\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" />";
        serializer.Deserialize<Point>(nilPoint).Should().Be(default(Point), "a nil document is default(T), not a NullReferenceException");
        const string nilInt = "<?xml version=\"1.0\"?><int xsi:nil=\"true\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" />";
        serializer.Deserialize<int?>(nilInt).Should().BeNull();
    }

    // ── SH-L247 ──

    [Fact]
    public void Protobuf_serializes_with_the_model_it_was_given_not_the_shared_default()
    {
        var model = RuntimeTypeModel.Create();
        model.Add(typeof(Unannotated), false).Add(1, nameof(Unannotated.Name));
        var serializer = new ProtobufBinarySerializer(model);

        var back = serializer.DeserializeFromBytes<Unannotated>(serializer.SerializeToBytes(new Unannotated { Name = "x" }));

        back!.Name.Should().Be("x");
        RuntimeTypeModel.Default.IsDefined(typeof(Unannotated)).Should().BeFalse("the process-wide model is untouched");
    }
}
