using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Serialization
{
    /// <summary>
    /// What the six <see cref="ISerializer"/> implementations share, so they answer the same input the same way
    /// (TASK-167). Infrastructure for those implementations, not an API: it is public only because a consumer may import
    /// Birko.Serialization and an extension serializer into different aggregator assemblies (CLAUDE.md § Usage in
    /// Consumer Solutions), where an internal class would not be reachable.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public static class SerializerSupport
    {
        /// <summary>
        /// UTF-8 for writing: no byte-order mark (SH-M263/M264: a stream write through <see cref="Encoding.UTF8"/> started
        /// with EF BB BF, which the byte read path then parsed as U+FEFF). It keeps the replacement fallback, so a string
        /// holding a lone surrogate is written as before rather than refused.
        /// </summary>
        public static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

        /// <summary>
        /// UTF-8 for reading: throws on bytes that are not UTF-8. SH-M267: decoding through <see cref="Encoding.UTF8"/>
        /// turned invalid bytes into U+FFFD and read on, so a payload from a non-UTF-8 producer deserialized with
        /// corrupted strings and no error.
        /// </summary>
        public static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

        /// <summary>Decodes UTF-8 bytes strictly, skipping a leading byte-order mark if a producer wrote one.</summary>
        public static string DecodeUtf8(byte[] data)
        {
            var offset = data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF ? 3 : 0;
            return StrictUtf8.GetString(data, offset, data.Length - offset);
        }

        /// <summary>
        /// A reader over a stream that skips a UTF-8 byte-order mark, decodes strictly and leaves the stream open. The
        /// encoding declares the UTF-8 preamble, which is how <see cref="StreamReader"/> skips it, and the reader's own
        /// detection is off: with it on, a BOM made the reader swap in the lenient <see cref="Encoding.UTF8"/> (or accept
        /// UTF-16 and UTF-32), so bytes after it were no longer checked (TASK-167's merge gate).
        /// </summary>
        public static StreamReader Reader(Stream stream) =>
            new(stream, StrictUtf8WithPreamble, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);

        private static readonly UTF8Encoding StrictUtf8WithPreamble = new(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);

        /// <summary>
        /// SH-M266 on a stream: skips leading whitespace and refuses the payload when nothing follows; otherwise returns a
        /// reader that yields the document from its first non-blank character, so the parser that reads it applies its
        /// own settings from the first token. It reads with <see cref="TextReader.Read()"/>, which waits for more input,
        /// never <see cref="TextReader.Peek"/>, which answers -1 after a short read from a network or pipe stream.
        /// </summary>
        public static TextReader RequireDocument(TextReader reader, string format)
        {
            int c;
            do c = reader.Read(); while (c >= 0 && char.IsWhiteSpace((char)c));
            if (c < 0) throw new InvalidDataException($"The {format} payload is empty: there is no document to read.");
            return new PrefixedReader((char)c, reader);
        }

        /// <summary>One character already read, then the rest of the inner reader. Disposing it leaves the inner open.</summary>
        private sealed class PrefixedReader(char first, TextReader inner) : TextReader
        {
            private bool _pending = true;

            public override int Peek() => _pending ? first : inner.Peek();

            public override int Read()
            {
                if (!_pending) return inner.Read();
                _pending = false;
                return first;
            }

            public override int Read(char[] buffer, int index, int count)
            {
                if (count == 0) return 0;
                if (!_pending) return inner.Read(buffer, index, count);
                _pending = false;
                buffer[index] = first;
                return 1 + (count > 1 ? inner.Read(buffer, index + 1, count - 1) : 0);
            }
        }

        /// <summary>A writer over a stream that writes no byte-order mark and leaves the stream open.</summary>
        public static StreamWriter Writer(Stream stream) => new(stream, Utf8, bufferSize: 1024, leaveOpen: true);

        /// <summary>
        /// SH-M266: empty or whitespace text is not a document. Newtonsoft and YAML answered it with null, which a
        /// caller cannot tell from a written null or a truncated read; System.Text.Json and MessagePack refuse it.
        /// </summary>
        public static string RequireDocument(string data, string format)
        {
            if (string.IsNullOrWhiteSpace(data))
                throw new InvalidDataException($"The {format} payload is empty: there is no document to read.");
            return data;
        }

        /// <summary>
        /// SH-M269: the shape every async member has. A null argument is thrown at the call by the member itself,
        /// before this runs; a cancelled token and any failure of the work arrive in the returned Task.
        /// </summary>
        public static Task Run(Action work, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            try
            {
                work();
                return Task.CompletedTask;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(cancellationToken);
            }
            catch (Exception e)
            {
                return Task.FromException(e);
            }
        }

        /// <inheritdoc cref="Run(Action, CancellationToken)"/>
        public static Task<T> Run<T>(Func<T> work, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<T>(cancellationToken);
            try
            {
                return Task.FromResult(work());
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled<T>(cancellationToken);
            }
            catch (Exception e)
            {
                return Task.FromException<T>(e);
            }
        }

        /// <summary>Starts a library's own async work, so that a synchronous throw from it also arrives in the Task.</summary>
        public static Task Start(Func<Task> work, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            try
            {
                return work();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled(cancellationToken);
            }
            catch (Exception e)
            {
                return Task.FromException(e);
            }
        }

        /// <inheritdoc cref="Start(Func{Task}, CancellationToken)"/>
        public static Task<T> Start<T>(Func<Task<T>> work, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<T>(cancellationToken);
            try
            {
                return work();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return Task.FromCanceled<T>(cancellationToken);
            }
            catch (Exception e)
            {
                return Task.FromException<T>(e);
            }
        }
    }
}
