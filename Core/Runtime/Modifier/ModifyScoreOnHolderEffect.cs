using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Command;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    [CreateAssetMenu(fileName = "ModifyScoreOnHolderEffect", menuName = "DEAL/Modifier/Effect/Modify Score On Holder")]
    [DealBlock(DealBlockIntent.Score,
        "Changes a named score on the card's holder: add, subtract, multiply, divide, set, or scale by a per-mille rate (1500 = ×1.5).",
        "改變持牌者的指定分數：加、減、乘、除、設定，或乘上千分比倍率（1500 = ×1.5）。")]
    public partial class ModifyScoreOnHolderEffect : ModifierEffect
    {
        public override string Describe() => scoreKey + " " + DealText.Change(scoreOperation, scoreValue);

        public string scoreKey;
        public NumberModifyType scoreOperation;
        public int scoreValue;
        public Color displayColor = Color.white;

        /// <summary>這次結算實際使用的數值(付費版含 Slot 3 共鳴加成);範圍外就是 <see cref="scoreValue"/>。</summary>
        protected int EffectiveValue
        {
            get
            {
                int value = scoreValue;
                BoostValue(ref value);
                return value;
            }
        }

        /// <summary>Paid edition: the card's affix resonance on the value, while its traits are being walked.</summary>
        partial void BoostValue(ref int value);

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
                    EffectiveValue,
                    source != null ? NetworkEventSystem.GetUniqueId(source) : -1
                );
                CommandProcessor.Instance.Execute(cmd);
            }
            else
            {
                var score = (int)scoreProperty.value;
                // Same floor semantics as the command path (e.g. Multiplier >= 1).
                var newScore = CommandProcessor.ClampToFloor(scoreKey, CalculateScore(score));
                holder.SetCustomProperty(scoreKey, new GenericProperty
                {
                    type = GlobalEnum.PropertyType.Int,
                    value = newScore
                });
            }
        }

        private int CalculateScore(int currentScore) =>
            NumberModifyMath.Apply(currentScore, scoreOperation, EffectiveValue);
    }
}