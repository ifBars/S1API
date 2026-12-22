using System.Reflection;
using S1API.Internal.Patches;
using S1API.Internal.Products;

namespace S1API.Tests.Products;

public sealed class CustomProductManifestRuntimeContractTests
{
    [Fact]
    public void ClientManifestDeadlineStartsOnlyForFirstHeldPlayerData()
    {
        Assert.True(CustomProductManifestRuntime.ShouldStartClientManifestDeadline(
            authorized: false,
            currentDeadline: DateTime.MaxValue));
        Assert.False(CustomProductManifestRuntime.ShouldStartClientManifestDeadline(
            authorized: false,
            currentDeadline: DateTime.UtcNow));
        Assert.False(CustomProductManifestRuntime.ShouldStartClientManifestDeadline(
            authorized: true,
            currentDeadline: DateTime.MaxValue));
    }

    [Fact]
    public void QueuedManifestExemptsClientFromMissingManifestTimeout()
    {
        DateTime deadline = DateTime.UtcNow;

        Assert.False(CustomProductManifestRuntime.ShouldRejectClientForMissingManifest(
            isWaiting: true,
            manifestReceived: true,
            now: deadline,
            deadline: deadline));
        Assert.True(CustomProductManifestRuntime.ShouldRejectClientForMissingManifest(
            isWaiting: true,
            manifestReceived: false,
            now: deadline,
            deadline: deadline));
    }

    // DedicatedServerMod starts transports itself, so a transport start is the only signal both join flows share.
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    public void ClientTransportOpensASessionOnlyForAnUnopenedRemoteJoin(
        bool sessionActive,
        bool isServer,
        bool expected)
    {
        Assert.Equal(
            expected,
            CustomProductManifestRuntime.ShouldOpenClientSession(sessionActive, isServer));
    }

    // IL2CPP inlines RequestPlayerData_Server and its writer, so only the receiving side can hold the data.
    [Fact]
    public void ClientHoldsPlayerDataWhereItArrives()
    {
        MethodBase target = CustomProductManifestPlayerPatches.ReceivePlayerDataPatch.TargetMethod();

        Assert.StartsWith("RpcLogic___SetPlayerData_Client_", target.Name);
        Assert.Equal(
            new[] { "NetworkConnection", "FullPlayerData" },
            target.GetParameters().Select(parameter => parameter.ParameterType.Name));
    }

    [Fact]
    public void EmptyManifestDoesNotRequireValidation()
    {
        Assert.False(CustomProductManifestRuntime.RequiresValidation(
            new CustomProductManifestData()));
    }

    [Fact]
    public void DescriptorBackedProductRequiresValidation()
    {
        var manifest = new CustomProductManifestData
        {
            Entries = [new CustomProductManifestEntryData()]
        };

        Assert.True(CustomProductManifestRuntime.RequiresValidation(manifest));
    }

    [Fact]
    public void MixingOnlyManifestRequiresValidation()
    {
        var manifest = new CustomProductManifestData
        {
            MixingProfiles =
                [new CustomProductMixingProfileManifestEntryData()]
        };

        Assert.True(CustomProductManifestRuntime.RequiresValidation(manifest));
    }
}
