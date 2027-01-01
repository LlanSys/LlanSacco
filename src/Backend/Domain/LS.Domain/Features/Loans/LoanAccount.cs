using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;

namespace LS.Domain.Features.Loans;

/// <summary>
/// Works out what one paid-out loan is charged, what a payment covers and what settles it.
/// <para>
/// Each month's interest is charged on the principal owed when the month began, on the instalment's due date. The instalment stays
/// the same, so extra principal ends the loan sooner. Interest is never charged on interest.
/// </para>
/// <para>The instalments given are changed, but the loan is not: whoever saves the instalments also copies the balances.</para>
/// </summary>
public sealed class LoanAccount
{
    private readonly LoanApplication _loan;
    private readonly List<LoanRepaymentSchedule> _instalments;
    private readonly IReadOnlyCollection<LoanRepayment> _repayments;
    private readonly Dictionary<Guid, decimal> _principalAllocated;
    private readonly List<LoanRepaymentSchedule> _charged = [];
    private readonly List<LoanRepaymentSchedule> _added = [];
    private readonly HashSet<LoanRepaymentSchedule> _changed = [];
    private readonly List<LoanRepaymentAllocation> _newAllocations = [];

    /// <param name="instalments">The instalments of the current disbursement, without cancelled ones.</param>
    /// <param name="repayments">The repayments and guarantor recoveries that are not reversed.</param>
    /// <param name="allocations">What those repayments paid.</param>
    public LoanAccount(
        LoanApplication loan,
        IEnumerable<LoanRepaymentSchedule> instalments,
        IReadOnlyCollection<LoanRepayment> repayments,
        IEnumerable<LoanRepaymentAllocation> allocations)
    {
        ArgumentNullException.ThrowIfNull(loan);
        _loan = loan;
        _instalments = [.. instalments.OrderBy(instalment => instalment.InstallmentNumber)];
        _repayments = repayments;
        _principalAllocated = allocations.GroupBy(allocation => allocation.LoanRepaymentId)
            .ToDictionary(group => group.Key, group => group.Sum(allocation => allocation.Principal));

        Principal = loan.OutstandingPrincipal;
        Interest = loan.OutstandingInterest;
    }

    public decimal Principal { get; private set; }

    /// <summary>Interest charged and not paid.</summary>
    public decimal Interest { get; private set; }

    public IReadOnlyList<LoanRepaymentSchedule> Instalments => _instalments;

    /// <summary>The instalments charged since this was created. Each needs a journal.</summary>
    public IReadOnlyList<LoanRepaymentSchedule> Charged => _charged;

    /// <summary>Months added because principal is still owed after the last planned instalment.</summary>
    public IReadOnlyList<LoanRepaymentSchedule> Added => _added;

    public IReadOnlyCollection<LoanRepaymentSchedule> Changed => _changed;

    public IReadOnlyList<LoanRepaymentAllocation> NewAllocations => _newAllocations;

    public bool IsSettled => Principal <= 0 && Interest <= 0;

    /// <summary>Unpaid interest from before the loan was kept here, which belongs to no instalment. It is the oldest debt.</summary>
    public decimal InterestBroughtForward => Interest - _instalments.Sum(instalment => instalment.InterestUnpaid);

    /// <summary>Principal on instalments already charged.</summary>
    private decimal PrincipalBilled => _instalments.Sum(instalment => instalment.PrincipalUnpaid);

    /// <summary>What the borrower can still pay. Principal being recovered from guarantors is not theirs to pay meanwhile.</summary>
    private decimal PrincipalPayable => Principal - _loan.PendingRecoveryPrincipal;

    private bool BearsMonthlyInterest => _loan.InterestMethod == InterestMethod.ReducingBalance && _loan.InterestRate > 0;

    /// <summary>The day the next instalment falls due, or null when nothing more will be charged.</summary>
    public DateOnly? NextDueOn => Principal > 0 && FindNext() is { } next ? KenyaTime.DateOf(next.DueDate) : null;

    /// <summary>What is due on or before <paramref name="today"/> and not paid.</summary>
    public decimal DueBy(DateOnly today) =>
        InterestBroughtForward + _instalments.Where(instalment => KenyaTime.DateOf(instalment.DueDate) <= today).Sum(instalment => instalment.Unpaid);

    /// <summary>
    /// What closes the loan today, and so the most that can be paid. Paying ahead of the plan first pays this month's interest in
    /// full. Charge what is due first.
    /// </summary>
    public decimal SettlementAmount(DateOnly today) => PrincipalPayable + Interest + CurrentInterest(today);

    /// <summary>Charges every instalment due on or before <paramref name="today"/>.</summary>
    /// <param name="lockedThrough">The last day nothing can be posted on. Interest due by then is dated today.</param>
    public void ChargeThrough(DateOnly today, DateOnly? lockedThrough = null)
    {
        while (Principal > 0 && FindNext() is { } next && KenyaTime.DateOf(next.DueDate) is var due && due <= today)
        {
            if (!_instalments.Contains(next))
            {
                _instalments.Add(next);
                _added.Add(next);
            }

            Charge(next, InterestFor(next), due <= lockedThrough ? today : due);
        }
    }

    /// <summary>
    /// Pays interest brought forward, then each charged instalment, oldest first and interest before principal, then this month's
    /// instalment. The rest lowers the principal. Charge what is due first, and pay no more than <see cref="SettlementAmount"/>.
    /// </summary>
    public (decimal Interest, decimal Principal) Pay(Guid repaymentId, decimal amount, DateOnly today)
    {
        if (amount <= 0 || amount > SettlementAmount(today))
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "The payment must be positive and no more than what settles the loan.");
        }

        var (interestBefore, principalBefore) = (Interest, Principal);
        var currentInterest = CurrentInterest(today);
        var broughtForward = Math.Min(amount, InterestBroughtForward);
        Interest -= broughtForward;
        var left = amount - broughtForward;

        foreach (var instalment in _instalments.Where(instalment => instalment.ChargedOn is not null))
        {
            left -= Allocate(repaymentId, instalment, left);
        }

        var charged = 0m;

        if (left > 0 && FindCurrent(today) is { } current)
        {
            Charge(current, currentInterest, today);
            charged = currentInterest;
            left -= Allocate(repaymentId, current, left);
        }

        Principal -= left;
        return (interestBefore + charged - Interest, principalBefore - Principal);
    }

    /// <summary>Guarantors' savings pay principal only: what is due first, then the rest. Charge what is due first.</summary>
    public void Recover(Guid repaymentId, decimal amount)
    {
        if (amount <= 0 || amount > Principal)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "A recovery must be positive and no more than the principal owed.");
        }

        foreach (var instalment in _instalments.Where(instalment => instalment.PrincipalUnpaid > 0))
        {
            var paid = Math.Min(amount, instalment.PrincipalUnpaid);
            Record(repaymentId, instalment, 0, paid);
            amount -= paid;
        }

        Principal -= amount;
    }

    /// <summary>The instalments still to come. There are fewer than first planned once principal was paid early.</summary>
    public IReadOnlyList<PlannedInstalment> Plan()
    {
        var planned = new List<PlannedInstalment>();
        var balance = Principal - PrincipalBilled;
        var waiting = _instalments.FindAll(instalment => instalment.ChargedOn is null);

        foreach (var instalment in waiting)
        {
            if (balance <= 0)
            {
                break;
            }

            // The first month has begun, so later payments no longer change its interest.
            var interest = planned.Count == 0 ? InterestFor(instalment) : InterestOn(instalment, balance);
            var principal = instalment == waiting[^1] ? balance : Math.Clamp(instalment.TotalExpected - interest, 0, balance);
            planned.Add(new(instalment.InstallmentNumber, instalment.DueDate, interest, principal));
            balance -= principal;
        }

        return planned;
    }

    /// <summary>The next instalment to charge. After the plan ends, a month at a time while principal is owed.</summary>
    private LoanRepaymentSchedule? FindNext()
    {
        if (_instalments.Find(instalment => instalment.ChargedOn is null) is { } planned)
        {
            return planned;
        }

        return _instalments.Count > 0 && (BearsMonthlyInterest || Principal > PrincipalBilled)
            ? LoanRepaymentSchedule.Create(
                _loan.TenantId,
                _loan.Id,
                _instalments[^1].InstallmentNumber + 1,
                InstalmentDates.Next([.. _instalments.Select(instalment => instalment.DueDate)]),
                0,
                0,
                ICurrentActorProvider.SystemActor)
            : null;
    }

    /// <summary>This month's instalment, if it is not charged yet.</summary>
    private LoanRepaymentSchedule? FindCurrent(DateOnly today)
    {
        var next = _instalments.Find(instalment => instalment.ChargedOn is null);
        return next is not null && (PeriodStart(next) is not { } start || start < today) ? next : null;
    }

    // Paying only what is overdue does not touch this month, even when that settles the loan.
    private decimal CurrentInterest(DateOnly today) =>
        PrincipalPayable > PrincipalBilled && FindCurrent(today) is { } current ? InterestFor(current) : 0;

    private void Charge(LoanRepaymentSchedule instalment, decimal interest, DateOnly chargedOn)
    {
        // Principal paid during the month without this instalment being charged, by guarantors for example, counts towards it.
        var paidAhead = _repayments
            .Where(repayment => IsWithinPeriod(instalment, KenyaTime.DateOf(repayment.PaymentDate)))
            .Select(repayment => (repayment.Id, Amount: repayment.PrincipalComponent - _principalAllocated.GetValueOrDefault(repayment.Id)))
            .Where(paid => paid.Amount > 0)
            .ToList();

        var available = Principal - PrincipalBilled + paidAhead.Sum(paid => paid.Amount);
        var isLast = !_instalments.Exists(other => other.ChargedOn is null && other != instalment);

        instalment.ChargedOn = chargedOn;
        instalment.InterestCharged = interest;
        instalment.PrincipalDue = isLast ? available : Math.Clamp(instalment.TotalExpected - interest, 0, available);
        Interest += interest;
        _charged.Add(instalment);
        _changed.Add(instalment);

        foreach (var (repaymentId, amount) in paidAhead)
        {
            var counted = Math.Min(amount, instalment.PrincipalUnpaid);

            if (counted > 0)
            {
                // The principal already fell when it was paid.
                Principal += counted;
                Record(repaymentId, instalment, 0, counted);
            }
        }
    }

    private decimal Allocate(Guid repaymentId, LoanRepaymentSchedule instalment, decimal amount)
    {
        var interest = Math.Min(amount, instalment.InterestUnpaid);
        var principal = Math.Min(amount - interest, Math.Min(instalment.PrincipalUnpaid, PrincipalPayable));

        if (interest + principal > 0)
        {
            Record(repaymentId, instalment, interest, principal);
        }

        return interest + principal;
    }

    private void Record(Guid repaymentId, LoanRepaymentSchedule instalment, decimal interest, decimal principal)
    {
        instalment.InterestPaid += interest;
        instalment.PrincipalPaid += principal;
        Interest -= interest;
        Principal -= principal;
        _changed.Add(instalment);
        _principalAllocated[repaymentId] = _principalAllocated.GetValueOrDefault(repaymentId) + principal;
        _newAllocations.Add(new LoanRepaymentAllocation
        {
            TenantId = _loan.TenantId,
            LoanRepaymentId = repaymentId,
            LoanRepaymentScheduleId = instalment.Id,
            Interest = interest,
            Principal = principal,
            CreatedBy = ICurrentActorProvider.SystemActor
        });
    }

    private decimal InterestFor(LoanRepaymentSchedule instalment) => InterestOn(instalment, PrincipalAfter(PeriodStart(instalment)));

    private decimal InterestOn(LoanRepaymentSchedule instalment, decimal principal) =>
        _loan.InterestMethod == InterestMethod.ReducingBalance
            ? decimal.Round(principal * (_loan.InterestRate / 1200m), 2, MidpointRounding.ToEven)
            : instalment.InterestExpected;

    /// <summary>The principal owed at the end of <paramref name="day"/>, or before any payment.</summary>
    private decimal PrincipalAfter(DateOnly? day) =>
        Principal + _repayments.Where(repayment => day is null || KenyaTime.DateOf(repayment.PaymentDate) > day).Sum(repayment => repayment.PrincipalComponent);

    /// <summary>The due date before this one. The first instalment runs from the day the loan was paid out.</summary>
    private DateOnly? PeriodStart(LoanRepaymentSchedule instalment)
    {
        var earlier = _instalments.FindLast(other => other.InstallmentNumber < instalment.InstallmentNumber);
        return earlier is null ? null : KenyaTime.DateOf(earlier.DueDate);
    }

    private bool IsWithinPeriod(LoanRepaymentSchedule instalment, DateOnly day) =>
        day <= KenyaTime.DateOf(instalment.DueDate) && (PeriodStart(instalment) is not { } start || day > start);
}
