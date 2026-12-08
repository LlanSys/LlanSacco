using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting;

namespace LS.Tests.Unit.Features.Accounting;

public sealed class StartingAccountsTests
{
    [Fact]
    public void No_two_starting_accounts_share_a_code()
    {
        var features = typeof(IStartingAccounts).Assembly.GetTypes()
            .Where(type => type.IsClass && type.IsAssignableTo(typeof(IStartingAccounts)))
            .Select(type => (IStartingAccounts)Activator.CreateInstance(type)!)
            .ToList();

        Assert.NotEmpty(features);
        var codes = StandardChartOfAccounts.Accounts.Concat(features.SelectMany(feature => feature.Accounts)).Select(account => account.Code).ToList();
        Assert.Equal(codes.Count, codes.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Accounting_only_supplies_accounts_any_organization_needs()
    {
        Assert.DoesNotContain(
            StandardChartOfAccounts.Accounts,
            account => new[] { "member", "sacco", "sasra" }.Any(word =>
                $"{account.Name} {account.Description}".Contains(word, StringComparison.OrdinalIgnoreCase)));
    }
}
