using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Entities;

namespace LS.Application.Features.Accounting.Services;

/// <summary>Every posting subject: those the features supply, then the general ones.</summary>
public sealed class LedgerSubjectCatalog(IEnumerable<ILedgerSubjects> features)
{
    public IReadOnlyList<LedgerAccountSubject> All { get; } = [.. features.SelectMany(feature => feature.Subjects), .. LedgerAccountSubjects.All];

    public LedgerAccountSubject? Find(string? code) => All.FirstOrDefault(subject => subject.Code == code);

    public LedgerAccountSubject Get(string code) =>
        Find(code) ?? throw new ArgumentOutOfRangeException(nameof(code), code, "Unsupported ledger account subject.");
}
