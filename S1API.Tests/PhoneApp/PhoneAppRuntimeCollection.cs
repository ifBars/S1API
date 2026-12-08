namespace S1API.Tests.PhoneApp;

/// <summary>
/// Tests that touch the process-wide runtime phone app registry must not run in parallel.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PhoneAppRuntimeCollection
{
    public const string Name = "PhoneAppRuntime";
}
