using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Player/Update Property Int", fileName = "UpdatePlayerPropertyInt_Action")]

    public class UpdatePlayerPropertyIntAction : UpdatePlayerPropertyAction
    {
        [SerializeField] private NumberModifyType propertyValueAction;
        [SerializeField] private int propertyValue;

        protected override GenericProperty GetUpdatedPropertyValue(GenericProperty originalProp)
        {
            var originalInt = (int) originalProp.value;
            var result = CalculateInt(originalInt, propertyValue);
            return new GenericProperty()
            {
                type = GlobalEnum.PropertyType.Int,
                value = result
            };
        }

        protected override bool IsTypeMatch(GenericProperty originalValue)
        {
            return originalValue.type == GlobalEnum.PropertyType.Int;
        }

        protected override GenericProperty CreateProperty()
        {
            return new GenericProperty()
            {
                type = GlobalEnum.PropertyType.Int,
                value = 0
            };
        }
        
        private int CalculateInt(int originalInt, int refInt)
        {
            switch (propertyValueAction)
            {
                case NumberModifyType.Add:
                    return originalInt + refInt;
                case NumberModifyType.Minus:
                    return originalInt - refInt;
                case NumberModifyType.Divide:
                    return originalInt / refInt;
                case NumberModifyType.Multiply:
                    return originalInt * refInt;
                case NumberModifyType.Set:
                default:
                    return refInt;
            }
        }
    }
}