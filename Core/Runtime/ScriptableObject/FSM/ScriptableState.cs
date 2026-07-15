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
            foreach (var action in entryActions)
            {
                // TODO: null action check?
                action.Execute(smc);
            }
        }

        public void OnExitState(DealFSM smc)
        {
            foreach (var action in exitActions)
            {
                action.Execute(smc);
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