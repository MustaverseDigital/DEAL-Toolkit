using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Player/Update Property Float", fileName = "UpdatePlayerPropertyFloat_Action")]

    public class UpdatePlayerPropertyFloatAction : UpdatePlayerPropertyAction
    {
        [SerializeField] private NumberModifyType propertyValueAction;
        [SerializeField] private float propertyValue;

        protected override GenericProperty GetUpdatedPropertyValue(GenericProperty originalProp)
        {
            var originalFloat = (float) originalProp.value;
            var result = CalculateFloat(originalFloat, propertyValue);
            return new GenericProperty()
            {
                type = GlobalEnum.PropertyType.Float,
                value = result
            };
        }

        protected override bool IsTypeMatch(GenericProperty originalValue)
        {
            return originalValue.type == GlobalEnum.PropertyType.Float;
        }

        protected override GenericProperty CreateProperty()
        {
            return new GenericProperty()
            {
                type = GlobalEnum.PropertyType.Float,
                value = 0f
            };
        }
        
        private float CalculateFloat(float originalFloat, float refFloat)
        {
            switch (propertyValueAction)
            {
                case NumberModifyType.Add:
                    return originalFloat + refFloat;
                case NumberModifyType.Minus:
                    return originalFloat - refFloat;
                case NumberModifyType.Divide:
                    return originalFloat / refFloat;
                case NumberModifyType.Multiply:
                    return originalFloat * refFloat;
                case NumberModifyType.Set:
                default:
                    return refFloat;
            }
        }
    }
}