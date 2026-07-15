using Mustaverse.DEAL.Command;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    [CreateAssetMenu(fileName = "ModifyScoreOnHolderEffect", menuName = "DEAL/Modifier/Effect/Modify Score On Holder")]
    public class ModifyScoreOnHolderEffect : ModifierEffect
    {
        public string scoreKey;
        public NumberModifyType scoreOperation;
        public int scoreValue;
        public Color displayColor = Color.white;

        protected override void ApplyOnHolder(BaseCard source, CardHolder holder)
        {
            if (holder == null)
            {
                DealLogger.LogError(LogCategory.GameLogic, "Avatar is null. Cannot apply ModifyScoreOnHolderEffect.");
                return;
            }

            var scoreProperty = holder.GetCustomProperty(scoreKey);
            if (scoreProperty == null)
            {
                DealLogger.LogError(LogCategory.GameLogic, $"Score property '{scoreKey}' not found on the holder.");
                return;
            }
            if (scoreProperty.type != GlobalEnum.PropertyType.Int)
            {
                DealLogger.LogError(LogCategory.GameLogic, $"Score property '{scoreKey}' is not of type Int.");
                return;
            }

            // Route through CommandProcessor for logging/replay when available,
            // fall back to direct mutation otherwise (backward compatible).
            if (CommandProcessor.Instance != null)
            {
                var cmd = GameCommand.ModifyProperty(
                    NetworkEventSystem.GetUniqueId(holder),
                    scoreKey,
                    scoreOperation,
                    scoreValue,
                    source != null ? NetworkEventSystem.GetUniqueId(source) : -1
                );
                CommandProcessor.Instance.Execute(cmd);
            }
            else
            {
                var score = (int)scoreProperty.value;
                var newScore = CalculateScore(score);
                holder.SetCustomProperty(scoreKey, new GenericProperty
                {
                    type = GlobalEnum.PropertyType.Int,
                    value = newScore
                });
            }
        }

        private int CalculateScore(int currentScore)
        {
            return scoreOperation switch
            {
                NumberModifyType.Add => currentScore + scoreValue,
                NumberModifyType.Minus => currentScore - scoreValue,
                NumberModifyType.Multiply => currentScore * scoreValue,
                NumberModifyType.Divide => currentScore / scoreValue,
                NumberModifyType.Set => scoreValue,
                _ => currentScore
            };
        }
    }
}