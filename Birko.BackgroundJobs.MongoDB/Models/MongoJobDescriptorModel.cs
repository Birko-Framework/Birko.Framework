using System;
using Birko.Data.Models;
using Birko.BackgroundJobs.Serialization;
using Birko.BackgroundJobs.Models;
using MongoDB.Bson.Serialization.Attributes;

namespace Birko.BackgroundJobs.MongoDB.Models;

/// <summary>
/// MongoDB-persisted model for a background job descriptor.
/// Uses BSON attributes for document mapping.
/// </summary>
public class MongoJobDescriptorModel : AbstractModel, ILoadable<JobDescriptor>
{
    [BsonElement("jobType")]
    public string JobType { get; set; } = string.Empty;

    [BsonElement("inputType")]
    public string? InputType { get; set; }

    [BsonElement("serializedInput")]
    public string? SerializedInput { get; set; }

    [BsonElement("queueName")]
    public string? QueueName { get; set; }

    [BsonElement("priority")]
    public int Priority { get; set; }

    [BsonElement("maxRetries")]
        // null = the queue's RetryPolicy (TASK-662). No initializer: a null a store omits must read back as null, not 3.
        public int? MaxRetries { get; set; }

    [BsonElement("status")]
    public int Status { get; set; }

    [BsonElement("attemptCount")]
    public int AttemptCount { get; set; }

    [BsonElement("enqueuedAt")]
    public DateTime EnqueuedAt { get; set; } = DateTime.UtcNow;

    [BsonElement("scheduledAt")]
    public DateTime? ScheduledAt { get; set; }

    [BsonElement("lastAttemptAt")]
    public DateTime? LastAttemptAt { get; set; }

    [BsonElement("completedAt")]
    public DateTime? CompletedAt { get; set; }

    [BsonElement("lastError")]
    public string? LastError { get; set; }

    [BsonElement("metadataJson")]
    public string? MetadataJson { get; set; }

    [BsonElement("claimToken")]
    public Guid? ClaimToken { get; set; }

    // CR-L027: removed the dead, misleading `[BsonIgnore] CollectionName => "BackgroundJobs"` — the store
    // resolves the collection via StorageName.Of(typeof(T)) (no [Table] here, so "MongoJobDescriptorModel"; adding one
    // would move the jobs to a new, empty collection, TASK-1024), so the property was never
    // read and actively misrepresented the physical collection name.

    public JobDescriptor ToDescriptor()
    {
        var descriptor = new JobDescriptor
        {
            Guid = Guid ?? System.Guid.NewGuid(),
            JobType = JobType,
            InputType = InputType,
            SerializedInput = SerializedInput,
            QueueName = QueueName,
            Priority = Priority,
            MaxRetries = MaxRetries,
            Status = (JobStatus)Status,
            AttemptCount = AttemptCount,
            EnqueuedAt = EnqueuedAt,
            ScheduledAt = ScheduledAt,
            LastAttemptAt = LastAttemptAt,
            CompletedAt = CompletedAt,
            LastError = LastError
        };

        if (!string.IsNullOrEmpty(MetadataJson))
        {
            var metadata = JobSerializationHelper.DeserializeMetadata(MetadataJson);
            if (metadata != null)
            {
                descriptor.Metadata = metadata;
            }
        }

        return descriptor;
    }

    public static MongoJobDescriptorModel FromDescriptor(JobDescriptor descriptor)
    {
        var model = new MongoJobDescriptorModel();
        model.LoadFrom(descriptor);
        return model;
    }

    public void LoadFrom(JobDescriptor data)
    {
        Guid = data.Guid;
        JobType = data.JobType;
        InputType = data.InputType;
        SerializedInput = data.SerializedInput;
        QueueName = data.QueueName;
        Priority = data.Priority;
        MaxRetries = data.MaxRetries;
        Status = (int)data.Status;
        AttemptCount = data.AttemptCount;
        EnqueuedAt = data.EnqueuedAt;
        ScheduledAt = data.ScheduledAt;
        LastAttemptAt = data.LastAttemptAt;
        CompletedAt = data.CompletedAt;
        LastError = data.LastError;
        MetadataJson = JobSerializationHelper.SerializeMetadata(data.Metadata);
    }
}
