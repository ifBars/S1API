using System.Reflection;
using HarmonyLib;
using S1API.Internal.Patches;

#if IL2CPPMELON
using S1PlayerScripts = Il2CppScheduleOne.PlayerScripts;
#elif MONOMELON
using S1PlayerScripts = ScheduleOne.PlayerScripts;
#endif

namespace S1API.Tests.Entities;

public sealed class PlayerLastVisitedPropertyTests
{
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    [Fact]
    public void TrackingPatchTargetsTheGamesPropertyCheck()
    {
        var target = typeof(S1PlayerScripts.Player).GetMethod("RecalculateCurrentProperty", AnyInstance, null, Type.EmptyTypes, null);
        Assert.NotNull(target);

        var postfix = typeof(PlayerPatches).GetMethod("RecalculateCurrentPropertyPostfix", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.NotNull(postfix);
        var patch = postfix!.GetCustomAttribute<HarmonyPatch>();
        Assert.NotNull(patch);
        Assert.Equal("RecalculateCurrentProperty", patch!.info.methodName);
        Assert.NotNull(postfix.GetCustomAttribute<HarmonyPostfix>());
    }

    [Fact]
    public void NativePlayerNoLongerRecordsTheLastVisitedProperty()
    {
        // Game 0.4.8f6 removed the property, so S1API tracks it. A failure here means the game added it back and
        // Player.LastVisitedProperty should read the native value again.
        Assert.Null(typeof(S1PlayerScripts.Player).GetProperty("LastVisitedProperty", AnyInstance));
    }
}
