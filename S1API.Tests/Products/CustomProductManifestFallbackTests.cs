using System;
using System.Linq;
using S1API.Internal.Products;
using Xunit.Abstractions;

namespace S1API.Tests.Products;

public sealed class CustomProductManifestFallbackTests
{
    private readonly ITestOutputHelper _output;

    public CustomProductManifestFallbackTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void FallbackDescriptorsSurviveSerializationAndValidation()
    {
        CustomProductManifestData manifest = CreateManifest(3);

        string payload = manifest.Serialize(new string('a', 32));

        Assert.True(CustomProductManifestData.TryDeserialize(
                payload,
                out CustomProductManifestData received,
                out string failure),
            failure);
        Assert.Equal(
            manifest.FallbackDescriptors.Select(descriptor => descriptor.ProductId),
            received.FallbackDescriptors.Select(descriptor => descriptor.ProductId));
        Assert.Equal(manifest.CompatibilityHash, received.CompatibilityHash);
    }

    [Fact]
    public void EmptyFallbackDescriptorsAreOmittedFromThePayload()
    {
        CustomProductManifestData manifest = CreateManifest(0);

        string payload = manifest.Serialize(new string('a', 32));

        Assert.DoesNotContain("FallbackDescriptors", payload, StringComparison.Ordinal);
        Assert.True(CustomProductManifestData.TryDeserialize(
                payload,
                out CustomProductManifestData received,
                out string failure),
            failure);
        Assert.Empty(received.FallbackDescriptors);
    }

    [Fact]
    public void RuntimeFallbackMarkerIsNeverSerialized()
    {
        CustomProductManifestData manifest = CreateManifest(1);

        string payload = manifest.Serialize(new string('a', 32));

        Assert.DoesNotContain("RestoredAsFallback", payload, StringComparison.Ordinal);
    }

    [Fact]
    public void ManifestRejectsDuplicateFallbackDescriptors()
    {
        CustomProductManifestData manifest = CreateManifest(1);
        manifest.SessionId = new string('a', 32);
        manifest.FallbackDescriptors = new[]
        {
            manifest.FallbackDescriptors[0],
            CreateDescriptor(manifest.FallbackDescriptors[0].ProductId.ToUpperInvariant())
        };

        Assert.False(CustomProductManifestData.TryValidate(manifest, out string failure));
        Assert.Contains("fallback descriptor", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void ManifestRejectsGeneratedMixesInTheFallbackList()
    {
        CustomProductManifestData manifest = CreateManifest(1);
        manifest.SessionId = new string('a', 32);
        manifest.FallbackDescriptors[0].IsGeneratedMix = true;

        Assert.False(CustomProductManifestData.TryValidate(manifest, out string failure));
        Assert.Contains("fallback descriptor", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void ManifestRejectsNullFallbackList()
    {
        CustomProductManifestData manifest = CreateManifest(0);
        manifest.SessionId = new string('a', 32);
        manifest.FallbackDescriptors = null!;

        Assert.False(CustomProductManifestData.TryValidate(manifest, out string failure));
        Assert.Contains("entry count", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void SixtyTwoFallbackProductsFitTheManifestPayload()
    {
        // A host save from a reported co-op case restored 62 products of five removed
        // content mods through the fallback. That manifest must stay sendable.
        CustomProductManifestData manifest = CreateManifest(62);

        string payload = manifest.Serialize(new string('a', 32));

        Assert.True(CustomProductManifestData.TryDeserialize(
                payload,
                out CustomProductManifestData received,
                out string failure),
            failure);
        Assert.Equal(62, received.FallbackDescriptors.Length);
        _output.WriteLine("62 fallback products: payload " + payload.Length + " chars");
    }

    private static CustomProductManifestData CreateManifest(int fallbackCount)
    {
        CustomProductSaveDescriptorData[] descriptors = Enumerable.Range(0, fallbackCount)
            .Select(index => CreateDescriptor(
                "woodstudios.edibleskitchen:products/cherry-bomb-gummies-" + index.ToString("D2")))
            .ToArray();
        CustomProductManifestEntryData[] entries = descriptors
            .Select(CreateEntry)
            .OrderBy(entry => entry.ProductId, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var manifest = new CustomProductManifestData
        {
            Entries = entries,
            FallbackDescriptors = descriptors
        };
        manifest.CompatibilityHash = CustomProductManifestData.ComputeManifestHash(
            manifest.Entries,
            manifest.MixingProfiles);
        return manifest;
    }

    private static CustomProductManifestEntryData CreateEntry(
        CustomProductSaveDescriptorData descriptor)
    {
        return new CustomProductManifestEntryData
        {
            ProductId = descriptor.ProductId,
            OwnerId = descriptor.OwnerId,
            ProductKindId = descriptor.ProductKindId,
            CompatibilityDrugType = descriptor.CompatibilityDrugType,
            DescriptorFormatVersion = 1,
            ProviderId = null,
            ProviderVersion = 0,
            ProviderAvailable = true,
            RepresentationTemplateId = descriptor.RepresentationTemplateId,
            PresentationProfileId = string.Empty,
            ConsumptionProfileProviderId = string.Empty,
            ConsumptionProfileProviderVersion = 0,
            PackagingIds = new[] { "baggie" },
            CompatibilityHash = new string('b', 64)
        };
    }

    private static CustomProductSaveDescriptorData CreateDescriptor(string productId)
    {
        return new CustomProductSaveDescriptorData
        {
            ProductId = productId,
            OwnerId = "woodstudios.edibleskitchen",
            ProductName = "Cherry Bomb Gummies",
            Description = "Chewy cherry gummies infused with a heavy dose. Sweet on the way in, " +
                          "a slow burn after. Customers keep coming back for another bag.",
            InitialPrice = 45f,
            LegalStatus = 1,
            BaseAddictiveness = 0.3f,
            DefaultQuality = 2,
            ProductKindId = "woodstudios.edibleskitchen:gummies",
            CompatibilityDrugType = 0,
            RepresentationTemplateId = "ogkush",
            PlayerEffectDurationSeconds = 180,
            NpcEffectDurationSeconds = 240,
            PropertyIds = new[] { "calming", "munchies", "euphoric", "sedating" },
            PackagingIds = new[] { "ek_box", "baggie" },
            ProviderId = null,
            ProviderVersion = 0,
            ProviderData = string.Empty,
            RestoredAsFallback = true
        };
    }
}
