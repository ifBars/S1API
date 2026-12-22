using S1API.GameAccess;
#if (IL2CPPMELON)
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
using S1CoreItemFramework = Il2CppScheduleOne.Core.Items.Framework;
#elif MONOMELON
using S1ItemFramework = ScheduleOne.ItemFramework;
using S1CoreItemFramework = ScheduleOne.Core.Items.Framework;
#endif

using UnityEngine;
using S1API.Internal.Abstraction;
using S1API.Internal.Items;

namespace S1API.Items
{
    /// <summary>
    /// Represents an item definition in-game.
    /// This is the base wrapper class for all item types.
    /// </summary>
    /// <remarks>
    /// For creating custom items, use <see cref="ItemCreator"/> which creates StorableItemDefinition instances.
    /// ItemDefinition is primarily used for reading existing items via <see cref="ItemManager.GetItemDefinition"/>.
    /// </remarks>
    public class ItemDefinition : IGUIDReference
    {
        /// <summary>
        /// INTERNAL: A reference to the native game item definition.
        /// </summary>
        internal S1ItemFramework.ItemDefinition S1ItemDefinition { get; }

        /// <summary>
        /// INTERNAL: Wraps an existing native item definition.
        /// </summary>
        internal ItemDefinition(S1ItemFramework.ItemDefinition definition)
        {
            S1ItemDefinition = definition;
        }

        /// <summary>
        /// Gets the game's item definition that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game item definition.</returns>
        [DirectGameAccess]
        public S1ItemFramework.ItemDefinition ToS1() =>
            this.S1ItemDefinition;

        /// <summary>
        /// Wraps a game item definition in the most specific S1API wrapper for its type.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The result is a new wrapper of the same type that <see cref="ItemManager.GetDefinition"/> returns for
        /// that item, such as <see cref="Storable.StorableItemDefinition"/> or
        /// <see cref="Quality.QualityItemDefinition"/>.
        /// </para>
        /// <para>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </para>
        /// </remarks>
        /// <param name="definition">The game item definition to wrap.</param>
        /// <returns>
        /// The wrapper, or <see langword="null"/> when <paramref name="definition"/> is <see langword="null"/>.
        /// </returns>
        [DirectGameAccess]
        public static ItemDefinition? FromS1(S1ItemFramework.ItemDefinition? definition) =>
            definition is null ? null : ItemManager.WrapDefinition(definition);

        /// <summary>
        /// The unique ID of this item.
        /// </summary>
        public string ID
        {
            get => S1ItemDefinition.ID;
            set => ItemDefinitionAccess.SetId(S1ItemDefinition, value);
        }

        /// <summary>
        /// The display name for this item.
        /// </summary>
        /// <remarks>
        /// Since game 0.4.8 the game localizes item text. A name set through S1API is returned as given in every
        /// game language; a vanilla item's name follows the game language until you set your own.
        /// </remarks>
        public string Name
        {
            get => S1ItemDefinition.Name;
            set => ItemDefinitionAccess.SetDisplayName(S1ItemDefinition, value);
        }

        /// <summary>
        /// A short description for this item.
        /// </summary>
        /// <remarks>
        /// Since game 0.4.8 the game localizes item text. A description set through S1API is returned as given in every
        /// game language; a vanilla item's description follows the game language until you set your own.
        /// </remarks>
        public string Description
        {
            get => S1ItemDefinition.Description;
            set => ItemDefinitionAccess.SetDescription(S1ItemDefinition, value);
        }

        /// <summary>
        /// Stack limit for this item (max quantity per slot).
        /// </summary>
        public int StackLimit
        {
            get => S1ItemDefinition.StackLimit;
            set => S1ItemDefinition.StackLimit = value;
        }

        /// <summary>
        /// The category for inventory sorting.
        /// </summary>
        public ItemCategory Category
        {
            get => (ItemCategory)S1ItemDefinition.Category;
            set => S1ItemDefinition.Category = (S1CoreItemFramework.EItemCategory)value;
        }

        /// <summary>
        /// The icon for this item. Assigning a new icon also refreshes
        /// already-bound inventory and shop UI for this item.
        /// </summary>
        public Sprite Icon
        {
            get => S1ItemDefinition.Icon;
            set => ItemIconRuntime.SetIcon(S1ItemDefinition, value);
        }

        /// <summary>
        /// Whether this item is available in the demo version of the game.
        /// </summary>
        public bool AvailableInDemo
        {
            get => S1ItemDefinition.AvailableInDemo;
            set => S1ItemDefinition.AvailableInDemo = value;
        }

        /// <summary>
        /// Legal status of the item (e.g., illegal drugs).
        /// </summary>
        public LegalStatus LegalStatus
        {
            get => (LegalStatus)S1ItemDefinition.legalStatus;
            set => S1ItemDefinition.legalStatus = (S1CoreItemFramework.ELegalStatus)value;
        }


        /// <summary>
        /// Creates a new item instance with the specified quantity.
        /// </summary>
        public virtual ItemInstance CreateInstance(int quantity = 1)
        {
            var inst = S1ItemDefinition.GetDefaultInstance(quantity);
            return new ItemInstance(inst);
        }

        /// <summary>
        /// Gets the globally unique identifier (GUID) of the item, which is equivalent to the ID.
        /// </summary>
        public string GUID => ID;

        /// <summary>
        /// Determines whether the specified object is equal to the current object.
        /// </summary>
        /// <param name="obj">The object to compare with the current object.</param>
        /// <returns><c>true</c> if the specified object is an <see cref="ItemDefinition"/> and has the same S1ItemDefinition; otherwise, <c>false</c>.</returns>
        public override bool Equals(object? obj) =>
            obj is ItemDefinition other && S1ItemDefinition == other.S1ItemDefinition;

        /// <summary>
        /// Serves as the default hash function.
        /// </summary>
        /// <returns>A hash code for the current object based on S1ItemDefinition.</returns>
        public override int GetHashCode() => S1ItemDefinition.GetHashCode();

        /// <summary>
        /// Determines whether two <see cref="ItemDefinition"/> instances are equal.
        /// </summary>
        /// <param name="a">The first <see cref="ItemDefinition"/> to compare.</param>
        /// <param name="b">The second <see cref="ItemDefinition"/> to compare.</param>
        /// <returns><c>true</c> if both instances are equal or have the same S1ItemDefinition; otherwise, <c>false</c>.</returns>
        public static bool operator ==(ItemDefinition? a, ItemDefinition? b)
        {
            if (ReferenceEquals(a, b))
                return true;
            if (a is null || b is null)
                return false;
            return ReferenceEquals(a.S1ItemDefinition, b.S1ItemDefinition);
        }
        /// <summary>
        /// Determines whether two <see cref="ItemDefinition"/> instances are not equal.
        /// </summary>
        /// <param name="a">The first <see cref="ItemDefinition"/> to compare.</param>
        /// <param name="b">The second <see cref="ItemDefinition"/> to compare.</param>
        /// <returns><c>true</c> if the instances are not equal; otherwise, <c>false</c>.</returns>
        public static bool operator !=(ItemDefinition? a, ItemDefinition? b)
        {
            if (ReferenceEquals(a, b))
                return false;
            if (a is null || b is null)
                return true;
            return !ReferenceEquals(a.S1ItemDefinition, b.S1ItemDefinition);
        }

    }

    /// <summary>
    /// Represents the legal status of an item (e.g., legal or illegal).
    /// </summary>
    public enum LegalStatus
    {
        Legal,
        Illegal,
        // More if needed
    }
}
