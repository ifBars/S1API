using UnityEngine;

namespace S1API.Entities
{
    /// <summary>
    /// Data of an NPC that is about to initialize, as passed to <see cref="NPC.OnInitializing"/>.
    /// </summary>
    public sealed class NPCInitializingArgs
    {
        private readonly Sprite? _originalMugshot;

        internal NPCInitializingArgs(string id, Sprite? mugshot)
        {
            Id = id;
            Mugshot = mugshot;
            _originalMugshot = mugshot;
        }

        /// <summary>
        /// The id of the NPC. For an employee this is the placeholder id of its prefab, as the game assigns the real
        /// id after initializing it.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// The mugshot the NPC initializes with. Set it to replace the mugshot; the game reads it after all handlers
        /// ran. Null keeps the game's mugshot rather than removing it.
        /// </summary>
        /// <remarks>
        /// S1API passes the sprite on as is and does not keep or destroy it; reuse one sprite per id, as the event is
        /// raised again every time the NPC initializes.
        /// </remarks>
        public Sprite? Mugshot { get; set; }

        /// <summary>
        /// Gets the mugshot to write back into the NPC's data: false when no handler changed it or a handler set it to
        /// null, which keeps the game's mugshot.
        /// </summary>
        internal bool TryGetReplacement(out Sprite replacement)
        {
            replacement = Mugshot!;
            return !(Mugshot is null) && !ReferenceEquals(Mugshot, _originalMugshot);
        }
    }
}
