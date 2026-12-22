using S1API.GameAccess;
#if (IL2CPPMELON)
using S1Economy = Il2CppScheduleOne.Economy;
#elif MONOMELON
using S1Economy = ScheduleOne.Economy;
#endif

using System.Linq;
using S1API.Internal.Abstraction;
using S1API.Internal.Localization;
using S1API.Map;
using S1API.Storages;
using UnityEngine;

namespace S1API.DeadDrops
{
    /// <summary>
    /// Represents a dead drop in the scene.
    /// </summary>
    public class DeadDropInstance : IGUIDReference
    {
        /// <summary>
        /// INTERNAL: Stores a reference to the game dead drop instance.
        /// </summary>
        internal readonly S1Economy.DeadDrop S1DeadDrop;

        /// <summary>
        /// Gets the game's dead drop that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game dead drop.</returns>
        [DirectGameAccess]
        public S1Economy.DeadDrop ToS1() =>
            this.S1DeadDrop;

        /// <summary>
        /// The cached storage instance.
        /// </summary>
        private StorageInstance? _cachedStorage;

        /// <summary>
        /// INTERNAL: Instances a new dead drop from the game dead drop instance.
        /// </summary>
        /// <param name="deadDrop">The game dead drop instance.</param>
        internal DeadDropInstance(S1Economy.DeadDrop deadDrop) =>
            S1DeadDrop = deadDrop;

        /// <summary>
        /// INTERNAL: Gets a dead drop from a GUID value.
        /// </summary>
        /// <param name="guid"></param>
        /// <returns></returns>
        internal static DeadDropInstance? GetFromGUID(string guid) =>
            DeadDropManager.All.FirstOrDefault(deadDrop => deadDrop.GUID == guid);

        /// <summary>
        /// The unique identifier assigned for this dead drop.
        /// </summary>
        public string GUID =>
            S1DeadDrop.GUID.ToString();

        /// <summary>
        /// The display name of the dead drop.
        /// </summary>
        /// <remarks>Since game 0.4.8 this is localized and follows the game language.</remarks>
        public string Name =>
            SourceText.GetDisplay(S1DeadDrop.LocalizedName);

        /// <summary>
        /// The descriptive label or location hint for the dead drop.
        /// </summary>
        /// <remarks>Since game 0.4.8 this is localized and follows the game language.</remarks>
        public string Description =>
            SourceText.GetDisplay(S1DeadDrop.LocalizedDescription);

        /// <summary>
        /// The region this dead drop belongs to.
        /// </summary>
        /// <remarks>
        /// For a dead drop inside a region registered through <see cref="global::S1API.Map.Regions.Register"/> this is a value
        /// outside the named <see cref="Region"/> members; see <see cref="global::S1API.Map.RegionHandle.Value"/>.
        /// </remarks>
        public Region Region =>
            (Region)(int)S1DeadDrop.Region;

        /// <summary>
        /// The storage container associated with this dead drop.
        /// </summary>
        public StorageInstance Storage =>
            _cachedStorage ??= new StorageInstance(S1DeadDrop.Storage);

        /// <summary>
        /// The current number of items stored in the dead drop.
        /// </summary>
        public int ItemCount =>
            S1DeadDrop.Storage.ItemCount;

        /// <summary>
        /// Whether the dead drop contains no items.
        /// </summary>
        public bool IsEmpty =>
            ItemCount == 0;

        /// <summary>
        /// The world position of the dead drop.
        /// </summary>
        public Vector3 Position =>
            S1DeadDrop.transform.position;
    }
}

