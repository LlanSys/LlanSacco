using System.ComponentModel;

namespace LS.Domain.Features.Banking.FOSA.Enums;

public enum OtcTransactionType
{
    [Description("Cash Deposit")]
    CashDeposit = 1,

    [Description("Cash Withdrawal")]
    CashWithdrawal = 2,

    [Description("Cash Deposit Reversal")]
    CashDepositReversal = 3,

    [Description("Cash Withdrawal Reversal")]
    CashWithdrawalReversal = 4
}
