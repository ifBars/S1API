namespace S1API.Entities
{
    /// <summary>
    /// A player's hit on an NPC, as passed to <see cref="NPC.OnAnyAttackedByPlayer"/>.
    /// </summary>
    public sealed class NPCAttackedByPlayerArgs
    {
        internal NPCAttackedByPlayerArgs(NPC npc, Player? attacker)
        {
            NPC = npc;
            Attacker = attacker;
        }

        /// <summary>The NPC that was hit.</summary>
        public NPC NPC { get; }

        /// <summary>The player who hit the NPC, or null when S1API has no wrapper for that player.</summary>
        public Player? Attacker { get; }
    }
}
