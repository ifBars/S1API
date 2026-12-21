using System.Reflection;
using S1API.Entities;
using S1API.Items;
using S1API.Quests;

#if IL2CPPMELON
using S1AvatarAnimation = Il2CppScheduleOne.AvatarFramework.Animation;
using S1AvatarFramework = Il2CppScheduleOne.AvatarFramework;
using S1Cartel = Il2CppScheduleOne.Cartel;
using S1Casino = Il2CppScheduleOne.Casino;
using S1Clothing = Il2CppScheduleOne.Clothing;
using S1Customization = Il2CppScheduleOne.AvatarFramework.Customization;
using S1Delivery = Il2CppScheduleOne.Delivery;
using S1Doors = Il2CppScheduleOne.Doors;
using S1Economy = Il2CppScheduleOne.Economy;
using S1Effects = Il2CppScheduleOne.Effects;
using S1Employees = Il2CppScheduleOne.Employees;
using S1Equipping = Il2CppScheduleOne.Equipping;
using S1Graffiti = Il2CppScheduleOne.Graffiti;
using S1Growing = Il2CppScheduleOne.Growing;
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
using S1Levelling = Il2CppScheduleOne.Levelling;
using S1Map = Il2CppScheduleOne.Map;
using S1Misc = Il2CppScheduleOne.Misc;
using S1NPCBehaviour = Il2CppScheduleOne.NPCs.Behaviour;
using S1NPCs = Il2CppScheduleOne.NPCs;
using S1ObjectScripts = Il2CppScheduleOne.ObjectScripts;
using S1Packaging = Il2CppScheduleOne.Product.Packaging;
using S1PlayerScripts = Il2CppScheduleOne.PlayerScripts;
using S1Product = Il2CppScheduleOne.Product;
using S1Property = Il2CppScheduleOne.Property;
using S1Quests = Il2CppScheduleOne.Quests;
using S1ScriptableObjects = Il2CppScheduleOne.ScriptableObjects;
using S1StationFramework = Il2CppScheduleOne.StationFramework;
using S1Storage = Il2CppScheduleOne.Storage;
using S1Temperature = Il2CppScheduleOne.Temperature;
using S1Trash = Il2CppScheduleOne.Trash;
using S1UIMainMenu = Il2CppScheduleOne.UI.MainMenu;
using S1UIShop = Il2CppScheduleOne.UI.Shop;
using S1Vehicles = Il2CppScheduleOne.Vehicles;
#elif MONOMELON
using S1AvatarAnimation = ScheduleOne.AvatarFramework.Animation;
using S1AvatarFramework = ScheduleOne.AvatarFramework;
using S1Cartel = ScheduleOne.Cartel;
using S1Casino = ScheduleOne.Casino;
using S1Clothing = ScheduleOne.Clothing;
using S1Customization = ScheduleOne.AvatarFramework.Customization;
using S1Delivery = ScheduleOne.Delivery;
using S1Doors = ScheduleOne.Doors;
using S1Economy = ScheduleOne.Economy;
using S1Effects = ScheduleOne.Effects;
using S1Employees = ScheduleOne.Employees;
using S1Equipping = ScheduleOne.Equipping;
using S1Graffiti = ScheduleOne.Graffiti;
using S1Growing = ScheduleOne.Growing;
using S1ItemFramework = ScheduleOne.ItemFramework;
using S1Levelling = ScheduleOne.Levelling;
using S1Map = ScheduleOne.Map;
using S1Misc = ScheduleOne.Misc;
using S1NPCBehaviour = ScheduleOne.NPCs.Behaviour;
using S1NPCs = ScheduleOne.NPCs;
using S1ObjectScripts = ScheduleOne.ObjectScripts;
using S1Packaging = ScheduleOne.Product.Packaging;
using S1PlayerScripts = ScheduleOne.PlayerScripts;
using S1Product = ScheduleOne.Product;
using S1Property = ScheduleOne.Property;
using S1Quests = ScheduleOne.Quests;
using S1ScriptableObjects = ScheduleOne.ScriptableObjects;
using S1StationFramework = ScheduleOne.StationFramework;
using S1Storage = ScheduleOne.Storage;
using S1Temperature = ScheduleOne.Temperature;
using S1Trash = ScheduleOne.Trash;
using S1UIMainMenu = ScheduleOne.UI.MainMenu;
using S1UIShop = ScheduleOne.UI.Shop;
using S1Vehicles = ScheduleOne.Vehicles;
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

        { typeof(global::S1API.Audio.Jukebox), typeof(S1ObjectScripts.Jukebox) },
        { typeof(global::S1API.Avatar.Avatar), typeof(S1AvatarFramework.Avatar) },
        { typeof(global::S1API.Avatar.AvatarSettings), typeof(S1AvatarFramework.AvatarSettings) },
        { typeof(global::S1API.Avatar.BasicAvatarSettings), typeof(S1Customization.BasicAvatarSettings) },
        { typeof(global::S1API.Avatar.Seat), typeof(S1AvatarAnimation.AvatarSeat) },
        { typeof(global::S1API.Cartel.Cartel), typeof(S1Cartel.Cartel) },
        { typeof(global::S1API.Cartel.CartelGoon), typeof(S1Cartel.CartelGoon) },
        { typeof(global::S1API.Cartel.CartelInfluence), typeof(S1Cartel.CartelInfluence) },
        { typeof(global::S1API.Cartel.GoonManager), typeof(S1Cartel.GoonPool) },
        { typeof(global::S1API.Casino.CasinoGameTable), typeof(S1Casino.CasinoGameController) },
        { typeof(global::S1API.Casino.BlackjackGame), typeof(S1Casino.BlackjackGameController) },
        { typeof(global::S1API.Casino.RideTheBusGame), typeof(S1Casino.RTBGameController) },
        { typeof(global::S1API.Casino.SlotMachine), typeof(S1Casino.SlotMachine) },
        { typeof(global::S1API.Conditions.SystemTriggerEntry), typeof(S1Quests.SystemTrigger) },
        { typeof(global::S1API.DeadDrops.DeadDropInstance), typeof(S1Economy.DeadDrop) },
        { typeof(global::S1API.Deliveries.Delivery), typeof(S1Delivery.DeliveryInstance) },
        { typeof(global::S1API.Deliveries.LoadingDock), typeof(S1Delivery.LoadingDock) },
        { typeof(global::S1API.Doors.DoorController), typeof(S1Doors.DoorController) },
        { typeof(global::S1API.Economy.Contract), typeof(S1Quests.Contract) },
        { typeof(global::S1API.Entities.Employees.EmployeeAppearance), typeof(S1Employees.EmployeeManager.EmployeeAppearance) },
        { typeof(global::S1API.Graffiti.SpraySurface), typeof(S1Graffiti.WorldSpraySurface) },
        { typeof(global::S1API.Growing.MushroomBedInstance), typeof(S1ObjectScripts.MushroomBed) },
        { typeof(global::S1API.Growing.PlantInstance), typeof(S1Growing.Plant) },
        { typeof(global::S1API.Growing.SeedDefinition), typeof(S1Growing.SeedDefinition) },
        { typeof(global::S1API.Growing.SeedInstance), typeof(S1Growing.FunctionalSeed) },
        { typeof(global::S1API.Growing.ShroomColonyInstance), typeof(S1Growing.ShroomColony) },
#pragma warning disable CS0618 // The legacy item wrappers are obsolete but keep their own typed members.
        { typeof(global::S1API.Items.StorableItemDefinition), typeof(S1ItemFramework.StorableItemDefinition) },
        { typeof(global::S1API.Items.Storable.StorableItemDefinition), typeof(S1ItemFramework.StorableItemDefinition) },
        { typeof(global::S1API.Items.AdditiveDefinition), typeof(S1ItemFramework.AdditiveDefinition) },
        { typeof(global::S1API.Items.Additive.AdditiveDefinition), typeof(S1ItemFramework.AdditiveDefinition) },
        { typeof(global::S1API.Items.BuildableItemDefinition), typeof(S1ItemFramework.BuildableItemDefinition) },
        { typeof(global::S1API.Items.Buildable.BuildableItemDefinition), typeof(S1ItemFramework.BuildableItemDefinition) },
        { typeof(global::S1API.Items.ClothingItemDefinition), typeof(S1Clothing.ClothingDefinition) },
        { typeof(global::S1API.Items.Clothing.ClothingItemDefinition), typeof(S1Clothing.ClothingDefinition) },
        { typeof(global::S1API.Items.ClothingItemInstance), typeof(S1Clothing.ClothingInstance) },
        { typeof(global::S1API.Items.Clothing.ClothingItemInstance), typeof(S1Clothing.ClothingInstance) },
        { typeof(global::S1API.Items.Ingredient.MixIngredientDefinition), typeof(S1Product.PropertyItemDefinition) },
        { typeof(global::S1API.Items.QualityItemDefinition), typeof(S1ItemFramework.QualityItemDefinition) },
        { typeof(global::S1API.Items.Quality.QualityItemDefinition), typeof(S1ItemFramework.QualityItemDefinition) },
        { typeof(global::S1API.Items.QualityItemInstance), typeof(S1ItemFramework.QualityItemInstance) },
        { typeof(global::S1API.Items.Quality.QualityItemInstance), typeof(S1ItemFramework.QualityItemInstance) },
#pragma warning restore CS0618
        { typeof(global::S1API.Items.Equippable), typeof(S1Equipping.Equippable) },
        { typeof(global::S1API.Items.ItemSlotInstance), typeof(S1ItemFramework.ItemSlot) },
        { typeof(global::S1API.Law.FootPatrolRoute), typeof(S1NPCBehaviour.FootPatrolRoute) },
        { typeof(global::S1API.Law.VehiclePatrolRoute), typeof(S1NPCBehaviour.VehiclePatrolRoute) },
        { typeof(global::S1API.Law.PatrolGroup), typeof(S1NPCBehaviour.PatrolGroup) },
        { typeof(global::S1API.Law.PlayerCrimeData), typeof(S1PlayerScripts.PlayerCrimeData) },
        { typeof(global::S1API.Leveling.Unlockable), typeof(S1Levelling.Unlockable) },
        { typeof(global::S1API.Map.DeliveryLocation), typeof(S1Economy.DeliveryLocation) },
        { typeof(global::S1API.Map.ParkingLotWrapper), typeof(S1Map.ParkingLot) },
        { typeof(global::S1API.Map.ParkingSpotWrapper), typeof(S1Map.ParkingSpot) },
        { typeof(global::S1API.Misc.ModularSwitch), typeof(S1Misc.ModularSwitch) },
        { typeof(global::S1API.Money.CashDefinition), typeof(S1ItemFramework.CashDefinition) },
        { typeof(global::S1API.Money.CashInstance), typeof(S1ItemFramework.CashInstance) },
        { typeof(global::S1API.PhoneCalls.CallStageEntry), typeof(S1ScriptableObjects.PhoneCallData.Stage) },
        { typeof(global::S1API.PhoneCalls.CallerDefinition), typeof(S1ScriptableObjects.CallerID) },
        { typeof(global::S1API.Products.PackagingDefinition), typeof(S1Packaging.PackagingDefinition) },
        { typeof(global::S1API.Products.ProductDefinition), typeof(S1Product.ProductDefinition) },
        { typeof(global::S1API.Products.CocaineDefinition), typeof(S1Product.CocaineDefinition) },
        { typeof(global::S1API.Products.MethDefinition), typeof(S1Product.MethDefinition) },
        { typeof(global::S1API.Products.ShroomDefinition), typeof(S1Product.ShroomDefinition) },
        { typeof(global::S1API.Products.WeedDefinition), typeof(S1Product.WeedDefinition) },
        { typeof(global::S1API.Products.ProductInstance), typeof(S1Product.ProductItemInstance) },
        { typeof(global::S1API.Products.ShroomInstance), typeof(S1Product.ShroomInstance) },
        { typeof(global::S1API.Products.ShroomAppearanceSettings), typeof(S1Product.ShroomAppearanceSettings) },
        { typeof(global::S1API.Properties.ProductPropertyWrapper), typeof(S1Effects.Effect) },
        { typeof(global::S1API.Property.PropertyWrapper), typeof(S1Property.Property) },
        { typeof(global::S1API.Property.BusinessWrapper), typeof(S1Property.Business) },
        { typeof(global::S1API.Property.LaunderingOperation), typeof(S1Property.LaunderingOperation) },
        { typeof(global::S1API.Quests.QuestWrapper), typeof(S1Quests.Quest) },
        { typeof(global::S1API.Shops.Shop), typeof(S1UIShop.ShopInterface) },
        { typeof(global::S1API.Stations.ChemistryStationRecipe), typeof(S1StationFramework.StationRecipe) },
        { typeof(global::S1API.Storage.StorageEntity), typeof(S1Storage.StorageEntity) },
        { typeof(global::S1API.Storages.StorageInstance), typeof(S1Storage.StorageEntity) },
        { typeof(global::S1API.Temperature.TemperatureEmitter), typeof(S1Temperature.TemperatureEmitter) },
        { typeof(global::S1API.Trash.Recycler), typeof(S1ObjectScripts.Recycler) },
        { typeof(global::S1API.Trash.TrashContainer), typeof(S1Trash.TrashContainer) },
        { typeof(global::S1API.UI.MainMenuRig), typeof(S1UIMainMenu.MainMenuRig) },
        { typeof(global::S1API.Vehicles.LandVehicle), typeof(S1Vehicles.LandVehicle) },
        { typeof(global::S1API.Vehicles.VehicleSeatInfo), typeof(S1Vehicles.VehicleSeat) },
    };

    public static TheoryData<Type, Type> GameToWrapperTypes => new()
    {
        { typeof(NPC), typeof(S1NPCs.NPC) },
        { typeof(Player), typeof(S1PlayerScripts.Player) },
        { typeof(ItemDefinition), typeof(S1ItemFramework.ItemDefinition) },
        { typeof(ItemInstance), typeof(S1ItemFramework.ItemInstance) },
        { typeof(Quest), typeof(S1Quests.Quest) },
        { typeof(global::S1API.Quests.QuestWrapper), typeof(S1Quests.Quest) },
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
        Assert.True(GameObjectAccessMembers.IsDirectGameAccess(method));
    }

    [Theory]
    [MemberData(nameof(GameToWrapperTypes))]
    public void FromS1TakesTheRuntimeGameType(Type wrapper, Type gameType)
    {
        MethodInfo? method = wrapper.GetMethod("FromS1",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly, null, new[] { gameType }, null);

        Assert.NotNull(method);
        Assert.Equal(wrapper, method!.ReturnType);
        Assert.True(GameObjectAccessMembers.IsDirectGameAccess(method));
    }

    [Fact]
    public void OnlyToS1AndFromS1AreMarkedAsDirectGameAccess()
    {
        const BindingFlags declared = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
            BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        string[] unexpected = typeof(NPC).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(declared))
            .Where(GameObjectAccessMembers.IsDirectGameAccess)
            .Where(method => !method.IsPublic || method.Name is not ("ToS1" or "FromS1"))
            .Select(method => $"{method.DeclaringType!.FullName}.{method.Name}")
            .ToArray();

        Assert.Empty(unexpected);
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
    public void ToS1ReturnsTheWrappedObjectForFieldBackedWrappers()
    {
        var avatar = TestObjectFactory.CreateUninitialized<S1AvatarFramework.Avatar>();
        Assert.Same(avatar, new global::S1API.Avatar.Avatar(avatar).ToS1());

        var goon = TestObjectFactory.CreateUninitialized<S1Cartel.CartelGoon>();
        Assert.Same(goon, new global::S1API.Cartel.CartelGoon(goon).ToS1());

        var slot = TestObjectFactory.CreateUninitialized<S1ItemFramework.ItemSlot>();
        Assert.Same(slot, new global::S1API.Items.ItemSlotInstance(slot).ToS1());

        var contract = TestObjectFactory.CreateUninitialized<S1Quests.Contract>();
        Assert.Same(contract, new global::S1API.Economy.Contract(contract).ToS1());

        var quest = TestObjectFactory.CreateUninitialized<S1Quests.Quest>();
        Assert.Same(quest, new global::S1API.Quests.QuestWrapper(quest).ToS1());
    }

    [Fact]
    public void DerivedToS1ReturnsTheSameObjectAsTheBaseMember()
    {
        var quality = TestObjectFactory.CreateUninitialized<S1ItemFramework.QualityItemInstance>();
        var qualityWrapper = new global::S1API.Items.Quality.QualityItemInstance(quality);
        Assert.Same(quality, qualityWrapper.ToS1());
        Assert.Same(quality, ((ItemInstance)qualityWrapper).ToS1());

        var storable = TestObjectFactory.CreateUninitialized<S1ItemFramework.StorableItemDefinition>();
        var storableWrapper = new global::S1API.Items.Storable.StorableItemDefinition(storable);
        Assert.Same(storable, storableWrapper.ToS1());
        Assert.Same(storable, ((ItemDefinition)storableWrapper).ToS1());

        var business = TestObjectFactory.CreateUninitialized<S1Property.Business>();
        var businessWrapper = new global::S1API.Property.BusinessWrapper(business);
        Assert.Same(business, businessWrapper.ToS1());
        Assert.Same(business, ((global::S1API.Property.PropertyWrapper)businessWrapper).ToS1());
    }

    [Fact]
    public void ToS1ReturnsNullBeforeTheGameObjectExists()
    {
        Assert.Null(new global::S1API.Map.DeliveryLocation(typeof(object), "deferred").ToS1());
        Assert.Null(new global::S1API.Map.ParkingLotWrapper(typeof(object), "deferred").ToS1());
        Assert.Null(new global::S1API.Vehicles.LandVehicle("deferred", isDeferred: true).ToS1());
        Assert.Null(new global::S1API.Vehicles.VehicleSeatInfo(0, null).ToS1());
    }

    [Fact]
    public void FromS1ReturnsNullForNull()
    {
        Assert.Null(NPC.FromS1(null));
        Assert.Null(Player.FromS1(null));
        Assert.Null(ItemDefinition.FromS1(null));
        Assert.Null(ItemInstance.FromS1(null));
        Assert.Null(Quest.FromS1(null));
        Assert.Null(global::S1API.Quests.QuestWrapper.FromS1(null));
    }
}
