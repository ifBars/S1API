using System.Reflection;
using S1API.Entities;
using S1API.Items;
using S1API.Quests;

#if IL2CPPMELON
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
using S1NPCs = Il2CppScheduleOne.NPCs;
using S1PlayerScripts = Il2CppScheduleOne.PlayerScripts;
using S1Quests = Il2CppScheduleOne.Quests;
#elif MONOMELON
using S1ItemFramework = ScheduleOne.ItemFramework;
using S1NPCs = ScheduleOne.NPCs;
using S1PlayerScripts = ScheduleOne.PlayerScripts;
using S1Quests = ScheduleOne.Quests;
#endif

namespace S1API.Tests.GameAccess;

/// <summary>
/// Freezes the typed members that hand a wrapper's game object to a mod and back.
/// </summary>
/// <remarks>
/// The signatures name the runtime's own game types. The S1Interop source compiler pairs the Mono and IL2CPP
/// builds by those signatures, so a member that changes shape on one runtime breaks shared source.
/// </remarks>
public sealed class GameObjectAccessContractTests
{
    public static TheoryData<Type, Type> WrapperToGameTypes => new()
    {
        { typeof(NPC), typeof(S1NPCs.NPC) },
        { typeof(Player), typeof(S1PlayerScripts.Player) },
        { typeof(ItemDefinition), typeof(S1ItemFramework.ItemDefinition) },
        { typeof(ItemInstance), typeof(S1ItemFramework.ItemInstance) },
        { typeof(Quest), typeof(S1Quests.Quest) },
        { typeof(QuestEntry), typeof(S1Quests.QuestEntry) },
    };

    public static TheoryData<Type, Type> GameToWrapperTypes => new()
    {
        { typeof(NPC), typeof(S1NPCs.NPC) },
        { typeof(Player), typeof(S1PlayerScripts.Player) },
    };

    [Theory]
    [MemberData(nameof(WrapperToGameTypes))]
    public void ToS1ReturnsTheRuntimeGameType(Type wrapper, Type gameType)
    {
        MethodInfo? method = wrapper.GetMethod("ToS1",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);

        Assert.NotNull(method);
        Assert.Equal(gameType, method!.ReturnType);
        Assert.False(method.IsVirtual);
    }

    [Theory]
    [MemberData(nameof(GameToWrapperTypes))]
    public void FromS1TakesTheRuntimeGameType(Type wrapper, Type gameType)
    {
        MethodInfo? method = wrapper.GetMethod("FromS1",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly, null, new[] { gameType }, null);

        Assert.NotNull(method);
        Assert.Equal(wrapper, method!.ReturnType);
    }

    [Fact]
    public void ToS1ReturnsTheWrappedObject()
    {
        var player = TestObjectFactory.CreateUninitialized<S1PlayerScripts.Player>();
        var playerWrapper = TestObjectFactory.CreateUninitialized<Player>();
        playerWrapper.S1Player = player;
        Assert.Same(player, playerWrapper.ToS1());

        var definition = TestObjectFactory.CreateUninitialized<S1ItemFramework.StorableItemDefinition>();
        Assert.Same(definition, new ItemDefinition(definition).ToS1());

        var instance = TestObjectFactory.CreateUninitialized<S1ItemFramework.QualityItemInstance>();
        Assert.Same(instance, new ItemInstance(instance).ToS1());

        var entry = TestObjectFactory.CreateUninitialized<S1Quests.QuestEntry>();
        Assert.Same(entry, new QuestEntry(entry).ToS1());
    }

    [Fact]
    public void FromS1ReturnsNullForNull()
    {
        Assert.Null(NPC.FromS1(null));
        Assert.Null(Player.FromS1(null));
    }
}
