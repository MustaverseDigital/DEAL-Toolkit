using System;

namespace Mustaverse.DEAL.FSM
{
    public enum ActionActor
    {
        NextPlayer,
        CurrentPlayer,
        LastPlayer,
        SpecificPlayer,
        AllPlayer,
        SystemTile,
        SystemDeck,
        Host,
        LocalPlayer,

        /// <summary>
        /// Targets <c>DealEngine.EnemyEntityArray</c> — authoritative
        /// CombatantEntity instances (HP, intent, status owner). Replaces the
        /// legacy "boss HP lives on SystemDeck[0]" pattern. Use specificIndex
        /// to pick which enemy slot.
        /// </summary>
        EnemyEntity,
    }
    
    [Serializable]
    public class ActionActorParams
    {
        public ActionActor type;
        public int[] specificIndex;
        public int indexOffset;
        public int subDeckIndex;
    }
}