using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Event/Set System Lock", fileName = "SetSystemLockAction")]
    [DealBlock(DealBlockIntent.TurnAndFlow,
        "Turns the system wait lock on or off by hand; EndOfSystemLockCondition stays false while the lock is on.",
        "手動開啟或關閉系統等待鎖；鎖開著時 EndOfSystemLockCondition 不會成立。",
        Notes = "EndOfSystemLockCondition is true once the lock is off.",
        NotesZh = "鎖關閉後 EndOfSystemLockCondition 才會成立。")]
    public class SetSystemLockAction : ScriptableAction
    {
        [Tooltip("On: the flow waits at transitions that check EndOfSystemLockCondition. Off: it may go on.")]
        [SerializeField] private bool locked;

        public override string Describe() => locked
            ? DealText.Pick("turn the system lock on", "開啟系統等待鎖")
            : DealText.Pick("turn the system lock off", "關閉系統等待鎖");

        public override void Execute(DealFSM smc)
        {
            smc.WaitSystemLock = locked;
        }
    }
}
