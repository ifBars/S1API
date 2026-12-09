using System;
using S1API.Internal.Vehicles;

namespace S1API.Vehicles
{
    public static partial class VehicleRegistry
    {
        /// <summary>
        /// Raised after the game's vehicle manager has taken every registered type, once per world load and once
        /// after a type registered while a world is already loaded.
        /// </summary>
        public static event Action? OnTypesRegistered;

        /// <summary>
        /// Registers a new vehicle type cloned from a vanilla vehicle. Call it once, for example in
        /// <c>OnInitializeMelon</c>. The type is built when the game's vehicle manager wakes up, or at once when a
        /// world is already loaded. In co-op, register in <c>OnInitializeMelon</c>: a type registered after the world
        /// loaded can get a different FishNet prefab ID on host and client, and S1API logs a warning for it.
        /// </summary>
        /// <remarks>
        /// A save stores only the vehicle code. When the mod that registered a code is removed, the game cannot
        /// spawn that vehicle: S1API skips it with one warning per code, the vehicles after it still load, and the
        /// next save no longer contains it. Keep registering the type to keep its vehicles.
        /// </remarks>
        /// <param name="definition">The type to add.</param>
        /// <returns>
        /// False when the definition is invalid or its code is taken, or, with a world already loaded, when the type
        /// could not be built (for example the code is used by a vanilla vehicle) or added. The reason is logged as an
        /// error. A type whose add threw stays registered and is retried on the next world load. Before a world has
        /// loaded, true means the type is queued: the base and vanilla-code checks run when the vehicle manager wakes.
        /// </returns>
        public static bool RegisterType(VehicleTypeDefinition definition) => VehicleTypeRuntime.Register(definition);

        /// <summary>
        /// True when a mod registered a type with this code and building it has not failed. Compared without case.
        /// </summary>
        /// <param name="code">The vehicle code to look up. Surrounding whitespace is ignored.</param>
        /// <returns>
        /// False for a blank or unknown code, for a type whose build failed, and for a type whose last add threw
        /// until a later world load adds it.
        /// </returns>
        public static bool IsTypeRegistered(string code) => VehicleTypeRuntime.IsRegistered(code);

        internal static void RaiseTypesRegistered()
        {
            Action? handlers = OnTypesRegistered;
            if (handlers == null)
                return;

            foreach (Delegate handler in handlers.GetInvocationList())
            {
                try
                {
                    ((Action)handler)();
                }
                catch (Exception ex)
                {
                    VehicleTypeRuntime.Fail($"OnTypesRegistered handler of {VehicleTypeRuntime.OwnerOf(handler)} threw. {ex}");
                }
            }
        }
    }
}
