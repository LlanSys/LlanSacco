using LS.Application.Features.HR.Departments.Contracts.Implementations;
using LS.Domain.Features.HR.Contracts;
using LS.Domain.Features.HR.Departments.Contracts.Repositories;
using LS.Domain.Features.HR.Departments.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.HR.DataContext;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using System;
using System.Threading.Tasks;
using Xunit;

namespace LS.Tests.Integration;

public abstract class HrTenantIsolationTests<TFixture> : IClassFixture<TFixture> where TFixture : DbFixture
{
    private readonly DbContextOptions<HrDBContext> _options;
    private readonly TFixture _fixture;

    protected HrTenantIsolationTests(TFixture fixture)
    {
        _fixture = fixture;

        var builder = new DbContextOptionsBuilder<HrDBContext>();

        builder.UseNpgsql(fixture.GetConnectionString());

        _options = builder.Options;
    }

    private class TestTenantProvider : ICurrentTenantProvider
    {
        public Guid TenantId { get; set; }
    }

    private class TestActorProvider : ICurrentActorProvider
    {
        public string ActorId => "TestActor";
    }

    [Fact]
    [Trait("TenantIsolation", nameof(HrDBContext))]
    public async Task Query_ShouldOnlyReturnDataForCurrentTenant()
    {
        // Arrange
        var tenant1 = Guid.CreateVersion7();
        var tenant2 = Guid.CreateVersion7();

        var tenantProvider = new TestTenantProvider { TenantId = tenant1 };
        var actorProvider = new TestActorProvider();

        // Seed data acting as tenant 1
        using (var context = new HrDBContext(_options, tenantProvider, actorProvider))
        {
            await context.Database.EnsureCreatedAsync();

            var dept1 = Department.Create("DEPT1", "Department 1", "Desc 1", "test");
            context.Departments.Add(dept1);
            await context.SaveChangesAsync();
        }

        // Seed data acting as tenant 2
        tenantProvider.TenantId = tenant2;

        using (var context = new HrDBContext(_options, tenantProvider, actorProvider))
        {
            var dept2 = Department.Create("DEPT2", "Department 2", "Desc 2", "test");
            context.Departments.Add(dept2);
            await context.SaveChangesAsync();
        }

        // Act - Query as tenant 1
        tenantProvider.TenantId = tenant1;

        using (var context = new HrDBContext(_options, tenantProvider, actorProvider))
        {
            var items = await context.Departments.ToListAsync();

            // Assert
            Assert.Contains(items, i => i.Code == "DEPT1");
            Assert.DoesNotContain(items, i => i.Code == "DEPT2");
        }

        // Act - Query as tenant 2
        tenantProvider.TenantId = tenant2;

        using (var context = new HrDBContext(_options, tenantProvider, actorProvider))
        {
            var items = await context.Departments.ToListAsync();

            // Assert
            Assert.Contains(items, i => i.Code == "DEPT2");
            Assert.DoesNotContain(items, i => i.Code == "DEPT1");
        }
    }

    [Fact]
    [Trait("TenantIsolation", nameof(HrDBContext))]
    public async Task DepartmentDirectory_ShouldReturnCurrentTenantNamesIncludingInactive()
    {
        var tenant1 = Guid.CreateVersion7();
        var tenant2 = Guid.CreateVersion7();
        var tenantProvider = new TestTenantProvider { TenantId = tenant1 };
        var actorProvider = new TestActorProvider();
        Department active;
        Department inactive;
        Department otherTenant;

        using (var context = new HrDBContext(_options, tenantProvider, actorProvider))
        {
            await context.Database.EnsureCreatedAsync();
            active = Department.Create("DIRACT", "Finance", "Desc", "test");
            inactive = Department.Create("DIRINACT", "Archive", "Desc", "test");
            inactive.Update("DIRINACT", "Archive", "Desc", isActive: false, "test");
            context.Departments.AddRange(active, inactive);
            await context.SaveChangesAsync();
        }

        tenantProvider.TenantId = tenant2;

        using (var context = new HrDBContext(_options, tenantProvider, actorProvider))
        {
            otherTenant = Department.Create("DIROTHER", "Other tenant", "Desc", "test");
            context.Departments.Add(otherTenant);
            await context.SaveChangesAsync();
        }

        tenantProvider.TenantId = tenant1;

        using (var context = new HrDBContext(_options, tenantProvider, actorProvider))
        {
            var services = new ServiceCollection().AddSingleton(context).BuildServiceProvider();
            var repositoryType = typeof(HrDBContext).Assembly.GetTypes()
                .Single(type => type.IsClass && !type.IsAbstract && typeof(IDepartmentRepository).IsAssignableFrom(type));

            var unitOfWork = Substitute.For<IHrUnitOfWork>();
            unitOfWork.DepartmentRepository.Returns((IDepartmentRepository)ActivatorUtilities.CreateInstance(services, repositoryType));

            var names = await new DepartmentDirectory(unitOfWork).GetNamesAsync(
                [active.Id, inactive.Id, otherTenant.Id, Guid.CreateVersion7()], default);

            Assert.Equal(2, names.Count);
            Assert.Equal("Finance", names[active.Id]);
            Assert.Equal("Archive", names[inactive.Id]);
        }
    }
}
