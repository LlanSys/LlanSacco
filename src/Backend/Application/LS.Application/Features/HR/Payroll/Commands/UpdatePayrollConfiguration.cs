using LS.Domain.Features.HR.Contracts;
using LS.Domain.Features.HR.Payroll.Entities;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.HR.Payroll.Dtos;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.HR.Payroll.Commands;

public record UpdatePayrollConfigurationCommand(
    decimal NssfTier1Limit,
    decimal NssfTier2Limit,
    decimal NssfRate,
    decimal ShifRate,
    decimal HousingLevyRate,
    decimal PersonalReliefAmount,
    List<PayeTaxBandResponse> PayeTaxBands,
    string UpdatedBy) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal class UpdatePayrollConfigurationCommandHandler(IHrUnitOfWork unitOfWork) : IRequestHandler<UpdatePayrollConfigurationCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(UpdatePayrollConfigurationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.PayrollStatutoryConfigurationRepository;
        var configurationId = await repository.FirstOrDefaultAsync(
            query => query.OrderByDescending(item => item.EffectiveDate).Select(item => (Guid?)item.Id), cancellationToken);

        var config = configurationId is Guid id
            ? await repository.FindByIdAsync(id, cancellationToken)
            : null;

        if (config == null)
        {
            // Seed a new one
            config = PayrollStatutoryConfiguration.Create(
                DateTimeOffset.UtcNow,
                request.NssfTier1Limit,
                request.NssfTier2Limit,
                request.NssfRate,
                request.ShifRate,
                request.HousingLevyRate,
                request.PersonalReliefAmount,
                request.UpdatedBy);

            foreach (var band in request.PayeTaxBands)
            {
                config.AddOrUpdatePayeTaxBand(band.LowerLimit, band.UpperLimit, band.Rate);
            }

            await repository.CreateAsync(config, cancellationToken);
        }
        else
        {
            // Update existing
            config.Update(
                DateTimeOffset.UtcNow,
                request.NssfTier1Limit,
                request.NssfTier2Limit,
                request.NssfRate,
                request.ShifRate,
                request.HousingLevyRate,
                request.PersonalReliefAmount,
                request.UpdatedBy);

            // Synchronize bands
            var existingBands = config.PayeTaxBands.ToList();

            // Remove bands that are no longer there
            foreach (var existing in existingBands)
            {
                if (!request.PayeTaxBands.Any(x => x.LowerLimit == existing.LowerLimit))
                {
                    config.RemovePayeTaxBand(existing.Id, request.UpdatedBy);
                }
            }

            // Add or update passed bands
            foreach (var band in request.PayeTaxBands)
            {
                config.AddOrUpdatePayeTaxBand(band.LowerLimit, band.UpperLimit, band.Rate);
            }

        }

        await unitOfWork.CompleteAsync(cancellationToken);

        return new AppResponse<Guid>(config.Id);
    }
}
