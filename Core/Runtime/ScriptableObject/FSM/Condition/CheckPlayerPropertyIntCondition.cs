using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Check Player Property Int", fileName = "CheckPlayerPropertyInt_Condition")]
    public class CheckPlayerPropertyIntCondition : CheckPlayerPropertyCondition
    {
        [SerializeField] private ComparePatternType compareType = ComparePatternType.PointEqual;
        [SerializeField] private int propertyValue;
        protected override object rawPropertyValue => propertyValue;

        protected override bool CheckProperty(GenericProperty subjectProp, object controlValue)
        {
            var subjectInt = (int) subjectProp.value;
            var controlInt = (int) controlValue;
            
            return (compareType.HasFlag(ComparePatternType.PointLarger) && subjectInt > controlInt) ||
                   (compareType.HasFlag(ComparePatternType.PointSmaller) && subjectInt < controlInt) ||
                   (compareType.HasFlag(ComparePatternType.PointEqual) && subjectInt == controlInt);
        }
    }
}