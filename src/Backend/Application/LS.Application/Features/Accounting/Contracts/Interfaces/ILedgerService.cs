using LS.SharedKernel.Dtos.Common;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LS.SharedKernel.Features.Accounting.Dtos;

namespace LS.Application.Features.Accounting.Contracts.Interfaces;

public interface ILedgerService
{
    /// <summary>
    /// Posts a double-entry journal ensuring debits equal credits. <paramref name="sourceModule"/> is the module whose
    /// transaction it records. For postings made by the system, such as
    /// <c>JournalPostingRequestedIntegrationEvent</c>; journals entered by staff go through <see cref="SubmitJournalAsync"/>.
    /// </summary>
    Task<AppResponse<Guid>> PostJournalAsync(
        string referenceNumber,
        string description,
        DateTimeOffset transactionDate,
        IEnumerable<CreateJournalEntryRequest> entries,
        string createdBy,
        string? sourceModule = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks a journal entered by staff as <see cref="PostJournalAsync"/> does, and saves it awaiting approval.
    /// It reaches the books only when another user approves it. A correction names the rejected or withdrawn journal it
    /// replaces.
    /// </summary>
    Task<AppResponse<Guid>> SubmitJournalAsync(
        string referenceNumber,
        string description,
        DateTimeOffset transactionDate,
        IEnumerable<CreateJournalEntryRequest> entries,
        string createdBy,
        Guid? supersedesJournalId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Submits a journal that cancels a posted one: the same lines with debits and credits swapped. Only a journal that
    /// staff entered and someone approved can be reversed here, and it can have one pending or posted reversal. The
    /// original stays posted.
    /// </summary>
    Task<AppResponse<Guid>> SubmitReversalAsync(
        Guid journalId,
        string referenceNumber,
        DateTimeOffset transactionDate,
        string reason,
        string createdBy,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Posts a journal that cancels one a module posted: the original's own lines with debits and credits swapped. Only the
    /// module that posted the original may ask, after its own approval. Repeating the request posts nothing more.
    /// </summary>
    Task<AppResponse<Guid>> PostReversalAsync(
        string originalReference,
        string referenceNumber,
        string description,
        DateTimeOffset transactionDate,
        string createdBy,
        string sourceModule,
        CancellationToken cancellationToken = default);
}
