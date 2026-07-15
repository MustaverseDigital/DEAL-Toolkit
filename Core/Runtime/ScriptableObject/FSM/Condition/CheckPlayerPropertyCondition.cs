using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    public abstract class CheckPlayerPropertyCondition : ScriptableCondition
    {
        [SerializeField] private ActionActorParams subjectActorParams;
        [SerializeField] private string propertyName;
        protected abstract object rawPropertyValue { get; }

        public override bool Verify(DealFSM smc)
        {
            var checkDecks = smc.GetActorDeck(subjectActorParams);
            foreach (var deck in checkDecks)
            {
                if (deck.CustomProperties.ContainsKey(propertyName))
                {
                    var subjectProp = deck.GetCustomProperty(propertyName);
                    var controlValue = rawPropertyValue;
                    if (CheckProperty(subjectProp, controlValue))
                    {
                        continue;
                    }
                }
                else
                {
                    DealLogger.LogError(LogCategory.FSM, $"False, no such property {propertyName} in {deck.name}");
                }
                
                return false;
            }
            return true;
        }

        protected virtual bool CheckProperty(GenericProperty subjectProp, object controlValue)
        {
            return subjectProp.value == controlValue;
        }
    }
}