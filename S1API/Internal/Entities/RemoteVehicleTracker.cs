using System.Collections.Generic;

namespace S1API.Internal.Entities
{
    /// <summary>
    /// INTERNAL: Remembers the last synced vehicle of each remote player, so a change the game reports more than
    /// once raises the vehicle events once.
    /// </summary>
    /// <remarks>
    /// A host receives a remote player's vehicle change as a server call, a client call or both, and the game passes
    /// the same old and new vehicle each time. Players and vehicles are told apart by a key (the Unity instance id at
    /// runtime) rather than by object equality, which differs between Mono and IL2CPP wrappers.
    /// </remarks>
    /// <typeparam name="TVehicle">The vehicle object handed back as left or entered.</typeparam>
    internal sealed class RemoteVehicleTracker<TVehicle> where TVehicle : class
    {
        private readonly Dictionary<int, (int Key, TVehicle Vehicle)> _current =
            new Dictionary<int, (int Key, TVehicle Vehicle)>();

        /// <summary>Number of players that are in a vehicle as far as the tracker knows.</summary>
        internal int Count => _current.Count;

        /// <summary>
        /// Records the vehicle the game reports for a player and returns what changed against the last report.
        /// </summary>
        /// <param name="playerKey">Key of the player.</param>
        /// <param name="vehicle">The vehicle the player is in now, or null when the player is in none.</param>
        /// <param name="vehicleKey">Key of <paramref name="vehicle"/>; ignored when it is null.</param>
        /// <returns>The vehicle left and the vehicle entered; both null when nothing changed.</returns>
        internal VehicleChange Apply(int playerKey, TVehicle? vehicle, int vehicleKey)
        {
            var hadVehicle = _current.TryGetValue(playerKey, out var known);
            if (vehicle == null)
            {
                if (!hadVehicle)
                    return default;
                _current.Remove(playerKey);
                return new VehicleChange(known.Vehicle, null);
            }

            if (hadVehicle && known.Key == vehicleKey)
                return default;
            _current[playerKey] = (vehicleKey, vehicle);
            return new VehicleChange(hadVehicle ? known.Vehicle : null, vehicle);
        }

        /// <summary>Forgets a player, for example when it despawns.</summary>
        /// <returns>True when the player was in a vehicle as far as the tracker knew.</returns>
        internal bool Forget(int playerKey) => _current.Remove(playerKey);

        /// <summary>Forgets every player.</summary>
        internal void Clear() => _current.Clear();

        /// <summary>The result of <see cref="Apply"/>.</summary>
        internal readonly struct VehicleChange
        {
            internal VehicleChange(TVehicle? left, TVehicle? entered)
            {
                Left = left;
                Entered = entered;
            }

            /// <summary>The vehicle the player left, or null.</summary>
            internal TVehicle? Left { get; }

            /// <summary>The vehicle the player entered, or null.</summary>
            internal TVehicle? Entered { get; }

            /// <summary>Whether the player left or entered a vehicle.</summary>
            internal bool Changed => Left != null || Entered != null;
        }
    }
}
