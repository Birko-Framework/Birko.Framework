using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Serialization;

namespace Birko.Serialization.Xml
{
    /// <summary>
    /// XML serializer using System.Xml.Serialization (built-in, no external dependencies).
    /// </summary>
    /// <remarks>
    /// Types must be public with a parameterless constructor. Use [XmlRoot], [XmlElement],
    /// [XmlAttribute], [XmlIgnore] attributes to control the XML shape.
    /// <para>Reading prohibits a DTD and resolves nothing external. Without reader settings that is set here; with
    /// them, they are used as given — <c>new XmlReaderSettings()</c> already prohibits a DTD with no resolver on .NET,
    /// so only settings that ask for <c>DtdProcessing.Parse</c> or set a resolver turn DTD processing on (SH-M261,
    /// measured at TASK-167).</para>
    /// <para><c>Serialize&lt;T&gt;</c> writes as <c>T</c> (SH-M265): a derived type <c>T</c> declares with
    /// <c>[XmlInclude]</c> is written whole, as <c>xsi:type</c>, and reads back as <c>T</c>; one it does not declare is
    /// refused by <see cref="XmlSerializer"/> — never written with members missing. Writing as the runtime type would
    /// instead produce a root element reading as <c>T</c> refuses.</para>
    /// <para>A null graph is written by the generic overloads as an <c>xsi:nil</c> element named for <c>T</c>, and reads
    /// back as null (SH-M268). The untyped overloads refuse one with <see cref="ArgumentNullException"/>: XML names its
    /// root element after the type, and a null has none — the <c>anyType</c> element it would produce reads back only as
    /// <see cref="object"/> (TASK-167's merge gate).</para>
    /// </remarks>
    public class SystemXmlSerializer : ISerializer
    {
        private readonly XmlWriterSettings _writerSettings;
        private readonly XmlReaderSettings _readerSettings;

        public SystemXmlSerializer(XmlWriterSettings? writerSettings = null, XmlReaderSettings? readerSettings = null)
        {
            _writerSettings = WriterSettings(writerSettings);
            _readerSettings = readerSettings ?? new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            };
        }

        /// <summary>
        /// TASK-191, SH-L240 / SH-L244: the settings every write uses. A caller's settings are copied, never shared. Their
        /// encoding is the BOM-free UTF-8 this class writes by default whenever it would otherwise emit a byte-order mark or is
        /// null (XmlWriterSettings defaults to <c>Encoding.UTF8</c>, which writes one, so passing <c>new XmlWriterSettings { Indent
        /// = true }</c> brought the BOM back on the stream and byte overloads only). <c>CloseOutput</c> is always off: the stream
        /// overloads write to the caller's stream, which is the caller's to close.
        /// </summary>
        private static XmlWriterSettings WriterSettings(XmlWriterSettings? given)
        {
            var settings = given?.Clone() ?? new XmlWriterSettings { Indent = false, OmitXmlDeclaration = false };
            if (settings.Encoding is null || settings.Encoding.GetPreamble().Length > 0 && settings.Encoding is UTF8Encoding)
                settings.Encoding = new UTF8Encoding(false);
            settings.CloseOutput = false;
            return settings;
        }

        public string ContentType => "application/xml";

        public SerializationFormat Format => SerializationFormat.Xml;

        public string Serialize(object? value)
        {
            var serializer = new XmlSerializer(UntypedType(value));
            using var stringWriter = new EncodedStringWriter(_writerSettings.Encoding);
            using var xmlWriter = XmlWriter.Create(stringWriter, _writerSettings);
            serializer.Serialize(xmlWriter, value);
            return stringWriter.ToString();
        }

        public string Serialize<T>(T value)
        {
            var serializer = new XmlSerializer(typeof(T));
            using var stringWriter = new EncodedStringWriter(_writerSettings.Encoding);
            using var xmlWriter = XmlWriter.Create(stringWriter, _writerSettings);
            serializer.Serialize(xmlWriter, value);
            return stringWriter.ToString();
        }

        public object? Deserialize(string data, Type type)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(type);
            var serializer = new XmlSerializer(type);
            using var stringReader = new StringReader(data);
            using var xmlReader = XmlReader.Create(stringReader, _readerSettings);
            return serializer.Deserialize(xmlReader);
        }

        public T? Deserialize<T>(string data)
        {
            ArgumentNullException.ThrowIfNull(data);
            var serializer = new XmlSerializer(typeof(T));
            using var stringReader = new StringReader(data);
            using var xmlReader = XmlReader.Create(stringReader, _readerSettings);
            return (T?)serializer.Deserialize(xmlReader);
        }

        public byte[] SerializeToBytes(object? value)
        {
            var serializer = new XmlSerializer(UntypedType(value));
            using var stream = new MemoryStream();
            using var xmlWriter = XmlWriter.Create(stream, _writerSettings);
            serializer.Serialize(xmlWriter, value);
            xmlWriter.Flush();
            return stream.ToArray();
        }

        public byte[] SerializeToBytes<T>(T value)
        {
            var serializer = new XmlSerializer(typeof(T));
            using var stream = new MemoryStream();
            using var xmlWriter = XmlWriter.Create(stream, _writerSettings);
            serializer.Serialize(xmlWriter, value);
            xmlWriter.Flush();
            return stream.ToArray();
        }

        public object? DeserializeFromBytes(byte[] data, Type type)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(type);
            var serializer = new XmlSerializer(type);
            using var stream = new MemoryStream(data);
            using var xmlReader = XmlReader.Create(stream, _readerSettings);
            return serializer.Deserialize(xmlReader);
        }

        public T? DeserializeFromBytes<T>(byte[] data)
        {
            ArgumentNullException.ThrowIfNull(data);
            var serializer = new XmlSerializer(typeof(T));
            using var stream = new MemoryStream(data);
            using var xmlReader = XmlReader.Create(stream, _readerSettings);
            return (T?)serializer.Deserialize(xmlReader);
        }

        public void Serialize(Stream stream, object? value)
        {
            ArgumentNullException.ThrowIfNull(stream);
            var serializer = new XmlSerializer(UntypedType(value));
            using var xmlWriter = XmlWriter.Create(stream, _writerSettings);
            serializer.Serialize(xmlWriter, value);
            xmlWriter.Flush();
        }

        public void Serialize<T>(Stream stream, T value)
        {
            ArgumentNullException.ThrowIfNull(stream);
            var serializer = new XmlSerializer(typeof(T));
            using var xmlWriter = XmlWriter.Create(stream, _writerSettings);
            serializer.Serialize(xmlWriter, value);
            xmlWriter.Flush();
        }

        public object? Deserialize(Stream stream, Type type)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(type);
            var serializer = new XmlSerializer(type);
            using var xmlReader = XmlReader.Create(stream, _readerSettings);
            return serializer.Deserialize(xmlReader);
        }

        public T? Deserialize<T>(Stream stream)
        {
            ArgumentNullException.ThrowIfNull(stream);
            var serializer = new XmlSerializer(typeof(T));
            using var xmlReader = XmlReader.Create(stream, _readerSettings);
            return (T?)serializer.Deserialize(xmlReader);
        }

        public Task SerializeAsync(Stream stream, object? value, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(value); // an untyped null has no element name (see the class remarks)
            // CR-M243: XmlSerializer has no async API, so this runs synchronously; SH-M269: a cancelled token and a
            // failure arrive in the returned Task.
            return SerializerSupport.Run(() => Serialize(stream, value), cancellationToken);
        }

        public Task SerializeAsync<T>(Stream stream, T value, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return SerializerSupport.Run(() => Serialize(stream, value), cancellationToken); // CR-M243, SH-M269
        }

        public Task<object?> DeserializeAsync(Stream stream, Type type, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentNullException.ThrowIfNull(type);
            return SerializerSupport.Run(() => Deserialize(stream, type), cancellationToken); // CR-M243, SH-M269
        }

        public Task<T?> DeserializeAsync<T>(Stream stream, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            return SerializerSupport.Run(() => Deserialize<T>(stream), cancellationToken); // CR-M243, SH-M269
        }

        /// <summary>The untyped overloads' type: the value's own. A null is refused (see the class remarks).</summary>
        private static Type UntypedType(object? value)
        {
            ArgumentNullException.ThrowIfNull(value);
            return value.GetType();
        }

        /// <summary>
        /// CR-L357: XmlWriter derives the <c>&lt;?xml encoding="…"?&gt;</c> declaration from the underlying
        /// TextWriter's <see cref="TextWriter.Encoding"/>. A plain <see cref="StringWriter"/> always reports
        /// UTF-16, so the string overloads emitted <c>encoding="utf-16"</c> while the byte/stream overloads
        /// emitted the configured <c>utf-8</c> — a contradictory declaration for the same logical payload.
        /// This subclass reports the writer settings' encoding so all overloads agree.
        /// </summary>
        private sealed class EncodedStringWriter : StringWriter
        {
            private readonly Encoding _encoding;
            public EncodedStringWriter(Encoding encoding) => _encoding = encoding;
            public override Encoding Encoding => _encoding;
        }
    }
}
