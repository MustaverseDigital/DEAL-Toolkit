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
