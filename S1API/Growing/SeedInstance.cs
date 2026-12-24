using S1API.GameAccess;
#if (IL2CPPMELON)
using S1Growing = Il2CppScheduleOne.Growing;
#elif MONOMELON
using S1Growing = ScheduleOne.Growing;
#endif

using UnityEngine;
using S1API.Internal.Utils;

namespace S1API.Growing
{
    /// <summary>
    /// Represents an instance of a functional seed in the world.
    /// (Not just the definition — this is the physical object you interact with.)
    /// </summary>
    public class SeedInstance
    {
        /// <summary>
        /// INTERNAL: Reference to the in-game FunctionalSeed object.
        /// </summary>
        internal readonly S1Growing.FunctionalSeed S1FunctionalSeed;

        /// <summary>
        /// Gets the game's functional seed that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game functional seed.</returns>
        [DirectGameAccess]
        public S1Growing.FunctionalSeed ToS1() =>
            this.S1FunctionalSeed;

        /// <summary>
        /// INTERNAL: Creates a wrapper around the existing FunctionalSeed.
        /// </summary>
        /// <param name="functionalSeed">The FunctionalSeed object to wrap.</param>
        internal SeedInstance(S1Growing.FunctionalSeed functionalSeed)
        {
            S1FunctionalSeed = functionalSeed;
        }

        /// <summary>
        /// The underlying GameObject of this seed.
        /// </summary>
        private GameObject GameObject =>
            S1FunctionalSeed.gameObject;

        /// <summary>
        /// Whether the seed currently has exited its vial.
        /// </summary>
        public bool HasExitedVial { get; private set; } = false;

        /// <summary>
        /// Force the seed to exit the vial manually.
        /// </summary>
        public void ForceExitVial()
        {
            if (S1FunctionalSeed.Vial != null)
            {
                S1FunctionalSeed.TriggerExit(S1FunctionalSeed.Vial.GetComponent<Collider>());
                HasExitedVial = true;
            }
        }
    }
}
