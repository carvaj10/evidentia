namespace Evidentia.IntegrationTests.Infrastructure;

// The only collection: every test class of every module shares one EvidentiaApiFactory.
[CollectionDefinition(Name)]
public sealed class IntegrationCollection : ICollectionFixture<EvidentiaApiFactory>
{
    public const string Name = "Integration";
}
