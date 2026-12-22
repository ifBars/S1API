using System.Reflection;
using S1API.Internal.Abstraction;
using S1API.Internal.Utils;
using S1API.Saveables;

namespace S1API.Tests.Saveables;

public sealed class SaveableFieldRoundTripTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(),
        "S1API.Tests",
        nameof(SaveableFieldRoundTripTests),
        Guid.NewGuid().ToString("N"));

    public SaveableFieldRoundTripTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void BaseClassFieldsRoundTripThroughFolderSaveAndLoad()
    {
        var saved = new DerivedData();
        saved.SetValues(privateBase: 7, protectedBase: "kept", derived: 3);
        var keptFiles = new List<string>();

        saved.WriteSaveableFields(_folder, keptFiles.Add);

        Assert.Equal(
            new[] { "derived.json", "private-base.json", "protected-base.json" },
            keptFiles.OrderBy(name => name, StringComparer.Ordinal));

        var loaded = new DerivedData();
        loaded.LoadInternal(_folder);

        Assert.Equal(7, loaded.PrivateBase);
        Assert.Equal("kept", loaded.ProtectedBase);
        Assert.Equal(3, loaded.Derived);
        Assert.Equal(1, loaded.LoadedCalls);
    }

#if MONOMELON
    [Fact]
    public void SaveInternalReportsEachBaseClassFileOnceAndRunsOnSaved()
    {
        var saved = new DerivedData();
        saved.SetValues(privateBase: 1, protectedBase: "x", derived: 2);
        var extraSaveables = new List<string>();

        saved.SaveInternal(_folder, ref extraSaveables);

        Assert.Equal(3, extraSaveables.Count);
        Assert.Equal(3, extraSaveables.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(1, saved.SavedCalls);
    }
#endif

    [Fact]
    public void GetAllFieldsReturnsInheritedFieldsOnceByDeclaringType()
    {
        FieldInfo[] fields = ReflectionUtils.GetAllFields(
            typeof(DerivedData),
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        Assert.Single(fields, field => field.Name == "_privateBase");
        FieldInfo protectedField = Assert.Single(fields, field => field.Name == "_protectedBase");
        Assert.Equal(typeof(BaseData), protectedField.DeclaringType);
    }

    private abstract class BaseData : Saveable
    {
        [SaveableField("private-base")]
        private int _privateBase;

        [SaveableField("protected-base")]
        protected string? _protectedBase;

        internal int PrivateBase => _privateBase;

        internal string? ProtectedBase => _protectedBase;

        internal int LoadedCalls { get; private set; }

        internal int SavedCalls { get; private set; }

        protected void SetBaseValues(int privateBase, string protectedBase)
        {
            _privateBase = privateBase;
            _protectedBase = protectedBase;
        }

        protected override void OnLoaded() => LoadedCalls++;

        protected override void OnSaved() => SavedCalls++;
    }

    private sealed class DerivedData : BaseData
    {
        [SaveableField("derived")]
        private int _derived;

        internal int Derived => _derived;

        internal void SetValues(int privateBase, string protectedBase, int derived)
        {
            SetBaseValues(privateBase, protectedBase);
            _derived = derived;
        }
    }
}
