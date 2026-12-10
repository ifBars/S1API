using System.Reflection;
using S1API.Internal.Abstraction;
using S1API.Internal.PhoneApps;
using PhoneAppBase = S1API.PhoneApp.PhoneApp;

namespace S1API.Tests.PhoneApp;

[Collection(PhoneAppRegistryCollection.Name)]
public sealed class PhoneAppRegistrationTests : IDisposable
{
    private readonly List<string> _errors = new();

    public PhoneAppRegistrationTests()
    {
        PhoneAppRegistry.ResetForTesting();
        // Only the level is kept: a swallowed failure in Unregister shows up as an error entry.
        PhoneAppRegistry.LogSinkForTesting = (level, _) =>
        {
            if (level == "error") _errors.Add(level);
        };
    }

    public void Dispose() => PhoneAppRegistry.ResetForTesting();

    private sealed class RuntimeApp : PhoneAppBase
    {
        private readonly string _name;
        public RuntimeApp(string name) => _name = name;
        public int CreatedCount { get; private set; }
        public int DestroyedCount { get; private set; }
        protected override string AppName => _name;
        protected override string AppTitle => _name;
        protected override string IconLabel => _name;
        protected override string IconFileName => "";
        protected override void OnCreated() => CreatedCount++;
        protected override void OnCreatedUI(UnityEngine.GameObject container) { }

        // Counts the pairing with OnCreated. The base cleanup compares Unity objects, which the IL2CPP test host
        // cannot do, so the override sets the flag the registry reads and skips the rest.
        protected override void OnDestroyed()
        {
            DestroyedCount++;
            typeof(PhoneAppBase).GetField("_isDestroying", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(this, true);
        }
    }

    /// <summary>Marks an app as built the way a home screen build does, without a home screen.</summary>
    private static void SimulateBuild(RuntimeApp app) => app.BeginBuild();

    [Fact]
    public void RegisterWithoutHomeScreenWaits()
    {
        var app = new RuntimeApp("probe");
        PhoneAppBase.Register(app);

        Assert.True(PhoneAppRegistry.IsRegistered(app));
        Assert.Equal(1, PhoneAppRegistry.RegisteredCount);
        Assert.False(app.IsBuilt);
        Assert.Equal(0, app.CreatedCount);
    }

    [Fact]
    public void RegisterTwiceKeepsOne()
    {
        var app = new RuntimeApp("probe");
        PhoneAppBase.Register(app);
        PhoneAppBase.Register(app);

        Assert.Equal(1, PhoneAppRegistry.RegisteredCount);
    }

    [Fact]
    public void SecondAppWithTheSameNameIsRejected()
    {
        var first = new RuntimeApp("notes");
        var second = new RuntimeApp("notes");
        PhoneAppBase.Register(first);
        PhoneAppBase.Register(second);

        Assert.True(PhoneAppRegistry.IsRegistered(first));
        Assert.False(PhoneAppRegistry.IsRegistered(second));
        Assert.Equal(1, PhoneAppRegistry.RegisteredCount);
    }

    [Fact]
    public void RegisteredTypeIsKnownToTheHomeScreenScan()
    {
        Assert.False(PhoneAppRegistry.IsRegisteredType(typeof(RuntimeApp)));
        PhoneAppBase.Register(new RuntimeApp("probe"));
        Assert.True(PhoneAppRegistry.IsRegisteredType(typeof(RuntimeApp)));
    }

    [Fact]
    public void UnregisterUnknownAppReturnsFalse()
    {
        Assert.False(PhoneAppBase.Unregister(new RuntimeApp("ghost")));
        Assert.Equal(0, PhoneAppRegistry.RegisteredCount);
    }

    [Fact]
    public void UnregisterRemovesTheApp()
    {
        var app = new RuntimeApp("probe");
        PhoneAppBase.Register(app);

        Assert.True(PhoneAppBase.Unregister(app));
        Assert.False(PhoneAppRegistry.IsRegistered(app));
        Assert.Equal(0, PhoneAppRegistry.RegisteredCount);
        Assert.False(PhoneAppBase.Unregister(app));
    }

    [Fact]
    public void UnregisterOfAnAppThatWasNeverBuiltSkipsOnDestroyed()
    {
        var app = new RuntimeApp("probe");
        PhoneAppBase.Register(app);

        PhoneAppBase.Unregister(app);

        Assert.Equal(0, app.CreatedCount);
        Assert.Equal(0, app.DestroyedCount);
    }

    [Fact]
    public void UnregisterOfABuiltAppRunsOnDestroyedOnce()
    {
        var app = new RuntimeApp("probe");
        PhoneAppBase.Register(app);
        SimulateBuild(app);

        PhoneAppBase.Unregister(app);

        Assert.Empty(_errors);
        Assert.Equal(1, app.CreatedCount);
        Assert.Equal(1, app.DestroyedCount);
        Assert.False(app.IsBuilt);
    }

    [Fact]
    public void UnregisterAfterTheSceneUnloadDoesNotDestroyTwice()
    {
        var app = new RuntimeApp("probe");
        PhoneAppBase.Register(app);
        SimulateBuild(app);
        // The panel handler destroys the app when its scene unloads.
        ((IRegisterable)app).DestroyInternal();

        PhoneAppBase.Unregister(app);

        Assert.Equal(1, app.DestroyedCount);
    }

    [Fact]
    public void ReRegisteringAfterUnregisterHoldsOneEntryAndBuildsAgain()
    {
        var app = new RuntimeApp("probe");
        PhoneAppBase.Register(app);
        SimulateBuild(app);
        PhoneAppBase.Unregister(app);

        PhoneAppBase.Register(app);
        SimulateBuild(app);

        Assert.Empty(_errors);
        Assert.Equal(1, PhoneAppRegistry.RegisteredCount);
        Assert.Equal(2, app.CreatedCount);
        Assert.Equal(1, app.DestroyedCount);
        Assert.True(app.IsBuilt);
    }

    [Fact]
    public void AnAppFreedByUnregisterLetsAnotherUseItsName()
    {
        var first = new RuntimeApp("notes");
        var second = new RuntimeApp("notes");
        PhoneAppBase.Register(first);
        PhoneAppBase.Unregister(first);

        PhoneAppBase.Register(second);

        Assert.True(PhoneAppRegistry.IsRegistered(second));
        Assert.Equal(1, PhoneAppRegistry.RegisteredCount);
    }

    [Fact]
    public void ABuiltAppHoldsItsNameUntilItIsUnregistered()
    {
        var built = new RuntimeApp("notes");
        var other = new RuntimeApp("notes");
        PhoneAppBase.Register(built);
        SimulateBuild(built);
        SimulateBuild(built);

        Assert.Same(built, PhoneAppRegistry.FindBuiltWithSameName(other));
        Assert.Null(PhoneAppRegistry.FindBuiltWithSameName(built));

        PhoneAppBase.Unregister(built);

        Assert.Null(PhoneAppRegistry.FindBuiltWithSameName(other));
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        Assert.Throws<ArgumentNullException>(() => PhoneAppBase.Register(null!));
        Assert.Throws<ArgumentNullException>(() => PhoneAppBase.Unregister(null!));
    }

    [Fact]
    public void PublicSurfaceExists()
    {
        Assert.NotNull(typeof(PhoneAppBase).GetMethod("Register", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(PhoneAppBase) }, null));
        var unregister = typeof(PhoneAppBase).GetMethod("Unregister", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(PhoneAppBase) }, null);
        Assert.NotNull(unregister);
        Assert.Equal(typeof(bool), unregister!.ReturnType);
    }
}
