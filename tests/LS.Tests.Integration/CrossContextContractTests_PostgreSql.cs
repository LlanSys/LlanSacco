using LS.Tests.Integration.TestFixtures;

namespace LS.Tests.Integration;

public sealed class CrossContextContractTests_PostgreSql(PostgreSqlDbFixture fixture) : CrossContextContractTests<PostgreSqlDbFixture>(fixture);
