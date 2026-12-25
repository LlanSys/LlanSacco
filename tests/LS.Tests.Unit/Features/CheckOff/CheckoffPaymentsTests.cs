using LS.Application.Features.Accounting.Contracts;
using LS.Application.Features.CheckOff.Ledger;
using LS.Application.Features.Loans.LoanRepayments.Commands;
using System.Text.Json;

namespace LS.Tests.Unit.Features.CheckOff;

public class CheckoffPaymentsTests
{
    [Theory]
    [InlineData("CHK:0194f700:S", true)]
    [InlineData("chk:0194f700:S", false)]
    [InlineData("RCP-1", false)]
    [InlineData(null, false)]
    public void Only_checkoff_payments_are_owed_by_employers(string? reference, bool isOwed) =>
        Assert.Equal(isOwed ? CheckOffLedgerSubjects.EmployerReceivable : null, CheckoffPayments.OwedBy(reference)?.Subject);

    [Fact]
    public void A_request_to_the_api_cannot_choose_who_owes_a_repayment()
    {
        const string body = """
            {"amount":10,"receiptNumber":"RCP-1","receivedFrom":{"subject":"EMPLOYER_RECEIVABLE","subjectId":"0194f700-0000-7000-8000-000000000001","standardAccountCode":"1310"}}
            """;

        var command = JsonSerializer.Deserialize<ProcessRepaymentCommand>(body, JsonSerializerOptions.Web)!;

        Assert.Equal(("RCP-1", 10m), (command.ReceiptNumber, command.Amount));
        Assert.Null(command.ReceivedFrom);
    }
}
