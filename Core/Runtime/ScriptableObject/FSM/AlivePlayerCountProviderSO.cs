using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM
{
    /// <summary>
    /// Built-in <see cref="SystemPropertyProviderSO"/> that yields the number of players still
    /// alive (<see cref="DealFSM.AlivePlayerCount"/>) as an Int property. This is the engine's
    /// replacement for the former <c>SystemProperty.AlivePlayer</c> enum value.
    /// </summary>
    [CreateAssetMenu(
        menuName = "DEAL/FSM/System Property/Alive Player Count",
        fileName = "AlivePlayerCountProvider")]
    [DealBlock(DealBlockIntent.Data,
        "Supplies the number of players who have not been eliminated.",
        "提供還沒被淘汰的玩家人數。")]
    public class AlivePlayerCountProviderSO : SystemPropertyProviderSO
    {
        public override GenericProperty Resolve(DealFSM smc)
        {
            return new GenericProperty
            {
                type = GlobalEnum.PropertyType.Int,
                value = smc != null ? smc.AlivePlayerCount : 0
            };
        }
    }
}
