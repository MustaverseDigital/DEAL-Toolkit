using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    public abstract class ModifyPlayerPropertyAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams actor;
        [SerializeField] private string actorPropertyName;
        
        [SerializeField] private ActionActorParams refActor;
        [SerializeField] private string refActorPropertyName;

        public override void Execute(DealFSM smc)
        {
            var actorDecks = smc.GetActorDeck(actor);
            var refDecks = smc.GetActorDeck(refActor);
            if (actorDecks == null || refDecks == null)
            {
                DealLogger.LogWarning(LogCategory.FSM,
                    $"ModifyPlayerPropertyAction '{name}': actor or refActor resolved to null " +
                    $"(actor {actor.type}/sub {actor.subDeckIndex} → {(actorDecks == null ? "null" : "ok")}, " +
                    $"refActor {refActor.type}/sub {refActor.subDeckIndex} → {(refDecks == null ? "null" : "ok")}). " +
                    $"Likely LocalPlayer not initialized yet.");
                return;
            }
            foreach (var deck in actorDecks)
            {
                foreach (var refDeck in refDecks)
                {
                    var originalProp = deck.GetCustomProperty(actorPropertyName);
                    var refProp = refDeck.GetCustomProperty(refActorPropertyName);
                    if (IsTypeMatch(originalProp, refProp))
                    {
                        deck.SetCustomProperty(actorPropertyName, GetUpdatedPropertyValue(originalProp, refProp));
                    }
                    else
                    {
                        DealLogger.LogError(LogCategory.FSM, "Type mismatch.");
                    }
                }
            }
        }

        protected abstract GenericProperty GetUpdatedPropertyValue(GenericProperty originalProp, GenericProperty refProp);
        protected abstract bool IsTypeMatch(GenericProperty originalValue, GenericProperty refValue);
    }
}