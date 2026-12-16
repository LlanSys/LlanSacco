using System.Text.Json;
using LS.Infrastructure.Features.Shared.Payments.Contracts.Implementations.Mpesa;

namespace LS.Tests.Unit.Infrastructure.Payments;

public sealed class MpesaStkQueryResponseTests
{
    [Theory]
    [InlineData("""{"ResultCode":"0","ResultDesc":"The service request is processed successfully."}""", "Success")]
    [InlineData("""{"ResultCode":1032,"ResultDesc":"Request cancelled by user"}""", "Cancelled")]
    [InlineData("""{"ResultCode":"1","ResultDesc":"The balance is insufficient"}""", "Failed")]
    [InlineData("""{"ResultCode":"4999","ResultDesc":"The transaction is still under processing"}""", "Pending")]
    [InlineData("""{"ResponseDescription":"The service request has been accepted successfully"}""", "Pending")]
    public void Result_code_becomes_a_status_the_reconciliation_worker_understands(string json, string expected)
    {
        Assert.Equal(expected, JsonSerializer.Deserialize<MpesaStkQueryResponse>(json)!.NormalizedStatus);
    }
}
