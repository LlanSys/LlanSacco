namespace LS.Tests.Architecture.Features.BoundaryProbe
{
    /// <summary>
    /// Uses namespaces that only share a prefix with IAM and HR (IAMX, HRX). The boundary rules match whole
    /// namespaces, so they must not report it.
    /// </summary>
    internal static class SiblingNamespaceProbe
    {
        internal static object[] Create() =>
        [
            new LS.Domain.Features.IAMX.Users.Entities.SiblingEntity(),
            new LS.Persistence.Features.IAMX.SiblingStore(),
            new LS.Infrastructure.Features.IAMX.SiblingService(),
            new LS.Domain.Features.HRX.SiblingEntity(),
            new LS.Persistence.Features.HRX.SiblingStore()
        ];
    }
}

namespace LS.Domain.Features.IAMX.Users.Entities
{
    internal sealed class SiblingEntity;
}

namespace LS.Persistence.Features.IAMX
{
    internal sealed class SiblingStore;
}

namespace LS.Infrastructure.Features.IAMX
{
    internal sealed class SiblingService;
}

namespace LS.Domain.Features.HRX
{
    internal sealed class SiblingEntity;
}

namespace LS.Persistence.Features.HRX
{
    internal sealed class SiblingStore;
}
