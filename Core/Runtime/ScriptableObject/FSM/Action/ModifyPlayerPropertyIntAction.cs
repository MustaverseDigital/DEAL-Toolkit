using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Player/Modify Property Int", fileName = "ModifyPlayerPropertyIntAction")]

    public class ModifyPlayerPropertyIntAction : ModifyPlayerPropertyAction
    {
        [SerializeField] private NumberModifyType propertyValueAction;
        
        protected override GenericProperty GetUpdatedPropertyValue(GenericProperty originalProp, GenericProperty refProp)
        {
            var originalInt = (int) originalProp.value;
            var refInt = (int) refProp.value;
            var result = CalculateInt(originalInt, refInt);
            return new GenericProperty()
            {
                type = GlobalEnum.PropertyType.Int,
                value = result
            };
        }

        protected override bool IsTypeMatch(GenericProperty originalValue, GenericProperty refValue)
        {
            return originalValue.type == GlobalEnum.PropertyType.Int && refValue.type == GlobalEnum.PropertyType.Int;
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