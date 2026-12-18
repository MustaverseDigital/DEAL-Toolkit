using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.Command;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Modifier
{
    /// <summary>
    /// 「一張卡上的哪些特性觸發、拿哪些檢查卡」的唯一實作。
    ///
    /// TriggerHandModifierAction 的正式結算、傷害預覽、寶石讀數都走這裡;
    /// 它不依賴場景(檢查卡由呼叫端的委派收集),所以主詞條 + 第二 + 第三詞條
    /// 的疊加規則可以直接在 EditMode 測試裡驗證。
    ///
    /// 規則:
    /// - 依卡上特性順序走訪(主詞條 → 第二 → 第三),只看 <paramref name="type"/> 相同的特性。
    /// - 互斥群組依 (卡片, 群組) 判定(<see cref="ModifierChoiceRegistry"/>),
    ///   不同群組互不干擾。
    /// - 每個特性各自重新收集檢查卡;條件就地篩選,篩完的清單就是效果的套用目標。
    /// - 成立的特性記進 <see cref="ModifierEvaluationScope"/>,後面的詞條讀得到;
    ///   正式結算時它經 CommandProcessor 加減的分數也一併記下(「放大 Slot 1」用)。
    /// - Slot 2 引擎詞條只作用在主詞條,Slot 3 共鳴只作用在第三詞條(含它再觸發的主詞條)。
    /// </summary>
    public static partial class ModifierTraitWalker
    {
        /// <param name="conditionsMet">條件是否成立(<c>reportUnmet</c> 為 false 時永遠是 true)。</param>
        /// <param name="uncertain">條件不成立是因為預覽無法預知(機率條件等),不是真的不成立。</param>
        public delegate void TraitVisitor(ModifierTrait trait, List<BaseCard> checkCards,
                                          bool conditionsMet, bool uncertain);

        private static readonly List<BaseCard> _buffer = new List<BaseCard>();

        /// <param name="card">卡片實例;測試時可為 null(scope 的 CurrentCard 隨之為 null)。</param>
        /// <param name="cardId">互斥選擇表用的卡片 id。</param>
        /// <param name="baseTraitCount">特性清單前幾個是卡片資產本身的(其後為詞條)。</param>
        /// <param name="reportUnmet">true = 條件不成立的特性也回報(讀數「本來會給什麼」用)。</param>
        /// <param name="apply">正式結算的套用委派(預覽傳 null)。</param>
        public static void WalkCard(BaseCard card,
                                    int cardId,
                                    IReadOnlyList<Trait> traits,
                                    int baseTraitCount,
                                    ModifierType type,
                                    DealFSM fsm,
                                    bool preview,
                                    ModifierEvaluationScope.CollectCheckCards collect,
                                    TraitVisitor visit,
                                    bool reportUnmet,
                                    ModifierEvaluationScope.ApplyTrait apply)
        {
            if (traits == null || collect == null || visit == null) return;

            using (ModifierEvaluationScope.Begin(card, fsm, preview, collect, apply))
            {
                BeginCard(traits, baseTraitCount);

                for (int i = 0; i < traits.Count; i++)
                {
                    if (!(traits[i] is ModifierTrait trait) || trait.Type != type) continue;

                    // Mutually exclusive alternatives (gameplay-v2 dual-effect gems):
                    // apply only the player's recorded pick — or the default-flagged
                    // trait when no pick exists. See ModifierChoiceRegistry.
                    if (!ModifierChoiceRegistry.ShouldApply(cardId, trait)) continue;

                    _buffer.Clear();
                    collect(trait, _buffer);
                    var checkCards = _buffer;

                    int uncertainBefore = ModifierEvaluationScope.UncertainCount;
                    bool met = EvaluateConditions(trait, ref checkCards);
                    bool uncertain = !met && ModifierEvaluationScope.UncertainCount != uncertainBefore;

                    if (met) ModifierEvaluationScope.RecordFired(trait, checkCards.Count, i < baseTraitCount);
                    if (!met && !reportUnmet) continue;

                    ModifierEvaluationScope.CurrentTrait = trait;
                    EnterTrait(trait, i < baseTraitCount);
                    var processor = !preview && met ? CommandProcessor.Instance : null;
                    if (processor != null) processor.OnCommandExecuted += RecordAdditiveCommand;
                    try
                    {
                        visit(trait, checkCards, met, uncertain);
                    }
                    finally
                    {
                        if (processor != null) processor.OnCommandExecuted -= RecordAdditiveCommand;
                        ModifierEvaluationScope.CurrentTrait = null;
                        LeaveTrait();
                    }
                }
            }
        }

        // Paid edition: the card's affix engine and resonance boosts around each trait.
        static partial void BeginCard(IReadOnlyList<Trait> traits, int baseTraitCount);
        static partial void EnterTrait(ModifierTrait trait, bool isBaseTrait);
        static partial void LeaveTrait();

        // 正式結算:特性套用期間經 CommandProcessor 寫入的 Add/Minus 記在該特性名下。
        private static void RecordAdditiveCommand(GameCommand cmd)
        {
            if (cmd.Type != CommandTypes.ModifyProperty) return;
            if (cmd.Operation == NumberModifyType.Add) ModifierEvaluationScope.RecordAdditive(cmd.Key, cmd.Value);
            else if (cmd.Operation == NumberModifyType.Minus) ModifierEvaluationScope.RecordAdditive(cmd.Key, -cmd.Value);
        }

        /// <summary>
        /// 逐一評估條件;任一回 false 就不觸發。用「明確的失敗」而不是「buffer 被清空」
        /// 當判準 —— 有些條件直接讀遊戲狀態、成功時不動 buffer;有些特性的目標
        /// (寶石持有者)跟條件的卡片清單無關,空 buffer 不代表失敗。
        /// </summary>
        public static bool EvaluateConditions(ModifierTrait trait, ref List<BaseCard> checkCards)
        {
            if (trait.Conditions == null) return true;
            foreach (var condition in trait.Conditions)
            {
                if (condition == null) continue;
                if (!condition.Verify(trait, ref checkCards)) return false;
            }
            return true;
        }
    }
}
