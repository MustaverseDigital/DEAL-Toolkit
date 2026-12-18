using UnityEngine;

namespace Mustaverse.DEAL.FSM
{
    [CreateAssetMenu(menuName = "DEAL/FSM/State", fileName = "State")]
    public class ScriptableState : ScriptableObject
    {
        [SerializeField] private ScriptableAction[] entryActions;
        [SerializeField] private ScriptableAction[] exitActions;
        [SerializeField] private ScriptableAction[] updateActions;

        public void OnEnterState(DealFSM smc)
        {
            for (var i = 0; i < entryActions.Length; i++)
            {
                // TODO: null action check?
                entryActions[i].Execute(smc);
                DealNotices.RaiseStep(smc, this, entryActions[i], DealNotices.StepList.Entry, i);
            }
        }

        public void OnExitState(DealFSM smc)
        {
            for (var i = 0; i < exitActions.Length; i++)
            {
                exitActions[i].Execute(smc);
                DealNotices.RaiseStep(smc, this, exitActions[i], DealNotices.StepList.Exit, i);
            }
        }

        public void OnUpdateState(DealFSM smc)
        {
            foreach (var action in updateActions)
            {
                action.Execute(smc);
            }
        }

    }
}