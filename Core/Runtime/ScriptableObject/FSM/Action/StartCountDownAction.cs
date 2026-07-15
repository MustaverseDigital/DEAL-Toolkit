using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Player/Start Countdown", fileName = "StartCountDownAction")]
    public class StartCountDownAction : ScriptableAction
    {
        [SerializeField] private float countDown;
        public override void Execute(DealFSM smc)
        {

            smc.RequestTimedLock(countDown);
        }
    }
}