using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Status;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary>
    /// FSM action that clears every active status for a fresh battle.
    /// Place on the battle's start state so a restart into the same stage
    /// (Win/Lose → RestartGame → Start) doesn't carry the previous run's
    /// buffs and debuffs — the engine only resets the StatusManager before
    /// the FSM's very first start, not on an in-FSM restart.
    /// Removal goes through the normal path, so buff bars clear and
    /// self-reversing effects (e.g. enemy strength buffs) are undone.
    /// </summary>
    [CreateAssetMenu(fileName = "ResetStatusAction", menuName = "DEAL/FSM/Action/Status/Reset Statuses")]
    [DealBlock(DealBlockIntent.Status,
        "Removes every active status and clears the battle counters, so a restarted battle starts clean.",
        "清除所有狀態並重置戰鬥計數，讓重新開始的戰鬥從乾淨的狀態開始。",
        Notes = "Place it on the battle's start state.",
        NotesZh = "放在戰鬥的起始狀態上。")]
    public class ResetStatusAction : ScriptableAction
    {
        public override void Execute(DealFSM smc)
        {
            var manager = StatusManager.Require(nameof(ResetStatusAction));
            if (manager == null) return;

            manager.ResetAll();
        }
    }
}
