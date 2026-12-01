using System;
using Birko.Data.Models;
using Birko.BackgroundJobs.Serialization;
using Birko.BackgroundJobs.Models;
using Nest;

namespace Birko.BackgroundJobs.ElasticSearch.Models;

/// <summary>
/// Elasticsearch-persisted model for a background job descriptor.
/// Uses NEST attributes for index mapping.
/// </summary>
public class ElasticJobDescriptorModel : AbstractModel, ILoadable<JobDescriptor>
{
    [Keyword(Name = "jobType")]
    public string JobType { get; set; } = string.Empty;

    [Keyword(Name = "inputType")]
    public string? InputType { get; set; }

    [Text(Name = "serializedInput", Index = false)]
    public string? SerializedInput { get; set; }

    [Keyword(Name = "queueName")]
    public string? QueueName { get; set; }

    [Number(NumberType.Integer, Name = "priority")]
    public int Priority { get; set; }

    [Number(NumberType.Integer, Name = "maxRetries")]
        // null = the queue's RetryPolicy (TASK-662). No initializer: a null a store omits must read back as null, not 3.
        public int? MaxRetries { get; set; }

    [Number(NumberType.Integer, Name = "status")]
    public int Status { get; set; }

    [Number(NumberType.Integer, Name = "attemptCount")]
    public int AttemptCount { get; set; }

    [Keyword(Name = "claimToken")]
    public Guid? ClaimToken { get; set; }

    [Date(Name = "enqueuedAt")]
    public DateTime EnqueuedAt { get; set; } = DateTime.UtcNow;

    [Date(Name = "scheduledAt")]
    public DateTime? ScheduledAt { get; set; }

    [Date(Name = "lastAttemptAt")]
    public DateTime? LastAttemptAt { get; set; }

    [Date(Name = "completedAt")]
    public DateTime? CompletedAt { get; set; }

    [Text(Name = "lastError", Index = false)]
    public string? LastError { get; set; }

    [Text(Name = "metadataJson", Index = false)]
    public string? MetadataJson { get; set; }

    // CR-L023: removed the unused, misleading `IndexName = "background-jobs"` const — the real index is
    // derived by AsyncElasticSearchStore.GetIndexName() from Settings.IndexSettings, else StorageName.Of(typeof(T))
    // ([Table] name, else the class name; TASK-1024),
    // never from a model constant.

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

    public static ElasticJobDescriptorModel FromDescriptor(JobDescriptor descriptor)
    {
        var model = new ElasticJobDescriptorModel();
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
