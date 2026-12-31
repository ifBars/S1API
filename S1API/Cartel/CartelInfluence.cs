using S1API.GameAccess;
#if (IL2CPPMELON)
using S1Cartel = Il2CppScheduleOne.Cartel;
using EMapRegion = Il2CppScheduleOne.Map.EMapRegion;
#elif MONOMELON
using S1Cartel = ScheduleOne.Cartel;
using EMapRegion = ScheduleOne.Map.EMapRegion;
#endif

using System;
using S1API.Map;

namespace S1API.Cartel
{
    /// <summary>
    /// Provides access to cartel influence per map region.
    /// Influence ranges from 0 (no cartel presence) to 1 (full cartel control).
    /// </summary>
    public class CartelInfluence
    {
        /// <summary>
        /// INTERNAL: Reference to the game's CartelInfluence instance.
        /// </summary>
        internal readonly S1Cartel.CartelInfluence S1Influence;

        /// <summary>
        /// Gets the game's cartel influence that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game cartel influence.</returns>
        [DirectGameAccess]
        public S1Cartel.CartelInfluence ToS1() =>
            this.S1Influence;

        /// <summary>
        /// INTERNAL: Constructor to create a wrapper from a game CartelInfluence instance.
        /// </summary>
        internal CartelInfluence(S1Cartel.CartelInfluence influence)
        {
            S1Influence = influence;
        }

        /// <summary>
        /// Gets the cartel influence level for a specific region.
        /// </summary>
        /// <param name="region">The map region to check.</param>
        /// <returns>Influence level from 0.0 to 1.0</returns>
        public float GetInfluence(Region region)
        {
            return S1Influence.GetInfluence(ConvertToGameRegion(region));
        }

        /// <summary>
        /// Changes the cartel influence in a region by a specified amount.
        /// Positive values increase influence, negative values decrease it.
        /// </summary>
        /// <param name="region">The map region to modify.</param>
        /// <param name="amount">The amount to change (-1.0 to 1.0).</param>
        public void ChangeInfluence(Region region, float amount)
        {
            S1Influence.ChangeInfluence(ConvertToGameRegion(region), amount);
        }

        /// <summary>
        /// Event fired when cartel influence changes in any region.
        /// Parameters: region, old influence, new influence.
        /// </summary>
        /// <remarks>
        /// For a region registered through <see cref="global::S1API.Map.Regions.Register"/> the region is a value outside the
        /// named <see cref="Region"/> members; see <see cref="global::S1API.Map.RegionHandle.Value"/>.
        /// </remarks>
        public event Action<Region, float, float> OnInfluenceChanged
        {
            add
            {
                if (value == null) return;
#if IL2CPPMELON
                Action<Region, float, float>? handler = value;
                Internal.Lifecycle.SceneReferences.ReleaseOnUnload(() => handler = null);
                Action<EMapRegion, float, float> adapter = (gameRegion, oldVal, newVal) =>
                    handler?.Invoke(ConvertFromGameRegion(gameRegion), oldVal, newVal);
                var nativeHandler = Il2CppInterop.Runtime.DelegateSupport
                    .ConvertDelegate<Il2CppSystem.Action<EMapRegion, float, float>>(adapter);
                var current = S1Influence.OnInfluenceChanged;
                S1Influence.OnInfluenceChanged = current == null
                    ? nativeHandler
                    : Il2CppSystem.Delegate.Combine(current, nativeHandler)
                        .Cast<Il2CppSystem.Action<EMapRegion, float, float>>();
#else
                S1Influence.OnInfluenceChanged += (gameRegion, oldVal, newVal) =>
                {
                    value?.Invoke(ConvertFromGameRegion(gameRegion), oldVal, newVal);
                };
#endif
            }
            remove
            {
                // Note: Event removal is not fully supported due to delegate wrapping
            }
        }

        /// <summary>
        /// Converts game's EMapRegion to S1API Region.
        /// </summary>
        private static Region ConvertFromGameRegion(EMapRegion region)
        {
            return (Region)(int)region;
        }

        /// <summary>
        /// Converts S1API Region to game's EMapRegion.
        /// </summary>
        private static EMapRegion ConvertToGameRegion(Region region)
        {
            return (EMapRegion)(int)region;
        }
    }
}
