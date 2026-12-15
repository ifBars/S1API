namespace S1API.Tests.PhoneApp;

/// <summary>
/// Tests that touch the process-wide phone app registry must not run in parallel.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PhoneAppRegistryCollection
{
    public const string Name = "PhoneAppRegistry";
}
