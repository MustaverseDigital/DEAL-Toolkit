using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Deal To Dest Post", fileName = "DealToDestPostAction")]
    public class DealToDestPostAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams subjectActorParams;
        [SerializeField] private DealToDestTarget[] targets;

        public override void Execute(DealFSM smc)
        {
            var actorAvatar = smc.GetActorAvatar(subjectActorParams);
            var actorDeck = smc.GetActorDeck(subjectActorParams)[0];
            
            // Equivalent of :
            // var newOwnerList = new List<(CardHolder, int)>();
            // foreach (var target in targets)
            // {
            //     var targetDeck = smc.GetActorDeck(target.actor, target.actorParams)[0];
            //     newOwnerList.Add((targetDeck, target.count));
            // }
            var newOwnerList = (from target in targets let targetDeck = smc.GetActorDeck(target.targetActorParams)[0] select (targetDeck, target.count)).ToList();
            
            smc.ExecuteMultiCardTransfer(actorAvatar, actorDeck, newOwnerList);
        }
    }

    [Serializable]
    public class DealToDestTarget
    {
        public ActionActorParams targetActorParams;
        public int count;
    }
}