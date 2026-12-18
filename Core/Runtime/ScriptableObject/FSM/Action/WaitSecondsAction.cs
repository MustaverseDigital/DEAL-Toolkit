using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Event/Wait Seconds", fileName = "WaitSecondsAction")]
    [DealBlock(DealBlockIntent.TurnAndFlow,
        "Pauses the game flow for the chosen number of seconds, provided the next transition waits on EndOfSystemLockCondition; nothing is shown on screen.",
        "讓遊戲流程暫停指定秒數，前提是下一個轉換有檢查 EndOfSystemLockCondition；畫面上不會顯示倒數。",
        Notes = "Pair it with EndOfSystemLockCondition on the transition that leaves the state.",
        NotesZh = "在離開這個狀態的轉換上搭配 EndOfSystemLockCondition。")]
    public class WaitSecondsAction : ScriptableAction
    {
        [SerializeField] private float countDown;
        public override void Execute(DealFSM smc)
        {

            smc.RequestTimedLock(countDown);
        }
    }
}