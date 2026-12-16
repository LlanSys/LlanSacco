using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Shared.Contracts.Repositories;

namespace LS.Domain.Features.ControlPlane.Modules.Contracts.Repositories;

public interface IModuleCatalogueRepository : IRepository<ModuleCatalogueEntry>;
