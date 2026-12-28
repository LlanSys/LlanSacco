using System;
using System.Collections.Generic;
using LS.Domain.Shared.Entities;
using LS.Domain.Features.CheckOff.Enums;

namespace LS.Domain.Features.CheckOff.Entities;

public class CheckoffBatch : BaseEntity
{
    public Guid EmployerId { get; set; }
    public string BatchReference { get; set; } = string.Empty;
    public DateTime ProcessingPeriod { get; set; }
    public DateTimeOffset ReceivedDate { get; set; }
    public decimal TotalAmountReceived { get; set; }
    public CheckoffBatchStatus Status { get; set; }

    /// <summary>Neither they nor whoever uploaded the batch may post it.</summary>
    public string? ValidatedBy { get; set; }
    public string? PostedBy { get; set; }

    /// <summary>Everyone who posted it or part of it. None of them may decide a reversal of its lines.</summary>
    public List<string> Posters { get; set; } = [];

    public DateTimeOffset? PostingStartedAt { get; set; }
    public DateTimeOffset? PostedAt { get; set; }

    // Navigation
    public Employer Employer { get; set; } = null!;
    public ICollection<CheckoffStagingRow> StagingRows { get; set; } = new List<CheckoffStagingRow>();

    public static CheckoffBatch Create(Guid tenantId, Guid employerId, string batchReference, DateTime processingPeriod, decimal totalAmountReceived, string createdBy)
    {
        return new CheckoffBatch
        {
            TenantId = tenantId,
            EmployerId = employerId,
            BatchReference = batchReference,
            ProcessingPeriod = processingPeriod,
            ReceivedDate = DateTimeOffset.UtcNow,
            TotalAmountReceived = totalAmountReceived,
            Status = CheckoffBatchStatus.Staged,
            CreatedBy = createdBy
        };
    }

    /// <summary>Nothing has reached a member yet.</summary>
    public bool CanBeCancelled => Status is CheckoffBatchStatus.Staged or CheckoffBatchStatus.Validated or CheckoffBatchStatus.Failed;

    public bool WasPreparedBy(string actor) =>
        string.Equals(CreatedBy, actor, StringComparison.OrdinalIgnoreCase)
        || string.Equals(ValidatedBy, actor, StringComparison.OrdinalIgnoreCase);

    public bool WasPostedBy(string actor) => Posters.Contains(actor, StringComparer.OrdinalIgnoreCase);

    public void StartPosting(string actor)
    {
        Status = CheckoffBatchStatus.Posting;
        PostedBy = actor;

        if (!WasPostedBy(actor))
        {
            Posters = [.. Posters, actor];
        }

        PostingStartedAt = DateTimeOffset.UtcNow;
    }

    public void FinishPosting()
    {
        Status = CheckoffBatchStatus.Posted;
        PostedAt = DateTimeOffset.UtcNow;
    }
}
