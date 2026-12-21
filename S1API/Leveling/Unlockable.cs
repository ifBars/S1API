using S1API.GameAccess;
#if (IL2CPPMELON)
using S1Levelling = Il2CppScheduleOne.Levelling;
#elif MONOMELON
using S1Levelling = ScheduleOne.Levelling;
#endif

using UnityEngine;

namespace S1API.Leveling
{
    /// <summary>
    /// Represents an entry that becomes available when a rank threshold is met.
    /// </summary>
    public sealed class Unlockable
    {
        /// <summary>
        /// INTERNAL: The native unlockable reference.
        /// </summary>
        internal S1Levelling.Unlockable Native { get; }

        /// <summary>
        /// Gets the game's unlockable that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game unlockable.</returns>
        [DirectGameAccess]
        public S1Levelling.Unlockable ToS1() =>
            Native;

        /// <summary>
        /// Creates an unlockable tied to a specific rank and tier.
        /// </summary>
        /// <param name="rank">Rank+tier requirement.</param>
        /// <param name="title">Display title shown in UI.</param>
        /// <param name="icon">Display icon.</param>
        public Unlockable(FullRank rank, string title, Sprite icon)
        {
            Native = new S1Levelling.Unlockable(rank.ToNative(), title, icon);
        }

        /// <summary>
        /// INTERNAL: Wraps an existing native unlockable.
        /// </summary>
        internal Unlockable(S1Levelling.Unlockable unlockable)
        {
            Native = unlockable;
        }

        /// <summary>
        /// Rank requirement for this unlockable.
        /// </summary>
        public FullRank Rank
        {
            get => FullRank.FromNative(Native.Rank);
            set => Native.Rank = value.ToNative();
        }

        /// <summary>
        /// Display title used in UI elements.
        /// </summary>
        public string Title
        {
            get => Native.Title;
            set => Native.Title = value;
        }

        /// <summary>
        /// Icon associated with the unlockable entry.
        /// </summary>
        public Sprite Icon
        {
            get => Native.Icon;
            set => Native.Icon = value;
        }
    }
}
