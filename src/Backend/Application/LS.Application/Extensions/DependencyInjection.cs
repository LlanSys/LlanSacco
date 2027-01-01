using LS.Application.Features.Banking.Contracts.Implementations;
using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Application.Features.Banking.Reversals;
using LS.Application.Features.Loans.Contracts.Implementations;
using LS.Application.Features.Loans.Contracts.Interfaces;
using LS.Application.Behaviours;
using LS.Application.Configuration;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.Services;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Contracts.Implementations.Common;
using LS.Application.Features.HR.Departments.Contracts.Implementations;
using LS.Application.Features.HR.Departments.Contracts.Interfaces;
using LS.Application.Features.HR.Employees.Contracts.Implementations;
using LS.Application.Features.HR.Employees.Contracts.Interfaces;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Application.Features.Membership.Contracts.Implementations;
using LS.Domain.Features.HR.Payroll.Services;
using LS.Domain.Features.Loans.Contracts;
using LS.Application.Contracts.Interfaces.Loans;
using LS.Application.Features.CheckOff;
using LS.Application.Features.Loans.LoanAccounts;
using LS.Application.Features.Loans.Reversals;
using LS.Application.Features.Loans.Services;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace LS.Application.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        RegisterApplicationServices(services, configuration);
        return services;
    }

    private static void RegisterApplicationServices(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.Configure<MediatRSettings>(configuration.GetSection(MediatRSettings.SectionName));

        var mediatrSettings = configuration.GetSection(MediatRSettings.SectionName).Get<MediatRSettings>() ?? new MediatRSettings();
        var licenseKey = mediatrSettings.LicenseKey;

        if (string.IsNullOrWhiteSpace(licenseKey))
        {
            licenseKey = "your-community-license-key-here";
        }

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly());
            cfg.LicenseKey = licenseKey;
            cfg.AddOpenBehavior(typeof(ExceptionHandlingBehavior<,>));
            cfg.AddOpenBehavior(typeof(LoggingBehaviour<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.AddOpenBehavior(typeof(CachingBehavior<,>));
            cfg.AddOpenBehavior(typeof(CacheInvalidationBehavior<,>));

        });

        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly(), includeInternalTypes: true);


        services.AddScoped<IEmployeeNumberGenerator, EmployeeNumberGenerator>();
        services.AddScoped<IDepartmentDirectory, DepartmentDirectory>();
        services.AddScoped<LS.Application.Features.Shared.Branches.Contracts.Interfaces.IBranchDirectory, LS.Application.Features.Shared.Branches.Contracts.Implementations.BranchDirectory>();
        services.AddScoped<LS.Application.Features.Shared.Actors.Contracts.Interfaces.IActorNames, LS.Application.Features.Shared.Actors.Contracts.Implementations.ActorNames>();
        services.AddScoped<LS.Application.Features.Shared.Actors.Contracts.Interfaces.IActorPermissions, LS.Application.Features.Shared.Actors.Contracts.Implementations.ActorPermissions>();
        services.AddScoped<IMemberNumberGenerator, MemberNumberGenerator>();
        services.AddScoped<ICurrentMemberResolver, CurrentMemberResolver>();
        services.AddScoped<IMemberDirectory, MemberDirectory>();
        services.AddScoped<IMemberFundsQueries, MemberFundsQueries>();
        services.AddScoped<ICheckoffDepositTargets, CheckoffDepositTargets>();
        services.AddScoped<ILoanOwnershipQueries, LoanOwnershipQueries>();
        services.AddScoped<LS.Application.Features.Banking.Contracts.Interfaces.ISavingsClosureCheck, LS.Application.Features.Loans.Contracts.Implementations.OpenLoanSavingsClosureCheck>();
        services.AddScoped<IServiceManager, ServiceManager>();
        services.AddScoped<ILedgerService, LedgerService>();
        services.AddScoped<LS.Application.Features.Accounting.Contracts.Interfaces.IPostedJournals, PostedJournals>();
        services.AddScoped<LS.Application.Features.Banking.Ledger.PastTransactions>();
        services.AddBankingReversals();
        services.AddLoanAccounts();
        services.AddLoanReversals();
        services.AddScoped<LS.Application.Features.CheckOff.Services.CheckoffLineChecks>();
        services.AddCheckoffReversals();
        services.AddScoped<LS.Application.Features.Accounting.Contracts.Interfaces.ILedgerSurplus, LedgerSurplusReader>();
        services.AddScoped<LS.Application.Features.Accounting.Contracts.Interfaces.ILedgerPosition, LedgerPositionReader>();
        services.AddScoped<LS.Application.Features.Banking.Dividends.DividendRules>();
        services.AddScoped<LedgerLocks>();
        services.AddScoped<LS.Application.Features.Accounting.Contracts.Interfaces.ILedgerLocks>(sp => sp.GetRequiredService<LedgerLocks>());
        services.AddScoped<LS.Application.Features.Accounting.Contracts.Interfaces.IFinancialCalendar, LS.Application.Features.Banking.Ledger.BankingFinancialCalendar>();
        services.AddScoped<LS.Application.Features.Accounting.Contracts.Interfaces.ILedgerLockCheck, LS.Application.Features.Banking.Ledger.SavingsInterestLockCheck>();
        services.AddScoped<LS.Application.Features.Accounting.Contracts.Interfaces.ISubledgerBalances, LS.Application.Features.Banking.Ledger.BankingSubledgerBalances>();
        services.AddScoped<LS.Application.Features.Accounting.Contracts.Interfaces.ISubledgerBalances, LS.Application.Features.Loans.LoanProducts.LoanSubledgerBalances>();
        services.AddScoped<LS.Application.Features.Accounting.Contracts.Interfaces.ISubledgerBalances, LS.Application.Features.CheckOff.Ledger.CheckOffSubledgerBalances>();
        services.AddSingleton<LS.Application.Features.Accounting.Contracts.Interfaces.ILedgerSubjects, LS.Application.Features.CheckOff.Ledger.CheckOffLedgerSubjects>();
        services.AddSingleton<LS.Application.Features.Accounting.Contracts.Interfaces.IStartingAccounts, LS.Application.Features.CheckOff.Ledger.CheckOffStartingAccounts>();
        services.AddSingleton<LS.Application.Features.Accounting.Contracts.Interfaces.ILedgerEventReissuer, LS.Application.Features.Loans.LoanLedgerEvents>();
        services.AddSingleton<LedgerSubjectCatalog>();
        services.AddSingleton<LS.Application.Features.Accounting.Contracts.Interfaces.ILedgerSubjects, LS.Application.Features.Loans.LoanProducts.LoanLedgerSubjects>();
        services.AddScoped<LS.Application.Features.Accounting.Contracts.Interfaces.ILedgerSubjectItems, LS.Application.Features.Loans.LoanProducts.LoanLedgerSubjectItems>();
        services.AddSingleton<LS.Application.Features.Accounting.Contracts.Interfaces.ILedgerSubjects, LS.Application.Features.Banking.Ledger.BankingLedgerSubjects>();
        services.AddScoped<LS.Application.Features.Accounting.Contracts.Interfaces.ILedgerSubjectItems, LS.Application.Features.Banking.Ledger.BankingLedgerSubjectItems>();
        services.AddSingleton<LS.Application.Features.Accounting.Contracts.Interfaces.IStartingAccounts, LS.Application.Features.Banking.Ledger.BankingStartingAccounts>();
        services.AddSingleton<LS.Application.Features.Accounting.Contracts.Interfaces.IStartingAccounts, LS.Application.Features.Loans.LoanProducts.LoanStartingAccounts>();
        services.AddScoped<LS.Application.Contracts.Interfaces.Common.IWorkspaceSetup, LS.Application.Features.Shared.Branches.BranchesSetup>();
        services.AddScoped<LS.Application.Contracts.Interfaces.Common.IWorkspaceSetup, ChartOfAccountsSetup>();
        services.AddScoped<LS.Application.Contracts.Interfaces.Common.IWorkspaceSetup, JournalApprovalPolicySetup>();
        // Setups run in this order: loan products need the chart of accounts first.
        services.AddScoped<LS.Application.Contracts.Interfaces.Common.IWorkspaceSetup, LS.Application.Features.Loans.LoanProducts.LoanProductLedgerSetup>();
        services.AddScoped<LS.Application.Features.Accounting.Contracts.Interfaces.ILedgerAccountLinks, LedgerAccountLinks>();
        services.AddScoped<IKenyaTaxCalculatorService, KenyaTaxCalculatorService>();
        services.AddScoped<ICreditScoringService, TraditionalSaccoScoringEngine>();
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.AddTransient<IAmortizationStrategy, StraightLineAmortizationStrategy>();
        services.AddTransient<IAmortizationStrategy, ReducingBalanceAmortizationStrategy>();

    }
}
