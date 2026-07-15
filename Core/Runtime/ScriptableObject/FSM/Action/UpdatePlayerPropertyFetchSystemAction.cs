using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Player/Fetch System Property", fileName = "UpdatePlayerPropertyFetchSystem_Action")]
    public class UpdatePlayerPropertyFetchSystemAction : UpdatePlayerPropertyAction
    {
        [Tooltip("Strategy that computes the system-derived value to write. Add your own by " +
                 "subclassing SystemPropertyProviderSO — no engine edit needed.")]
        [SerializeField] private SystemPropertyProviderSO provider;

        protected override GenericProperty GetUpdatedPropertyValue(GenericProperty originalValue)
        {
            if (provider == null)
            {
                DealLogger.LogWarning(LogCategory.FSM,
                    $"UpdatePlayerPropertyFetchSystemAction '{name}': no SystemPropertyProvider assigned.");
                return originalValue;
            }
            return provider.Resolve(smcReference);
        }

        protected override bool IsTypeMatch(GenericProperty originalValue)
        {
            return true;
        }

        protected override GenericProperty CreateProperty()
        {
            return new GenericProperty();
        }
    }
}