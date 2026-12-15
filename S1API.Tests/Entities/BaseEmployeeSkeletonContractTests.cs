using System.Reflection;

#if IL2CPPMELON
using S1NPC = Il2CppScheduleOne.NPCs.NPC;
#else
using S1NPC = ScheduleOne.NPCs.NPC;
#endif

namespace S1API.Tests.Entities;

/// <summary>
/// Game 0.4.8's <c>BaseEmployee</c> prefab has no NPC component. S1API adds a bare replacement component to it and
/// copies nothing, which is only valid while the native NPC resolves its own references during <c>Awake</c>.
/// </summary>
public sealed class BaseEmployeeSkeletonContractTests
{
    [Fact]
    public void NativeNpcResolvesItsOwnReferences()
    {
        MethodInfo? method = typeof(S1NPC).GetMethod(
            "GetAndValidateReferences",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null,
            types: Type.EmptyTypes,
            modifiers: null);

        Assert.NotNull(method);
    }
}
