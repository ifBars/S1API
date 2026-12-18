using S1API.Internal.Abstraction;
using S1API.Internal.Patches;
using S1API.Saveables;

namespace S1API.Tests.Saveables;

[CollectionDefinition(SaveableLoadCollection.Name, DisableParallelization = true)]
public sealed class SaveableLoadCollection
{
    public const string Name = "SaveableLoad";
}

[Collection(SaveableLoadCollection.Name)]
public sealed class SaveableLoadIsolationTests : IDisposable
{
    private const string TruncatedJson = "{\"Count\": 4, \"Na";

    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "S1API.Tests",
        nameof(SaveableLoadIsolationTests),
        Guid.NewGuid().ToString("N"));

    private readonly List<string> _errors = new();

    public SaveableLoadIsolationTests()
    {
        Directory.CreateDirectory(_root);
        Saveable.LoadErrorSinkForTesting = _errors.Add;
    }

    public void Dispose()
    {
        Saveable.LoadErrorSinkForTesting = null;
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void CorruptFieldKeepsDefaultAndOtherFieldsAndOnLoadedStillRun()
    {
        string folder = Directory.CreateDirectory(Path.Combine(_root, nameof(TwoFieldData))).FullName;
        string brokenPath = Path.Combine(folder, "first.json");
        File.WriteAllText(brokenPath, TruncatedJson);
        File.WriteAllText(Path.Combine(folder, "second.json"), "{\"Count\": 9, \"Name\": \"ok\"}");

        var data = new TwoFieldData();
        data.LoadInternal(folder);

        Assert.Equal(TwoFieldData.DefaultFirst.Count, data.First.Count);
        Assert.Equal(9, data.Second.Count);
        Assert.Equal("ok", data.Second.Name);
        Assert.Equal(1, data.LoadedCalls);
        Assert.Equal(TruncatedJson, File.ReadAllText(brokenPath + Saveable.UnreadableFileBackupSuffix));
        Assert.Equal(TruncatedJson, File.ReadAllText(brokenPath));
        string error = Assert.Single(_errors);
        Assert.Contains("'_first'", error);
        Assert.Contains(typeof(TwoFieldData).FullName!, error);
        Assert.Contains(brokenPath, error);
    }

    [Fact]
    public void BrokenSaveableFileDoesNotStopLaterSaveables()
    {
        string brokenFolder = Directory.CreateDirectory(Path.Combine(_root, nameof(BrokenData))).FullName;
        File.WriteAllText(Path.Combine(brokenFolder, "value.json"), TruncatedJson);
        string healthyFolder = Directory.CreateDirectory(Path.Combine(_root, nameof(HealthyData))).FullName;
        File.WriteAllText(Path.Combine(healthyFolder, "value.json"), "{\"Count\": 5, \"Name\": \"b\"}");

        var broken = new BrokenData();
        var healthy = new HealthyData();
        var created = new List<Saveable>();

        GenericSaveablesPatches.LoadSaveables(
            new Saveable[] { broken, healthy },
            SaveableLoadOrder.AfterBaseGame,
            _root,
            created.Add);

        Assert.Equal(1, broken.LoadedCalls);
        Assert.Equal(0, broken.Value.Count);
        Assert.Equal(1, healthy.LoadedCalls);
        Assert.Equal(5, healthy.Value.Count);
        Assert.Empty(created);
        string error = Assert.Single(_errors);
        Assert.Contains(Path.Combine(brokenFolder, "value.json"), error);
    }

    [Fact]
    public void ThrowingSaveableDoesNotStopLaterSaveables()
    {
        Directory.CreateDirectory(Path.Combine(_root, nameof(ThrowingData)));
        string healthyFolder = Directory.CreateDirectory(Path.Combine(_root, nameof(HealthyData))).FullName;
        File.WriteAllText(Path.Combine(healthyFolder, "value.json"), "{\"Count\": 6, \"Name\": \"b\"}");

        var throwing = new ThrowingData();
        var healthy = new HealthyData();
        var missingFolder = new MissingFolderData();
        var created = new List<Saveable>();

        GenericSaveablesPatches.LoadSaveables(
            new Saveable[] { throwing, healthy, missingFolder },
            SaveableLoadOrder.AfterBaseGame,
            _root,
            created.Add);

        Assert.Equal(1, throwing.LoadedCalls);
        Assert.Equal(6, healthy.Value.Count);
        Assert.Equal(new Saveable[] { missingFolder }, created);
        string error = Assert.Single(_errors);
        Assert.Contains(typeof(ThrowingData).FullName!, error);
        Assert.Contains("OnLoaded failure from a mod.", error);
    }

    [Fact]
    public void ThrowingLoadOrderDoesNotStopLaterSaveables()
    {
        string healthyFolder = Directory.CreateDirectory(Path.Combine(_root, nameof(HealthyData))).FullName;
        File.WriteAllText(Path.Combine(healthyFolder, "value.json"), "{\"Count\": 8, \"Name\": \"c\"}");

        var healthy = new HealthyData();
        var created = new List<Saveable>();

        GenericSaveablesPatches.LoadSaveables(
            new Saveable[] { new ThrowingLoadOrderData(), healthy },
            SaveableLoadOrder.AfterBaseGame,
            _root,
            created.Add);

        Assert.Equal(8, healthy.Value.Count);
        Assert.Empty(created);
        string error = Assert.Single(_errors);
        Assert.Contains(typeof(ThrowingLoadOrderData).FullName!, error);
    }

    [Fact]
    public void LoadSaveablesSkipsOtherLoadOrder()
    {
        Directory.CreateDirectory(Path.Combine(_root, nameof(HealthyData)));
        var healthy = new HealthyData();
        var created = new List<Saveable>();

        GenericSaveablesPatches.LoadSaveables(
            new Saveable[] { healthy },
            SaveableLoadOrder.BeforeBaseGame,
            _root,
            created.Add);

        Assert.Equal(0, healthy.LoadedCalls);
        Assert.Empty(created);
    }

    public sealed class Payload
    {
        public int Count;
        public string? Name;
    }

    private abstract class CountingData : Saveable
    {
        internal int LoadedCalls { get; private set; }

        protected override void OnLoaded() => LoadedCalls++;
    }

    private sealed class TwoFieldData : CountingData
    {
        internal static readonly Payload DefaultFirst = new Payload { Count = -1, Name = "default" };

        [SaveableField("first")]
        private Payload _first = DefaultFirst;

        [SaveableField("second")]
        private Payload _second = new Payload();

        internal Payload First => _first;

        internal Payload Second => _second;
    }

    private sealed class BrokenData : CountingData
    {
        [SaveableField("value")]
        private Payload _value = new Payload();

        internal Payload Value => _value;
    }

    private sealed class HealthyData : CountingData
    {
        [SaveableField("value")]
        private Payload _value = new Payload();

        internal Payload Value => _value;
    }

    private sealed class ThrowingData : Saveable
    {
        internal int LoadedCalls { get; private set; }

        protected override void OnLoaded()
        {
            LoadedCalls++;
            throw new InvalidOperationException("OnLoaded failure from a mod.");
        }
    }

    private sealed class ThrowingLoadOrderData : Saveable
    {
        public override SaveableLoadOrder LoadOrder => throw new InvalidOperationException("LoadOrder failure from a mod.");
    }

    private sealed class MissingFolderData : Saveable
    {
    }
}
