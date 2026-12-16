using LS.Domain.Features.ControlPlane.Modules.Contracts.Repositories;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Persistence.Common.Repositories;
using LS.Persistence.Features.ControlPlane.DataContext;

namespace LS.Persistence.Features.ControlPlane.Modules.Repositories;

public sealed class ModuleCatalogueRepository(ControlPlaneDBContext context) : Repository<ModuleCatalogueEntry>(context), IModuleCatalogueRepository;
