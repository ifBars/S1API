using S1API.GameAccess;
#if (IL2CPPMELON)
using S1PlayerScripts = Il2CppScheduleOne.PlayerScripts;
using S1Health = Il2CppScheduleOne.PlayerScripts.Health;
using S1AvatarTools = Il2CppScheduleOne.Avatar.Tools;
#else
using S1PlayerScripts = ScheduleOne.PlayerScripts;
using S1Health = ScheduleOne.PlayerScripts.Health;
using S1AvatarTools = ScheduleOne.Avatar.Tools;
#endif

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using S1API.Avatar;
using S1API.Entities.Interfaces;
using S1API.Internal.Abstraction;
using S1API.Items;
using S1API.Law;
using UnityEngine;
using S1API.Vehicles;
using S1API.Property;
using S1API.Map;

namespace S1API.Entities
{
    /// <summary>
    /// Represents a player within the game.
    /// </summary>
    public partial class Player : IEntity, IHealth
    {
        /// <summary>
        /// Health when the player is invincible.
        /// Invincibility isn't baked in the base game.
        /// Hence, why we're doing it this way :).
        /// </summary>
        private const float InvincibleHealth = 1000000000f;

        /// <summary>
        /// The standard MAX_HEALTH of a player.
        /// </summary>
        private const float MortalHealth = 100f;

        /// <summary>
        /// All players currently in the game.
        /// </summary>
        public static readonly List<Player> All = new List<Player>();

        /// <summary>
        /// Fired when any player finishes client startup.
        /// </summary>
        public static event Action<Player>? PlayerSpawned;

        /// <summary>
        /// Fired when the local (client-owned) player finishes client startup.
        /// </summary>
        public static event Action<Player>? LocalPlayerSpawned;

        /// <summary>
        /// Fired when a player is destroyed/removed.
        /// </summary>
        public static event Action<Player>? PlayerDespawned;

        /// <summary>
        /// INTERNAL: Tracking of the S1 instance of the player.
        /// </summary>
        internal S1PlayerScripts.Player S1Player;

        /// <summary>
        /// INTERNAL: Constructor to create a new player from an S1 instance.
        /// </summary>
        /// <param name="player"></param>
        internal Player(S1PlayerScripts.Player player)
        {
            S1Player = player;
            All.Add(this);
        }

        /// <summary>
        /// Gets the game's player object that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game player.</returns>
        [DirectGameAccess]
        public S1PlayerScripts.Player ToS1() =>
            this.S1Player;

        /// <summary>
        /// Gets the wrapper that tracks a game player object.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <param name="player">The game player to look up.</param>
        /// <returns>
        /// The tracked wrapper, or <see langword="null"/> when <paramref name="player"/> is <see langword="null"/>
        /// or no wrapper tracks it.
        /// </returns>
        [DirectGameAccess]
        public static Player? FromS1(S1PlayerScripts.Player? player) =>
            player is null ? null : All.FirstOrDefault(tracked => tracked.S1Player == player);

        /// <summary>
        /// The current client player (player executing your code).
        /// </summary>
        public static Player Local =>
            All.FirstOrDefault(player => player.IsLocal)!;

        /// <summary>
        /// Whether this player is the client player or a networked player.
        /// </summary>
        public bool IsLocal =>
            S1Player.IsLocalPlayer;

        /// <summary>
        /// The name of the player.
        /// For single player, this appears to always return `Player`.
        /// </summary>
        public string Name =>
            S1Player.PlayerName;

        /// <summary>
        /// INTERNAL: The game object associated with this player.
        /// </summary>
        GameObject IEntity.gameObject =>
            S1Player.gameObject;

        /// <summary>
        /// The world position of the player.
        /// </summary>
        public Vector3 Position
        {
            get => ((IEntity)this).gameObject.transform.position;
            set => ((IEntity)this).gameObject.transform.position = value;
        }

        /// <summary>
        /// The transform of the player.
        /// Please do not set the properties of the Transform.
        /// </summary>
        public Transform Transform =>
            ((IEntity)this).gameObject.transform;

        /// <summary>
        /// The scale of the player.
        /// </summary>
        public float Scale
        {
            get => S1Player.Scale;
            set => S1Player.SetScale(value);
        }

        /// <summary>
        /// The player's crime data, including wanted level, crimes committed, and pursuit state.
        /// </summary>
        public PlayerCrimeData CrimeData =>
            new PlayerCrimeData(S1Player.CrimeData);

        /// <summary>
        /// The current health of the player.
        /// </summary>
        public float CurrentHealth =>
            S1Player.Health.CurrentHealth;

        /// <summary>
        /// The maximum health of the player.
        /// Note: In the base game this is a constant (100). Changing it at runtime is unsupported.
        /// Setting this will clamp the player's current health to the specified value.
        /// </summary>
        public float MaxHealth
        {
            get => MortalHealth;
            set => S1Player.Health.SetHealth(value);
        }

        /// <summary>
        /// Whether the player is dead or not.
        /// </summary>
        public bool IsDead =>
            !S1Player.Health.IsAlive;

        /// <summary>
        /// Whether the player is invincible or not.
        /// </summary>
        public bool IsInvincible
        {
            get => InvinciblePlayers.Contains(S1Player);
            set
            {
                if (value)
                {
                    if (InvinciblePlayers.Add(S1Player))
                        global::S1API.Internal.Lifecycle.SceneReferences.ReleaseOnUnload(InvinciblePlayers.Clear);
                }
                else
                    InvinciblePlayers.Remove(S1Player);
            }
        }

        /// <summary>
        /// The Last vehicle this player has driven
        /// </summary>
        public LandVehicle? LastDrivenVehicle {
            get {
                if (S1Player.LastDrivenVehicle == null)
                    return null;
                foreach (var v in VehicleRegistry.GetAll()) {
                    if (v.S1LandVehicle == S1Player.LastDrivenVehicle) {
                        return v;
                    }
                }
                return null;
            }
        }
        /// <summary>
        /// If player is currently in a vehicle
        /// </summary>
        public bool IsInVehicle => S1Player.IsInVehicle;

        /// <summary>
        /// Time since player has exited a vehicle
        /// </summary>
        public float TimeSinceVehicleExit => S1Player.TimeSinceVehicleExit;

        /// <summary>
        /// Is player crouching
        /// </summary>
        public bool Crouched => S1Player.Crouched;

        /// <summary>
        /// If player is ready for sleep
        /// </summary>
        public bool IsReadyToSleep => S1Player.IsReadyToSleep;

        /// <summary>
        /// If player is currently using a skateboard
        /// </summary>
        public bool IsSkating => S1Player.IsSkating;

        /// <summary>
        /// If player is currently sleeping
        /// </summary>
        public bool IsSleeping => S1Player.IsSleeping;

        /// <summary>
        /// Is Player currently ragdolled
        /// </summary>
        public bool IsRagdolled => S1Player.IsRagdolled;

        /// <summary>
        /// If player is currently under arrest
        /// </summary>
        public bool IsArrested => S1Player.IsArrested;

        /// <summary>
        /// Is player currently under tased effect
        /// </summary>
        public bool IsTased => S1Player.IsTased;

        /// <summary>
        /// If player is unconscious
        /// </summary>
        public bool IsUnconscious => S1Player.IsUnconscious;

        /// <summary>
        /// Property this player is currently in
        /// </summary>
        public PropertyWrapper? CurrentProperty {
            get {
                if(S1Player.CurrentProperty == null)
                    return null;
                foreach (var p in PropertyManager.GetAllProperties()) {
                    if (p.InnerProperty == S1Player.CurrentProperty)
                        return p;
                }
                return null;
            }
        }

        /// <summary>
        /// Last property this player was inside, owned or not, or null when it has not entered one since it spawned.
        /// </summary>
        /// <remarks>
        /// Game 0.4.8f6 no longer records this, so S1API tracks it from the game's half-second property check.
        /// </remarks>
        public PropertyWrapper? LastVisitedProperty {
            get {
                var code = Internal.Patches.PlayerPatches.GetLastVisitedPropertyCode(S1Player);
                if (code == null)
                    return null;
                foreach (var p in PropertyManager.GetAllProperties()) {
                    if (p.PropertyCode == code)
                        return p;
                }
                return null;
            }
        }
        /// <summary>
        /// Region this player is currently in
        /// </summary>
        /// <remarks>
        /// Inside a region registered through <see cref="global::S1API.Map.Regions.Register"/> this is a value outside the
        /// named <see cref="Region"/> members; see <see cref="global::S1API.Map.RegionHandle.Value"/>.
        /// </remarks>
        public Region CurrentRegion => (Region)S1Player.CurrentRegion;

        /// <summary>
        /// The player's current avatar settings (appearance configuration).
        /// </summary>
        [Obsolete("Use GetCurrentBasicAvatarSettings(). This compatibility property may be removed in a future S1API version.")]
        public object CurrentAvatarSettings => S1Player.CurrentAppearance;

        /// <summary>
        /// Retrieves the player's current avatar settings as an S1API <see cref="BasicAvatarSettings"/> wrapper.
        /// Returns a new <see cref="BasicAvatarSettings"/> instance on each call when the game exposes current appearance settings.
        /// </summary>
        public BasicAvatarSettings? GetCurrentBasicAvatarSettings()
        {
            var appearance = S1Player.CurrentAppearance;
            return appearance == null
                ? null
                : BasicAvatarSettings.FromPlayerAppearance(appearance);
        }

        /// <summary>
        /// Inserts clothing into the matching player clothing slot.
        /// </summary>
#pragma warning disable CS0618 // Compatibility overloads intentionally retain the legacy wrapper types.
        public void InsertClothing(ClothingItemInstance clothing)
        {
            if (clothing == null)
            {
                throw new ArgumentNullException(nameof(clothing));
            }

            S1Player.Clothing.InsertClothingItem(clothing.S1ClothingInstance);
        }

        /// <summary>
        /// Creates clothing with the definition's default color and inserts it into the matching player clothing slot.
        /// </summary>
        /// <param name="definition">The clothing item definition to equip.</param>
        /// <returns>The clothing instance that was inserted.</returns>
        public ClothingItemInstance EquipClothing(ClothingItemDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            ClothingItemInstance clothing = definition.CreateInstance(definition.DefaultColor);
            InsertClothing(clothing);
            return clothing;
        }
#pragma warning restore CS0618

        /// <summary>
        /// Refreshes the player's avatar from the current clothing slots.
        /// </summary>
        public void RefreshClothingAppearance() =>
            AccessTools.Method(S1Player.Clothing.GetType(), "RefreshAppearance")?.Invoke(
                S1Player.Clothing,
                Array.Empty<object>());

        /// <summary>
        /// Sends updated appearance settings through the game's native appearance flow.
        /// </summary>
        public void SendAppearance(BasicAvatarSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            S1Player.SetAppearance_Server(
                S1AvatarTools.BasicAvatarSettingsConverter.ConvertToPlayerAppearance(
                    settings.S1BasicAvatarSettings));
        }

        /// <summary>
        /// Revives the player.
        /// </summary>
        public void Revive() =>
            S1Player.Health.Revive(Position, Quaternion.identity);

        /// <summary>
        /// Deals damage to the player.
        /// </summary>
        /// <param name="amount">The amount of damage to deal.</param>
        public void Damage(int amount)
        {
            if (amount <= 0)
                return;

            S1Player.Health.TakeDamage(amount);
        }

        /// <summary>
        /// Heals the player.
        /// </summary>
        /// <param name="amount">The amount of healing to apply to the player.</param>
        public void Heal(int amount)
        {
            if (amount <= 0)
                return;

            S1Player.Health.SetHealth(CurrentHealth + amount);
        }

        /// <summary>
        /// Kills the player.
        /// </summary>
        public void Kill() =>
            S1Player.Health.SetHealth(0f);

        /// <summary>
        /// Called when the player dies.
        /// </summary>
        public event Action OnDeath
        {
            add => global::S1API.Utils.EventHelper.AddSceneListener(value, S1Player.Health.onDie);
            remove => global::S1API.Utils.EventHelper.RemoveListener(value, S1Player.Health.onDie);
        }

        /// <summary>
        /// Called when the player revives.
        /// </summary>
        public event Action OnRevive
        {
            add => global::S1API.Utils.EventHelper.AddSceneListener(value, S1Player.Health.onRevive);
            remove => global::S1API.Utils.EventHelper.RemoveListener(value, S1Player.Health.onRevive);
        }

        private static readonly HashSet<S1PlayerScripts.Player> InvinciblePlayers = new HashSet<S1PlayerScripts.Player>();

        internal static bool IsPlayerInvincible(S1PlayerScripts.Player player) => InvinciblePlayers.Contains(player);

        internal static void RaisePlayerSpawned(Player player)
        {
            PlayerSpawned?.Invoke(player);
        }

        internal static void RaiseLocalPlayerSpawned(Player player)
        {
            LocalPlayerSpawned?.Invoke(player);
        }

        internal static void RaisePlayerDespawned(Player player)
        {
            PlayerDespawned?.Invoke(player);
        }
    }
}
