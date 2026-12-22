using S1API.GameAccess;
#if (IL2CPPMELON)
using S1ItemFramework = Il2CppScheduleOne.ItemFramework;
#elif MONOMELON
using S1ItemFramework = ScheduleOne.ItemFramework;
#endif

using System;
using UnityEngine;

namespace S1API.Items
{
    /// <summary>
    /// Represents a buildable item definition that can be placed in the game world.
    /// Extends <see cref="StorableItemDefinition"/> with building-specific properties.
    /// </summary>
    /// <remarks>
    /// Use <see cref="BuildableItemCreator.CreateBuilder"/> to create new buildable items,
    /// or <c>BuildableItemCreator.CloneFrom(...)</c> to create variants of existing items.
    /// </remarks>
    [Obsolete("Use S1API.Items.Buildable.BuildableItemDefinition instead")]
    public sealed class BuildableItemDefinition : StorableItemDefinition
    {
        /// <summary>
        /// INTERNAL: Wraps an existing native buildable item definition.
        /// </summary>
        internal BuildableItemDefinition(S1ItemFramework.BuildableItemDefinition definition)
            : base(definition)
        {
            S1BuildableItemDefinition = definition;
        }

        /// <summary>
        /// INTERNAL: A reference to the native game buildable item definition.
        /// </summary>
        internal S1ItemFramework.BuildableItemDefinition S1BuildableItemDefinition { get; }

        /// <summary>
        /// Gets the game's buildable item definition that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game buildable item definition.</returns>
        [DirectGameAccess]
        public new S1ItemFramework.BuildableItemDefinition ToS1() =>
            this.S1BuildableItemDefinition;

        /// <summary>
        /// The sound type played when this item is built.
        /// </summary>
        public BuildSoundType BuildSoundType
        {
            get => (BuildSoundType)S1BuildableItemDefinition.BuildSoundType;
            set => S1BuildableItemDefinition.BuildSoundType = (S1ItemFramework.BuildableItemDefinition.EBuildSoundType)value;
        }

    }

    /// <summary>
    /// Specifies the sound type played when a buildable item is placed.
    /// </summary>
    public enum BuildSoundType
    {
        /// <summary>Wood building sound.</summary>
        Wood,
        /// <summary>Metal building sound.</summary>
        Metal,
        /// <summary>Plastic building sound.</summary>
        Plastic,
        /// <summary>Cardboard building sound.</summary>
        Cardboard
    }
}
