using LS.Domain.Features.Banking.Deposits.Enums;
using LS.Domain.Features.Banking.Shares.Entities;
using LS.Domain.Features.Banking.Shares.Enums;

namespace LS.Tests.Unit.Features.Banking;

public class OpeningEntryTypeTests
{
    // The opening-reference unique index filters on the stored name "Opening" (enums are stored as strings).
    [Fact]
    public void Opening_transaction_types_keep_the_stored_name_the_index_filters_on()
    {
        Assert.Equal("Opening", DepositTransactionType.Opening.ToString());
        Assert.Equal("Opening", ShareTransactionType.Opening.ToString());
    }

    [Fact]
    public void Opening_holding_keeps_the_legacy_book_value_and_only_fills_an_empty_account()
    {
        var account = ShareAccount.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), "import");

        account.RecordOpeningHolding(600, 60250.50m, "import");

        Assert.Equal((600, 60250.50m), (account.TotalShares, account.TotalValue));
        Assert.Throws<InvalidOperationException>(() => account.RecordOpeningHolding(1, 1, "import"));
        Assert.Throws<InvalidOperationException>(() => ShareAccount.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), "import").RecordOpeningHolding(0, 1, "import"));
    }

    [Fact]
    public void Opening_share_transaction_records_book_value_and_cutoff()
    {
        var cutoff = new DateTimeOffset(2026, 11, 30, 21, 0, 0, TimeSpan.Zero);

        var transaction = ShareTransaction.CreateOpening(Guid.CreateVersion7(), 3, 100m, cutoff, "OB:1", "import");

        Assert.Equal(ShareTransactionType.Opening, transaction.TransactionType);
        Assert.Equal((100m, 33.3333m, cutoff), (transaction.TotalAmount, transaction.PricePerShare, transaction.TransactionDate));
    }
}
