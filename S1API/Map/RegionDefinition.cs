using S1API.Leveling;
using UnityEngine;

namespace S1API.Map
{
    /// <summary>
    /// Describes a map region added by a mod. Pass it to <see cref="Regions.Register"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// S1API copies the definition when it is registered; changing the instance afterwards has no effect until it is
    /// registered again.
    /// </para>
    /// <para>
    /// A custom region has no delivery locations. A customer whose <see cref="global::S1API.Entities.NPC.Region"/> is a custom
    /// region gets no deals from the game, which looks for a free delivery location of the customer's region and logs
    /// "No unscheduled delivery locations" when there is none. Keep customers in a vanilla region, or give the
    /// customer prefab the game's <c>OverrideCustomerDealLocation</c> component.
    /// </para>
    /// </remarks>
    public sealed class RegionDefinition
    {
        /// <summary>
        /// Stable identifier of the region. S1API keys the region's save data by it, so it must not change between
        /// versions of the mod. Compared without regard to case.
        /// </summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>
        /// Display name of the region in the map, the contacts app and the unlock notice.
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// The rank that unlocks the region when the player reaches its first tier. <see cref="Rank.StreetRat"/>, the
        /// default, unlocks the region from the start. Null never unlocks it by rank; use
        /// <see cref="RegionHandle.Unlock"/> instead.
        /// </summary>
        public Rank? UnlockRank { get; set; } = Rank.StreetRat;

        /// <summary>
        /// Cartel influence in the region on a new save, from 0 to 1. A save that already holds the region keeps its
        /// own value.
        /// </summary>
        public float StartInfluence { get; set; }

        /// <summary>
        /// Picture shown in the "region unlocked" notice. Optional.
        /// </summary>
        public Sprite? UnlockNoticeImage { get; set; }

        /// <summary>
        /// Outline of the region on the ground, at least three points. Each point is a world position with x as world x and y as world z. The game
        /// asks this outline which region a position belongs to.
        /// </summary>
        public Vector2[] Polygon { get; set; } = new Vector2[0];

        /// <summary>
        /// The vanilla region whose regional cartel activities the region uses, since the game defines activities per
        /// vanilla region only. Defaults to <see cref="Region.Northtown"/>.
        /// </summary>
        public Region StandIn { get; set; } = Region.Northtown;
    }
}
