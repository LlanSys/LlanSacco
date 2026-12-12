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
    /// Posts a double-entry journal ensuring debits equal credits. For postings made by the system, such as
    /// <c>JournalPostingRequestedIntegrationEvent</c>; journals entered by staff go through <see cref="SubmitJournalAsync"/>.
    /// </summary>
    Task<AppResponse<Guid>> PostJournalAsync(
        string referenceNumber,
        string description,
        DateTimeOffset transactionDate,
        IEnumerable<CreateJournalEntryRequest> entries,
        string createdBy,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks a journal entered by staff as <see cref="PostJournalAsync"/> does, and saves it awaiting approval.
    /// It reaches the books only when another user approves it. A correction names the rejected journal it replaces.
    /// </summary>
    Task<AppResponse<Guid>> SubmitJournalAsync(
        string referenceNumber,
        string description,
        DateTimeOffset transactionDate,
        IEnumerable<CreateJournalEntryRequest> entries,
        string createdBy,
        Guid? supersedesJournalId = null,
        CancellationToken cancellationToken = default);
}
