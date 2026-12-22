using S1API.GameAccess;
#if (IL2CPPMELON)
using S1AvatarFramework = Il2CppScheduleOne.AvatarFramework;
#elif MONOMELON
using S1AvatarFramework = ScheduleOne.AvatarFramework;
#endif

using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace S1API.Avatar
{
    /// <summary>
    /// Modder-facing wrapper for an Avatar component in the game.
    /// Provides access to avatar appearance and state without exposing game types.
    /// </summary>
    public sealed class Avatar
    {
        /// <summary>
        /// INTERNAL: Reference to the game Avatar instance.
        /// </summary>
        internal readonly S1AvatarFramework.Avatar S1Avatar;

        /// <summary>
        /// Gets the game's avatar that this wrapper represents.
        /// </summary>
        /// <remarks>
        /// The game type in this signature is the game's own class on Mono and its <c>Il2Cpp</c> proxy on IL2CPP.
        /// A mod that calls this member is tied to the runtime it was compiled for, unless it is built with the
        /// S1Interop source compiler.
        /// </remarks>
        /// <returns>The wrapped game avatar.</returns>
        [DirectGameAccess]
        public S1AvatarFramework.Avatar ToS1() =>
            this.S1Avatar;

        /// <summary>
        /// INTERNAL: Constructor to create a wrapper from a game Avatar instance.
        /// </summary>
        /// <param name="avatar">The game Avatar instance to wrap.</param>
        internal Avatar(S1AvatarFramework.Avatar avatar)
        {
            S1Avatar = avatar;
        }

        /// <summary>
        /// The GameObject associated with this avatar.
        /// </summary>
        public GameObject? GameObject =>
            S1Avatar?.gameObject;

        /// <summary>
        /// Whether the avatar GameObject is active.
        /// </summary>
        public bool IsActive =>
            S1Avatar != null && S1Avatar.gameObject != null && S1Avatar.gameObject.activeSelf;

        /// <summary>
        /// Loads avatar settings onto this avatar.
        /// </summary>
        /// <param name="settings">The avatar settings to load.</param>
        public void LoadAvatarSettings(AvatarSettings settings)
        {
            if (S1Avatar == null || settings?.S1AvatarSettings == null)
                return;

            Internal.Compatibility.AvatarCompatibility.ApplyLegacySettings(
                S1Avatar,
                settings.S1AvatarSettings);
        }

        /// <summary>
        /// Finds all Avatar instances in the current scene.
        /// </summary>
        /// <param name="includeInactive">Whether to include inactive GameObjects in the search.</param>
        /// <returns>An array of Avatar wrappers found in the scene.</returns>
        public static Avatar[] FindInScene(bool includeInactive = false)
        {
#if IL2CPPMELON
            var avatars = Object.FindObjectsOfType<S1AvatarFramework.Avatar>(includeInactive);
#elif MONOMELON
            var avatars = Object.FindObjectsOfType<S1AvatarFramework.Avatar>(includeInactive);
#else
            var avatars = System.Array.Empty<S1AvatarFramework.Avatar>();
#endif
            if (avatars == null || avatars.Length == 0)
                return System.Array.Empty<Avatar>();

            return avatars
                .Where(a => a != null)
                .Select(a => new Avatar(a))
                .ToArray();
        }
    }
}

