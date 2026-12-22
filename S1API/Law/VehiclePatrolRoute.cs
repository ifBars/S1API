using S1API.GameAccess;
#if (IL2CPPMELON)
using S1NPCBehaviour = Il2CppScheduleOne.NPCs.Behaviour;
#elif MONOMELON
using S1NPCBehaviour = ScheduleOne.NPCs.Behaviour;
#endif

using UnityEngine;

namespace S1API.Law
{
    /// <summary>
    /// Represents a vehicle patrol route with waypoints for police vehicles to follow.
    /// </summary>
    public sealed class VehiclePatrolRoute
    {
        internal readonly S1NPCBehaviour.VehiclePatrolRoute S1Route;

        /// <summary>
        /// Gets the game's vehicle patrol route that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game vehicle patrol route.</returns>
        [DirectGameAccess]
        public S1NPCBehaviour.VehiclePatrolRoute ToS1() =>
            this.S1Route;

        internal VehiclePatrolRoute(S1NPCBehaviour.VehiclePatrolRoute s1Route)
        {
            S1Route = s1Route;
        }

        /// <summary>
        /// Gets the name of this patrol route.
        /// </summary>
        public string RouteName =>
            S1Route?.RouteName ?? string.Empty;

        /// <summary>
        /// Gets the number of waypoints in this route.
        /// </summary>
        public int WaypointCount =>
            S1Route?.Waypoints?.Length ?? 0;

        /// <summary>
        /// Gets the starting waypoint index for this route.
        /// </summary>
        public int StartWaypointIndex =>
            S1Route?.StartWaypointIndex ?? 0;

        /// <summary>
        /// Gets the position of a waypoint at the specified index.
        /// </summary>
        /// <param name="index">The waypoint index.</param>
        /// <returns>The waypoint position, or Vector3.zero if invalid index.</returns>
        public Vector3 GetWaypointPosition(int index)
        {
            if (S1Route?.Waypoints == null || index < 0 || index >= S1Route.Waypoints.Length)
                return Vector3.zero;
            return S1Route.Waypoints[index].position;
        }

        /// <summary>
        /// Gets the position of the route object itself.
        /// </summary>
        public Vector3 Position =>
            S1Route?.transform.position ?? Vector3.zero;
    }
}

