namespace Mustaverse.DEAL.FSM
{
    [System.Serializable]
    public struct StateTransition
    {
        public ScriptableState OriginState;
        public ScriptableCondition[] Conditions;
        public ScriptableState TrueState;
        public ScriptableState FalseState;
    }
}