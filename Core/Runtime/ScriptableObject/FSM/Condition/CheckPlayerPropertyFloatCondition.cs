using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Check Player Property Float", fileName = "CheckPlayerPropertyFloat_Condition")]
    public class CheckPlayerPropertyFloatCondition : CheckPlayerPropertyCondition
    {
        [SerializeField] private ComparePatternType compareType = ComparePatternType.PointEqual;
        [SerializeField] private float propertyValue;
        protected override object rawPropertyValue => propertyValue;

        protected override bool CheckProperty(GenericProperty subjectProp, object controlValue)
        {
            var subjectFloat = (float) subjectProp.value;
            var controlFloat = (float) controlValue;
            
            return (compareType.HasFlag(ComparePatternType.PointLarger) && subjectFloat > controlFloat) ||
                   (compareType.HasFlag(ComparePatternType.PointSmaller) && subjectFloat < controlFloat) ||
                   (compareType.HasFlag(ComparePatternType.PointEqual) && subjectFloat == controlFloat);
        }
    }
}
