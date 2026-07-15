using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Reset Tile", fileName = "ResetTileAction")]
    public class ResetTileAction : ScriptableAction
    {
        [SerializeField] private int actorIndex;

        public override void Execute(DealFSM smc)
        {
            var actorTile = DealEngine.Instance.ActiveSystemTileArray[actorIndex];
            actorTile.OnRefreshData();
        }
    }
}