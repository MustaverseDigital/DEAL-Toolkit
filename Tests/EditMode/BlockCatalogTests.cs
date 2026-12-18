using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.FSM.Action;
using Mustaverse.DEAL.Modifier;
using Mustaverse.DEAL.Poker;
using Mustaverse.DEAL.Scoring;
using Mustaverse.DEAL.Status;
using Mustaverse.DEAL.Status.Effects;
using Mustaverse.DEAL.FSM.Condition;
using NUnit.Framework;
using UnityEngine;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// 積木的自我描述:每一種可以建立的積木都要說得出自己做什麼(中英各一句),而且設定好的資產
    /// 能講出一句話。目錄是從程式碼產生的,這裡擋住「新增了積木卻沒有說明」這種會讓目錄過期的改動。
    /// </summary>
    public class BlockCatalogTests
    {
        /// <summary>框架自己的組件:核心與撲克模組。</summary>
        private static readonly Assembly[] Framework =
        {
            typeof(ModifierCondition).Assembly,
            typeof(PokerEvalCounterSO).Assembly,
        };

        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();
        private DealLanguage _languageBefore;

        [SetUp]
        public void SetUp()
        {
            _languageBefore = DealText.Language;
            DealText.Language = DealLanguage.English;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _created.Clear();
            DealText.Language = _languageBefore;
        }

        private T New<T>() where T : ScriptableObject => (T)New(typeof(T));

        private ScriptableObject New(Type type)
        {
            var o = ScriptableObject.CreateInstance(type);
            _created.Add(o);
            return o;
        }

        private static void Set(object target, string field, object value)
        {
            for (var t = target.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f == null) continue;
                f.SetValue(target, value);
                return;
            }
            Assert.Fail($"{target.GetType().Name} has no field '{field}'");
        }

        private static string Zh(Func<string> describe) => DealText.In(DealLanguage.TraditionalChinese, describe);

        // ═════════════════════════════════════════════════════════════
        //  每一種積木都有說明
        // ═════════════════════════════════════════════════════════════

        [Test]
        public void EveryCreatableBlock_SaysWhatItDoes_InBothLanguages()
        {
            var catalog = DealBlockCatalog.Build(Framework);
            var missing = DealBlockCatalog.MissingSummaries(catalog);

            Assert.IsEmpty(missing.Select(b => b.type).ToArray(),
                "Every block needs a [DealBlock] with an English and a Chinese sentence, or the catalogue falls behind the code.");
            Assert.Greater(catalog.blocks.Count(b => !b.isAbstract), 60, "the framework ships more than sixty blocks");
        }

        [Test]
        public void Summaries_AreOneShortSentenceEach()
        {
            foreach (var block in DealBlockCatalog.Build(Framework).blocks)
            {
                if (block.isAbstract || string.IsNullOrEmpty(block.summary)) continue;
                StringAssert.EndsWith(".", block.summary, block.type);
                Assert.LessOrEqual(block.summary.Split(' ').Length, 34, block.type + ": keep the English sentence short");
                StringAssert.EndsWith("。", block.summaryZh, block.type);
                Assert.LessOrEqual(block.summaryZh.Length, 70, block.type + ": keep the Chinese sentence short");
                Assert.IsNotEmpty(block.intent, block.type);
                if (!string.IsNullOrEmpty(block.notes))
                    Assert.IsNotEmpty(block.notesZh, block.type + ": a note needs both languages too");
            }
        }

        [Test]
        public void EveryBlock_DescribesItself_WithDefaultFields_InBothLanguages()
        {
            foreach (var type in DealBlockCatalog.FindBlockTypes(Framework))
            {
                if (type.IsAbstract) continue;
                // Data a block reads is not a block of its own: it has no sentence of its own to give.
                if (DealBlockCatalog.TryGetKind(type, out var kind) && kind == DealBlockKind.DataAsset) continue;
                var block = New(type);
                Assert.IsInstanceOf<IDealBlock>(block, type.Name);

                string english = ((IDealBlock)block).Describe();
                string chinese = Zh(() => ((IDealBlock)block).Describe());

                Assert.IsFalse(string.IsNullOrWhiteSpace(english), type.Name);
                Assert.IsFalse(string.IsNullOrWhiteSpace(chinese), type.Name);
            }
        }

        // ═════════════════════════════════════════════════════════════
        //  設定好的資產讀起來是一句話
        // ═════════════════════════════════════════════════════════════

        [Test]
        public void CardConditions_ReadAsPhrases()
        {
            var sameNumber = New<NumberMatchCondition>();
            Assert.AreEqual("at least 2 cards of the same number", sameNumber.Describe());
            Assert.AreEqual("同點數至少 2 張", Zh(sameNumber.Describe));
            Set(sameNumber, "requiredNumber", 7);
            Set(sameNumber, "minStack", 3);
            Assert.AreEqual("at least 3 cards of number 7", sameNumber.Describe());

            var run = New<NumberChainCondition>();
            Set(run, "minLength", 4);
            Assert.AreEqual("a run of at least 4 consecutive numbers", run.Describe());
            Assert.AreEqual("連號至少 4 張", Zh(run.Describe));

            var count = New<CheckCardCountCondition>();
            Assert.AreEqual("card count ≤ 3", count.Describe());
            Assert.AreEqual("牌數 ≤ 3", Zh(count.Describe));

            var chance = New<ChanceCondition>();
            Assert.AreEqual("25% chance", chance.Describe());

            var lowHealth = New<HolderPropertyRatioCondition>();
            Assert.AreEqual("the local player's Health ≤ 50% of MaxHealth", lowHealth.Describe());
        }

        [Test]
        public void CardEffects_ReadAsPhrases()
        {
            var attack = New<ModifyScoreOnHolderEffect>();
            attack.scoreKey = "BaseScore";
            attack.scoreOperation = NumberModifyType.Add;
            attack.scoreValue = 40;
            Assert.AreEqual("BaseScore +40", attack.Describe());

            attack.scoreOperation = NumberModifyType.ScalePermille;
            attack.scoreValue = 1500;
            Assert.AreEqual("BaseScore ×1.5", attack.Describe());

            attack.scoreOperation = NumberModifyType.Minus;
            attack.scoreValue = 10;
            Assert.AreEqual("BaseScore -10", attack.Describe());

            var status = New<ApplyStatusEffect>();
            StringAssert.Contains("none assigned", status.Describe());
        }

        [Test]
        public void ATrait_ReadsAsOneSentence_BuiltFromItsBlocks()
        {
            var flush = New<SuitMatchCondition>();
            Set(flush, "minStack", 3);
            var attack = New<ModifyScoreOnHolderEffect>();
            attack.scoreKey = "BaseScore";
            attack.scoreOperation = NumberModifyType.Add;
            attack.scoreValue = 40;
            var mult = New<ModifyScoreOnHolderEffect>();
            mult.scoreKey = "Multiplier";
            mult.scoreOperation = NumberModifyType.Multiply;
            mult.scoreValue = 2;

            var trait = new ModifierTrait(new ModifierCondition[] { flush }, new ModifierEffect[] { attack, mult },
                                          ModifierType.ApplyOnEndOfTurn);

            Assert.AreEqual("When scored, if at least 3 cards of the same suit: BaseScore +40; Multiplier ×2", trait.Describe());
            Assert.AreEqual("計分時，若同花色至少 3 張：BaseScore +40；Multiplier ×2", Zh(trait.Describe));

            var always = new ModifierTrait(new ModifierCondition[0], new ModifierEffect[] { attack }, ModifierType.ApplyBeforeEndOfTurn);
            Assert.AreEqual("Before scoring: BaseScore +40", always.Describe());

            var empty = new ModifierTrait(new ModifierCondition[0], new ModifierEffect[0], ModifierType.ApplyOnEndOfTurn);
            Assert.AreEqual("When scored: nothing happens", empty.Describe());
        }

        [Test]
        public void ABlockWithoutItsOwnSentence_GetsTheSummaryAndItsFieldValues()
        {
            var pause = New<WaitSecondsAction>();
            Set(pause, "countDown", 3f);

            string text = pause.Describe();

            StringAssert.StartsWith("Pauses the game flow", text);
            StringAssert.Contains("count down = 3", text);
            StringAssert.StartsWith("讓遊戲流程暫停", Zh(pause.Describe));

            // 沒有欄位的積木就是那一句說明。
            Assert.AreEqual("Adds up each card's score value. The usual counter.", New<SumNumberCounterSO>().Describe());
        }

        [Test]
        public void Describer_FormatsValuesTheWayADesignerWritesThem()
        {
            Assert.AreEqual("the current player", DealText.Actor(new ActionActorParams { type = ActionActor.CurrentPlayer }));
            Assert.AreEqual("system pile 0", DealText.Actor(new ActionActorParams { type = ActionActor.SystemDeck, specificIndex = new[] { 0 } }));
            Assert.AreEqual("系統牌區 0", DealText.In(DealLanguage.TraditionalChinese,
                () => DealText.Actor(new ActionActorParams { type = ActionActor.SystemDeck, specificIndex = new[] { 0 } })));
            Assert.AreEqual("= 250", DealText.Change(NumberModifyType.Set, 250));
            Assert.AreEqual("÷2", DealText.Change(NumberModifyType.Divide, 2));
            Assert.AreEqual("≥ 3", DealText.Compare(ComparisonOp.GreaterThanOrEqual, 3));

            Assert.AreEqual("min stack", DealBlockDescriber.Nicify("minStack"));
            Assert.AreEqual("HP ratio", DealBlockDescriber.Nicify("HPRatio"));
            Assert.AreEqual("Deal pre", DealBlockDescriber.DisplayName(typeof(DealPreAction)));
            Assert.AreEqual("[1, 2]", DealBlockDescriber.Format(new[] { 1, 2 }));
            Assert.AreEqual("none", DealBlockDescriber.Format(null));
        }

        // ═════════════════════════════════════════════════════════════
        //  目錄
        // ═════════════════════════════════════════════════════════════

        [Test]
        public void Catalogue_IsTheSameEveryTime_AndListsEachBlockOnce()
        {
            string first = DealBlockCatalog.ToJson(DealBlockCatalog.Build(Framework));
            string second = DealBlockCatalog.ToJson(DealBlockCatalog.Build(Framework.Reverse()));

            Assert.AreEqual(first, second, "the order of the assemblies must not change the output");
            Assert.IsFalse(first.Contains("\r"), "one line-ending style, so the committed file does not flip-flop");

            var names = DealBlockCatalog.Build(Framework).blocks.Select(b => b.fullName).ToArray();
            Assert.AreEqual(names.Length, names.Distinct().Count());
        }

        [Test]
        public void Catalogue_KnowsEachBlocksSocketMenuAndFields()
        {
            var catalog = DealBlockCatalog.Build(Framework);
            DealBlockEntry Find(string type) => catalog.blocks.Single(b => b.type == type);

            var count = Find(nameof(CheckCardCountCondition));
            Assert.AreEqual(nameof(DealBlockKind.CardCondition), count.kind);
            Assert.AreEqual(nameof(DealBlockIntent.Evaluate), count.intent);
            Assert.AreEqual("DEAL/Modifier/Condition/Card Count", count.createMenu);
            Assert.IsTrue(count.describesItself);
            var comparison = count.fields.Single(f => f.name == "comparison");
            CollectionAssert.Contains(comparison.options, nameof(ComparisonOp.LessThanOrEqual));

            var pause = Find(nameof(WaitSecondsAction));
            Assert.AreEqual(nameof(DealBlockKind.FlowAction), pause.kind);
            Assert.IsFalse(pause.describesItself, "it uses the generic sentence");
            Assert.IsNotEmpty(pause.notes);

            var stack = Find(nameof(NumberMatchCondition));
            StringAssert.Contains("0 = any number", stack.fields.Single(f => f.name == "requiredNumber").tooltip);

            Assert.AreEqual(nameof(DealBlockKind.ScoreCounter), Find(nameof(PokerEvalCounterSO)).kind);
            Assert.AreEqual(nameof(DealBlockKind.StatusCondition), Find(nameof(BattleCounterStatusCondition)).kind);
            Assert.AreEqual(nameof(DealBlockKind.FlowCondition), Find(nameof(WaitEventCondition)).kind);
        }

        [Test]
        public void Catalogue_TheSocketsThemselvesAreNotBlocks()
        {
            Assert.IsFalse(DealBlockCatalog.TryGetKind(typeof(ModifierCondition), out _));
            Assert.IsFalse(DealBlockCatalog.TryGetKind(typeof(ScriptableAction), out _));
            Assert.IsFalse(DealBlockCatalog.TryGetKind(typeof(ScriptableObject), out _));
            Assert.IsTrue(DealBlockCatalog.TryGetKind(typeof(NumberMatchCondition), out var kind));
            Assert.AreEqual(DealBlockKind.CardCondition, kind);
        }

        [DealBlock(DealBlockIntent.Data, "Data some block reads.", "某個積木讀的資料。")]
        public class CatalogueTestData : ScriptableObject { public int value; }

        public class PlainTestData : ScriptableObject { public int value; }

        [Test]
        public void Catalogue_DataABlockReads_IsListedWithTheBlocks_ButNotCountedAsOne()
        {
            Assert.IsTrue(DealBlockCatalog.TryGetKind(typeof(CatalogueTestData), out var kind));
            Assert.AreEqual(DealBlockKind.DataAsset, kind);
            Assert.IsFalse(DealBlockCatalog.TryGetKind(typeof(PlainTestData), out _), "without the attribute it is not listed");

            var data = new DealBlockCatalogData
            {
                blocks = new[] { DealBlockCatalog.Describe(typeof(WaitSecondsAction)), DealBlockCatalog.Describe(typeof(CatalogueTestData)) },
            };
            string page = DealBlockCatalog.ToMarkdown(data, DealLanguage.English, "Blocks");
            StringAssert.Contains("1 blocks you can create", page);
            StringAssert.Contains("| `CatalogueTestData` | Data for a block | Data some block reads. |", page);
        }

        [Test]
        public void Catalogue_AsAPage_GroupsBlocksByWhatTheDesignerWantsToDo()
        {
            var catalog = DealBlockCatalog.Build(Framework);

            string english = DealBlockCatalog.ToMarkdown(catalog, DealLanguage.English, "Blocks");
            string chinese = DealBlockCatalog.ToMarkdown(catalog, DealLanguage.TraditionalChinese, "積木");

            StringAssert.Contains("## Deal and draw", english);
            StringAssert.Contains("## Win and lose", english);
            StringAssert.Contains("`DealPreAction`", english);
            StringAssert.Contains("DEAL ▸ FSM ▸ Action ▸ Deck ▸ Deal Pre", english);
            Assert.IsFalse(english.Contains("without a description yet"), "every framework block is described");

            StringAssert.Contains("## 發牌與抽牌", chinese);
            StringAssert.Contains("成對使用的前半", chinese);
            Assert.IsFalse(chinese.Contains("還沒有說明的積木"));
        }
    }
}
