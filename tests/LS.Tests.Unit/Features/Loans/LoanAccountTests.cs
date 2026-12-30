using LS.Application.Features.Loans.Services;
using LS.Domain.Features.Loans;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;

namespace LS.Tests.Unit.Features.Loans;

/// <summary>What a loan of 100,000 at 12% over 12 months is charged and what payments cover. Its instalment is 8,884.88.</summary>
public sealed class LoanAccountTests
{
    private static readonly DateOnly PaidOut = new(2026, 1, 15);

    [Fact]
    public void Each_month_is_charged_on_what_is_owed_and_the_instalment_stays_the_same()
    {
        var loan = new Book();

        loan.Charge(new(2026, 2, 14));
        Assert.Equal(0, loan.Interest);

        loan.Charge(new(2026, 2, 15));
        Assert.Equal((1000m, 7884.88m), loan.Due(1));

        loan.Pay(new(2026, 2, 15), 8884.88m);
        loan.Charge(new(2026, 3, 15));
        Assert.Equal((921.15m, 7963.73m), loan.Due(2));
        Assert.Equal((92115.12m, 921.15m), (loan.Principal, loan.Interest));
    }

    [Fact]
    public void Paying_every_instalment_on_time_follows_the_plan_and_closes_the_loan()
    {
        var loan = new Book();

        foreach (var planned in loan.Rows.ToArray())
        {
            var day = DateOnly.FromDateTime(planned.DueDate.DateTime);
            loan.Pay(day, planned.TotalExpected);
            Assert.Equal((planned.InterestExpected, planned.PrincipalExpected), loan.Due(planned.InstallmentNumber));
        }

        Assert.True(loan.IsSettled);
        Assert.Equal(12, loan.Rows.Count);
    }

    [Fact]
    public void Money_pays_the_oldest_instalment_first_with_interest_before_principal()
    {
        var loan = new Book();
        loan.Charge(new(2026, 3, 20));

        // Nothing was paid, so the second month's interest is on the whole principal, and not on the unpaid interest.
        Assert.Equal((1000m, 7884.88m), loan.Due(2));

        // 8,884.88 pays the first instalment, and what is left pays the second one's interest.
        Assert.Equal((1115.12m, 7884.88m), loan.Pay(new(2026, 3, 20), 9000m));
        Assert.Equal((0m, 884.88m, 7884.88m), (loan.Rows[0].Unpaid, loan.Rows[1].InterestUnpaid, loan.Rows[1].PrincipalUnpaid));
        Assert.Equal((92115.12m, 884.88m), (loan.Principal, loan.Interest));
    }

    [Fact]
    public void A_payment_before_the_due_date_pays_this_month_and_then_lowers_the_principal()
    {
        var loan = new Book();

        Assert.Equal((1000m, 19000m), loan.Pay(new(2026, 2, 1), 20000m));
        Assert.Equal((1000m, 7884.88m), loan.Due(1));
        Assert.Equal(new DateOnly(2026, 2, 1), loan.Rows[0].ChargedOn);

        // This month is paid, so more money in the same month is all principal.
        Assert.Equal((0m, 1000m), loan.Pay(new(2026, 2, 10), 1000m));

        loan.Charge(new(2026, 3, 15));
        Assert.Equal((800m, 8084.88m), loan.Due(2));
    }

    [Fact]
    public void Paying_extra_ends_the_loan_sooner_and_the_plan_shows_it()
    {
        var loan = new Book();
        loan.Pay(new(2026, 2, 15), 58884.88m);

        var plan = loan.Open().Plan();
        Assert.Equal(5, plan.Count);
        Assert.All(plan.SkipLast(1), planned => Assert.Equal(8884.88m, planned.Interest + planned.Principal));
        Assert.Equal(loan.Principal, plan.Sum(planned => planned.Principal));

        foreach (var planned in plan)
        {
            Assert.Equal((planned.Interest, planned.Principal), loan.Pay(DateOnly.FromDateTime(planned.DueDate.DateTime), planned.Interest + planned.Principal));
        }

        Assert.True(loan.IsSettled);
    }

    [Theory]
    [InlineData("2026-01-16", 101000)]
    [InlineData("2026-02-15", 101000)]
    [InlineData("2026-02-16", 102000)] // a month's interest is due, and the next month has begun
    public void Settling_early_pays_this_months_interest_in_full(string day, decimal amount)
    {
        var loan = new Book();
        var today = DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(amount, loan.Settlement(today));
        Assert.Throws<ArgumentOutOfRangeException>(() => loan.Pay(today, amount + 0.01m));
        loan.Pay(today, amount);
        Assert.True(loan.IsSettled);
    }

    [Fact]
    public void Paying_the_last_instalment_a_few_days_late_costs_nothing_more()
    {
        var loan = new Book();

        foreach (var planned in loan.Rows.ToArray())
        {
            loan.Pay(DateOnly.FromDateTime(planned.DueDate.DateTime).AddDays(planned.InstallmentNumber == 12 ? 5 : 0), planned.TotalExpected);
        }

        Assert.True(loan.IsSettled);
    }

    [Fact]
    public void Interest_goes_on_after_the_term_ends_on_principal_only()
    {
        var loan = new Book();
        loan.Charge(new(2027, 3, 20));

        Assert.Equal([13, 14], loan.Rows.Where(row => row.InstallmentNumber > 12).Select(row => row.InstallmentNumber));
        Assert.Equal((14000m, 100000m), (loan.Interest, loan.Principal));
        Assert.All(loan.Rows, row => Assert.Equal(1000m, row.InterestCharged));
        Assert.Equal(100000m, loan.Rows.Sum(row => row.PrincipalDue));
        Assert.Equal(new DateOnly(2027, 3, 15), DateOnly.FromDateTime(loan.Rows[^1].DueDate.DateTime));

        loan.Pay(new(2027, 3, 20), 114000m);
        Assert.True(loan.IsSettled);
    }

    [Fact]
    public void A_flat_rate_loan_keeps_its_scheduled_interest_and_stops_at_the_total()
    {
        var loan = new Book(InterestMethod.Flat);
        loan.Pay(new(2026, 2, 15), 40000m);
        loan.Charge(new(2026, 3, 15));
        Assert.Equal(1000m, loan.Due(2).Interest);

        loan.Charge(new(2028, 1, 1));
        Assert.Equal((11000m, 12), (loan.Interest, loan.Rows.Count));
        Assert.Equal(loan.Principal, loan.Rows.Sum(row => row.PrincipalUnpaid));
    }

    [Fact]
    public void Interest_brought_forward_is_paid_first_and_belongs_to_no_instalment()
    {
        var loan = new Book { Loan = { OutstandingInterest = 700 } };
        loan.Charge(new(2026, 2, 20));

        Assert.Equal((1700m, 700m), (loan.Interest, loan.Open().InterestBroughtForward));
        Assert.Equal((900m, 0m), loan.Pay(new(2026, 2, 20), 900m));
        Assert.Equal((0m, 200m), (loan.Open().InterestBroughtForward, loan.Rows[0].InterestPaid));
    }

    [Fact]
    public void A_recovery_pays_overdue_principal_and_the_rest_counts_towards_this_month()
    {
        var loan = new Book();
        loan.Charge(new(2026, 2, 20));
        loan.Recover(new(2026, 2, 20), 10000m);

        Assert.Equal((90000m, 1000m), (loan.Principal, loan.Interest));
        Assert.Equal(0, loan.Rows[0].PrincipalUnpaid);

        loan.Charge(new(2026, 3, 15));
        Assert.Equal((1000m, 7884.88m), loan.Due(2)); // the month began owing 100,000
        Assert.Equal(2115.12m, loan.Rows[1].PrincipalPaid);
        Assert.Equal(90000m, loan.Principal);
    }

    [Fact]
    public void Principal_paid_before_interest_was_charged_counts_towards_that_month()
    {
        var loan = new Book();
        loan.AddOldRepayment(new(2026, 2, 10), 8000m);
        loan.Charge(new(2026, 2, 15));

        Assert.Equal((92000m, 1000m), (loan.Principal, loan.Interest));
        Assert.Equal((0m, 1000m), (loan.Rows[0].PrincipalUnpaid, loan.Rows[0].InterestUnpaid));
    }

    [Fact]
    public void Principal_being_recovered_is_not_the_borrowers_to_pay()
    {
        var loan = new Book { Loan = { PendingRecoveryPrincipal = 95000 } };

        // Only 5,000 of the 7,884.88 due can be paid, so this month's interest is not touched.
        Assert.Equal(6000m, loan.Settlement(new(2026, 2, 20)));
        Assert.Equal((1000m, 5000m), loan.Pay(new(2026, 2, 20), 6000m));
    }

    [Fact]
    public void Interest_due_in_a_locked_year_is_dated_today()
    {
        var loan = new Book();
        loan.Charge(new(2026, 3, 20), lockedThrough: new(2026, 2, 28));

        Assert.Equal([new DateOnly(2026, 3, 20), new DateOnly(2026, 3, 15)], loan.Rows.Take(2).Select(row => row.ChargedOn!.Value));
    }

    [Fact]
    public void Nothing_more_is_charged_once_the_principal_is_paid()
    {
        var loan = new Book();
        loan.Charge(new(2026, 2, 20));
        loan.Recover(new(2026, 2, 20), 100000m);
        loan.Charge(new(2026, 12, 31));

        Assert.Equal((0m, 1000m), (loan.Principal, loan.Interest));
        Assert.Null(loan.Open().NextDueOn);
        loan.Pay(new(2026, 12, 31), 1000m);
        Assert.True(loan.IsSettled);
    }

    [Theory]
    [InlineData("2026-01-31T08:00:00Z", "2026-02-28,2026-03-31,2026-04-30")]
    [InlineData("2026-01-30T08:00:00Z", "2026-02-28,2026-03-30,2026-04-30")]
    [InlineData("2026-01-30T22:00:00Z", "2026-02-28,2026-03-31,2026-04-30")] // already the 31st in Kenya
    [InlineData("2026-01-15T08:00:00Z", "2026-02-15,2026-03-15,2026-04-15")]
    public void Due_dates_keep_the_day_of_the_month(string start, string expected)
    {
        var from = DateTimeOffset.Parse(start, System.Globalization.CultureInfo.InvariantCulture);
        var dates = Enumerable.Range(1, 3).Select(month => InstalmentDates.After(from, month)).ToList();

        Assert.Equal(expected, string.Join(',', dates.Select(Day)));
        Assert.Equal(Day(InstalmentDates.After(from, 4)), Day(InstalmentDates.Next(dates)));

        static string Day(DateTimeOffset date) =>
            LS.Domain.Shared.ValueObjects.KenyaTime.DateOf(date).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    }

    [Theory]
    [InlineData(InterestMethod.ReducingBalance)]
    [InlineData(InterestMethod.Flat)]
    public void Whatever_is_paid_and_whenever_the_amounts_always_add_up(InterestMethod method)
    {
        for (var seed = 0; seed < 300; seed++)
        {
            var random = new Random(seed);
            var loan = new Book(method);
            var day = PaidOut;
            decimal interest = 0, principal = 0;

            while (!loan.IsSettled && day < PaidOut.AddYears(4))
            {
                day = day.AddDays(random.Next(1, 45));
                var most = loan.Settlement(day);
                var amount = random.Next(5) == 0 ? most : Math.Min(most, random.Next(1, 2_000_000) / 100m);
                var paid = loan.Pay(day, amount);

                Assert.Equal(amount, paid.Interest + paid.Principal);
                (interest, principal) = (interest + paid.Interest, principal + paid.Principal);
                Assert.Equal(100000m - principal, loan.Principal);
                Assert.Equal(loan.Rows.Sum(row => row.InterestUnpaid), loan.Interest);
                Assert.Equal(loan.Interest + interest, loan.Rows.Sum(row => row.InterestCharged));
                Assert.True(loan.Rows.Sum(row => row.PrincipalUnpaid) <= loan.Principal);
                Assert.All(loan.Rows, row => Assert.True(row is { InterestUnpaid: >= 0, PrincipalUnpaid: >= 0, InterestPaid: >= 0, PrincipalPaid: >= 0 }));
            }

            if (loan.IsSettled)
            {
                Assert.Equal(100000m, principal);
            }
        }
    }

    /// <summary>Keeps a loan between payments the way the database does.</summary>
    private sealed class Book
    {
        private readonly List<LoanRepayment> _repayments = [];
        private readonly List<LoanRepaymentAllocation> _allocations = [];

        public Book(InterestMethod method = InterestMethod.ReducingBalance)
        {
            Loan = LoanApplication.Create(Guid.CreateVersion7(), "LN-1", Guid.CreateVersion7(), Guid.CreateVersion7(), 100000, 12, 12, method, "officer");
            Loan.DisbursementDate = At(PaidOut);
            IAmortizationStrategy strategy = method == InterestMethod.Flat ? new StraightLineAmortizationStrategy() : new ReducingBalanceAmortizationStrategy();
            Rows = strategy.GenerateSchedule(Loan);
        }

        public LoanApplication Loan { get; }
        public List<LoanRepaymentSchedule> Rows { get; private set; }
        public decimal Principal => Loan.OutstandingPrincipal;
        public decimal Interest => Loan.OutstandingInterest;
        public bool IsSettled => Principal == 0 && Interest == 0;

        public LoanAccount Open() => new(Loan, Rows, _repayments, _allocations);

        public (decimal Interest, decimal Principal) Due(int number) =>
            Rows.Single(row => row.InstallmentNumber == number) is { ChargedOn: not null } row ? (row.InterestCharged, row.PrincipalDue) : default;

        public void Charge(DateOnly today, DateOnly? lockedThrough = null)
        {
            var account = Open();
            account.ChargeThrough(today, lockedThrough);
            Save(account);
        }

        public decimal Settlement(DateOnly today)
        {
            Charge(today);
            return Open().SettlementAmount(today);
        }

        public (decimal Interest, decimal Principal) Pay(DateOnly today, decimal amount)
        {
            var account = Open();
            account.ChargeThrough(today);
            var repayment = Repayment(today, amount);
            (repayment.InterestComponent, repayment.PrincipalComponent) = account.Pay(repayment.Id, amount, today);
            _repayments.Add(repayment);
            Save(account);
            return (repayment.InterestComponent, repayment.PrincipalComponent);
        }

        public void Recover(DateOnly today, decimal amount)
        {
            var account = Open();
            account.ChargeThrough(today);
            var repayment = Repayment(today, amount);
            account.Recover(repayment.Id, amount);
            repayment.PrincipalComponent = amount;
            _repayments.Add(repayment);
            Save(account);
        }

        /// <summary>From before instalments were kept: all principal, and no allocation.</summary>
        public void AddOldRepayment(DateOnly day, decimal amount)
        {
            var repayment = Repayment(day, amount);
            repayment.PrincipalComponent = amount;
            _repayments.Add(repayment);
            Loan.OutstandingPrincipal -= amount;
        }

        private LoanRepayment Repayment(DateOnly day, decimal amount)
        {
            var repayment = LoanRepayment.Create(Loan.TenantId, Loan.Id, "RCP", amount, 0, 0, 0, "clerk");
            repayment.PaymentDate = At(day);
            return repayment;
        }

        private void Save(LoanAccount account)
        {
            Rows = [.. account.Instalments];
            _allocations.AddRange(account.NewAllocations);
            (Loan.OutstandingPrincipal, Loan.OutstandingInterest) = (account.Principal, account.Interest);
        }

        private static DateTimeOffset At(DateOnly day) => new(day.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero);
    }
}
