using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using Birko.Data.Models;

namespace Birko.EventBus.Outbox.Stores.Models
{
    /// <summary>
    /// The stored form of an <see cref="OutboxEntry"/> on any backend (TASK-1043). The BCL attributes give the table and
    /// columns the removed <c>Birko.EventBus.Outbox.SQL</c> mapping created (<c>__Outbox</c>, one column per property, the
    /// headers as JSON in <c>Headers</c>), so a table it wrote reads as it is.
    /// </summary>
    [Table("__Outbox")]
    public class OutboxEntryModel : AbstractModel
    {
        [Key]
        public override Guid? Guid { get; set; }

        public Guid EventGuid { get; set; }

        public string EventType { get; set; } = string.Empty;

        public string Payload { get; set; } = string.Empty;

        public string Source { get; set; } = string.Empty;

        public Guid? CorrelationGuid { get; set; }

        public Guid? TenantGuid { get; set; }

        /// <summary>The entry's headers as a JSON object, or null when it has none.</summary>
        public string? Headers { get; set; }

        /// <summary>The <see cref="OutboxStatus"/> as its number.</summary>
        public int Status { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? PublishedAt { get; set; }

        public DateTime? ClaimedAt { get; set; }

        public int Attempts { get; set; }

        public string? LastError { get; set; }

        /// <summary>The claim the entry is held under while <c>Publishing</c>; a mark applies only while it is current.</summary>
        public Guid? ClaimToken { get; set; }

        /// <summary>The entry this row stores.</summary>
        public OutboxEntry ToEntry()
        {
            var entry = new OutboxEntry
            {
                Guid = Guid ?? System.Guid.NewGuid(),
                EventGuid = EventGuid,
                EventType = EventType,
                Payload = Payload,
                Source = Source,
                CorrelationGuid = CorrelationGuid,
                TenantGuid = TenantGuid,
                Status = (OutboxStatus)Status,
                CreatedAt = CreatedAt,
                PublishedAt = PublishedAt,
                ClaimedAt = ClaimedAt,
                ClaimToken = ClaimToken,
                Attempts = Attempts,
                LastError = LastError,
            };

            if (string.IsNullOrEmpty(Headers)) return entry;
            try
            {
                if (JsonSerializer.Deserialize<Dictionary<string, string>>(Headers) is { } headers) entry.Headers = headers;
            }
            catch (JsonException)
            {
                // Headers are metadata and the payload is the message: unreadable headers must not make the event
                // undeliverable, because an entry dropped here is lost, which is what the outbox exists to prevent.
            }
            return entry;
        }

        /// <summary>A row for <paramref name="entry"/>. The claim token is not copied: a saved entry is unclaimed.</summary>
        public static OutboxEntryModel FromEntry(OutboxEntry entry) => new()
        {
            Guid = entry.Guid,
            EventGuid = entry.EventGuid,
            EventType = entry.EventType,
            Payload = entry.Payload,
            Source = entry.Source,
            CorrelationGuid = entry.CorrelationGuid,
            TenantGuid = entry.TenantGuid,
            Headers = entry.Headers is { Count: > 0 } ? JsonSerializer.Serialize(entry.Headers) : null,
            Status = (int)entry.Status,
            CreatedAt = entry.CreatedAt,
            PublishedAt = entry.PublishedAt,
            ClaimedAt = entry.ClaimedAt,
            Attempts = entry.Attempts,
            LastError = entry.LastError,
        };
    }
}
