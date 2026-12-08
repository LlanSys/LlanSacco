using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;

namespace LS.Application.Features.Accounting.Services;

public sealed class PostedJournals(IAccountingUnitOfWork unitOfWork) : IPostedJournals
{
    private const int ChunkSize = 1000;

    public async Task<IReadOnlySet<string>> FindAsync(IReadOnlyCollection<string> references, CancellationToken cancellationToken)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);

        foreach (var chunk in references.Chunk(ChunkSize))
        {
            found.UnionWith(await unitOfWork.JournalRepository.ListAsync(
                q => q.Where(journal => chunk.Contains(journal.ReferenceNumber)).Select(journal => journal.ReferenceNumber),
                cancellationToken)
                .ConfigureAwait(false));
        }

        return found;
    }
}
