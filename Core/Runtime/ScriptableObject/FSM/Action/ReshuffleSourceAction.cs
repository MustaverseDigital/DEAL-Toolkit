using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Reshuffle Source", fileName = "ReshuffleSourceAction")]
    [DealBlock(DealBlockIntent.Setup,
        "Refreshes a card source such as the draw pile: forgets its current selection and reshuffles it if that source is set to shuffle on refresh; no card moves.",
        "重整一個牌源（例如抽牌堆）：清除目前的選取，牌源設成重整時洗牌就重新洗牌；不會移動任何牌。")]
    public class ReshuffleSourceAction : ScriptableAction
    {
        [SerializeField] private int actorIndex;

        public override void Execute(DealFSM smc)
        {
            var actorTile = DealEngine.Instance.ActiveSystemTileArray[actorIndex];
            actorTile.OnRefreshData();
        }
    }
}