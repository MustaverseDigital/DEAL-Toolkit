using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Modifier
{
    /// <summary>同一張卡上、本次結算已經觸發的一個特性。</summary>
    public readonly struct FiredTrait
    {
        public readonly ModifierTrait Trait;
        /// <summary>觸發時通過條件的卡數(預測 stack 類效果用)。</summary>
        public readonly int CheckCardCount;
        /// <summary>true = 卡片資產本身的特性(主詞條);false = 第二/第三詞條。</summary>
        public readonly bool IsBaseTrait;

        public FiredTrait(ModifierTrait trait, int checkCardCount, bool isBaseTrait)
        {
            Trait = trait;
            CheckCardCount = checkCardCount;
            IsBaseTrait = isBaseTrait;
        }
    }

    /// <summary>
    /// TriggerHandModifierAction 走訪「一張卡的所有特性」期間的環境。
    ///
    /// <see cref="ModifierCondition.Verify"/> 只拿得到特性與卡片清單,拿不到
    /// 「是哪張卡、這張卡上其他特性觸發了沒」。詞條連動(「主詞條觸發時…」、
    /// 「再觸發一次主詞條」)需要這些,所以走訪時開這個 scope,條件／效果
    /// 從這裡讀;scope 之外(單元測試、其他呼叫端)一律讀到空值,行為退回原狀。
    ///
    /// 特性依卡上順序走訪(主詞條 → 第二 → 第三),因此後面的詞條看得到
    /// 前面的觸發結果,反之不行 —— 這就是槽位順序即規則的意思。
    /// </summary>
    public static partial class ModifierEvaluationScope
    {
        /// <summary>收集某個特性的條件檢查卡(依它的 ConditionCheckTarget / CheckScale)。</summary>
        public delegate void CollectCheckCards(ModifierTrait trait, List<BaseCard> into);

        /// <summary>真正套用一個特性的效果(含 applyTarget 解析)。</summary>
        public delegate void ApplyTrait(BaseCard card, ModifierTrait trait, List<BaseCard> checkCards);

        private static readonly List<FiredTrait> _fired = new List<FiredTrait>();
        private static readonly List<(ModifierTrait trait, string key, int amount)> _additive =
            new List<(ModifierTrait, string, int)>();
        private static CollectCheckCards _collect;
        private static ApplyTrait _apply;
        private static int _refireDepth;

        public static bool IsOpen { get; private set; }
        public static BaseCard CurrentCard { get; private set; }

        /// <summary>正在套用(或預測)的特性。<see cref="RecordAdditive"/> 把數值記在它名下。</summary>
        public static ModifierTrait CurrentTrait { get; internal set; }
        public static DealFSM Fsm { get; private set; }

        /// <summary>
        /// 預覽走訪(計分預覽／卡片讀數)。有副作用的條件(擲骰)在預覽時不得消耗亂數,
        /// 應改呼叫 <see cref="MarkUncertain"/> 並回 false。
        /// </summary>
        public static bool IsPreview { get; private set; }

        /// <summary>這張卡上「本次結算」已觸發的特性,依觸發順序。</summary>
        public static IReadOnlyList<FiredTrait> FiredOnCurrentCard => _fired;

        /// <summary>預覽中因無法預知(機率等)而判定為不成立的條件數 —— 累計值,只增不減。</summary>
        public static int UncertainCount { get; private set; }

        public static void MarkUncertain() => UncertainCount++;

        /// <summary>這張卡上是否已觸發過指定的特性(以參考比對)。</summary>
        public static bool HasFired(ModifierTrait trait)
        {
            for (int i = 0; i < _fired.Count; i++)
                if (ReferenceEquals(_fired[i].Trait, trait)) return true;
            return false;
        }

        public readonly struct Handle : System.IDisposable
        {
            public void Dispose() => End();
        }

        /// <summary>
        /// 開始走訪一張卡。巢狀呼叫不支援:同一時間只會有一張卡在結算。
        /// <paramref name="collect"/>／<paramref name="apply"/> 供 <see cref="Refire"/> 使用,
        /// 預覽走訪傳 null 即可(預覽不會真的再觸發)。
        /// </summary>
        public static Handle Begin(BaseCard card, DealFSM fsm, bool preview,
                                   CollectCheckCards collect = null, ApplyTrait apply = null)
        {
            IsOpen = true;
            CurrentCard = card;
            Fsm = fsm;
            IsPreview = preview;
            _collect = collect;
            _apply = apply;
            _refireDepth = 0;
            _fired.Clear();
            _additive.Clear();
            CurrentTrait = null;
            ResetBoosts();
            return new Handle();
        }

        /// <summary>
        /// 在目前這張卡上再觸發一次 <paramref name="trait"/>:重新收集檢查卡、重新判定條件,
        /// 成立才套用。給「再觸發主詞條」類詞條用。
        ///
        /// 只在正式結算(非預覽)且 scope 開著時有效;再觸發期間不得再觸發
        /// (深度上限 1),避免兩個再觸發詞條互相無限呼叫。
        /// </summary>
        public static bool Refire(ModifierTrait trait)
        {
            if (!IsOpen || IsPreview || trait == null || _collect == null || _apply == null) return false;
            if (_refireDepth > 0) return false;

            _refireDepth++;
            try
            {
                var checkCards = new List<BaseCard>();
                _collect(trait, checkCards);
                if (!ModifierTraitWalker.EvaluateConditions(trait, ref checkCards)) return false;
                _apply(CurrentCard, trait, checkCards);
                return true;
            }
            finally
            {
                _refireDepth--;
            }
        }

        /// <summary>是否正處於 <see cref="Refire"/> 之中。</summary>
        public static bool IsRefiring => _refireDepth > 0;

        /// <summary>
        /// 記下目前特性「加減」到某個分數欄位的量(Add 為正、Minus 為負;乘除與設值不算)。
        /// 正式結算由 <see cref="ModifierTraitWalker"/> 從 CommandProcessor 的指令自動記錄,
        /// 預覽由 TriggerHandModifierAction 從預測值記錄 —— 兩邊同一個定義,
        /// 「放大 Slot 1」才會在預覽與結算給出同一個數字。
        /// </summary>
        public static void RecordAdditive(string key, int amount)
        {
            if (!IsOpen || CurrentTrait == null || string.IsNullOrEmpty(key) || amount == 0) return;
            _additive.Add((CurrentTrait, key, amount));
        }

        /// <summary>某特性在本次結算中加減到 <paramref name="key"/> 的總量。</summary>
        public static int GetAdditive(ModifierTrait trait, string key)
        {
            int sum = 0;
            for (int i = 0; i < _additive.Count; i++)
                if (ReferenceEquals(_additive[i].trait, trait) && _additive[i].key == key) sum += _additive[i].amount;
            return sum;
        }

        /// <summary>這張卡第一個已觸發的主詞條(卡片資產本身的特性),沒有則 null。</summary>
        public static ModifierTrait FirstFiredPrimary(System.Predicate<ModifierTrait> exclude = null)
        {
            for (int i = 0; i < _fired.Count; i++)
            {
                if (!_fired[i].IsBaseTrait || _fired[i].Trait == null) continue;
                if (exclude != null && exclude(_fired[i].Trait)) continue;
                return _fired[i].Trait;
            }
            return null;
        }

        public static void RecordFired(ModifierTrait trait, int checkCardCount, bool isBaseTrait)
        {
            if (!IsOpen) return;
            _fired.Add(new FiredTrait(trait, checkCardCount, isBaseTrait));
        }

        /// <summary>Paid edition: forgets the affix boosts of the card that was walked.</summary>
        static partial void ResetBoosts();

        private static void End()
        {
            IsOpen = false;
            CurrentCard = null;
            Fsm = null;
            IsPreview = false;
            _collect = null;
            _apply = null;
            _refireDepth = 0;
            _fired.Clear();
            _additive.Clear();
            CurrentTrait = null;
            ResetBoosts();
        }
    }
}
