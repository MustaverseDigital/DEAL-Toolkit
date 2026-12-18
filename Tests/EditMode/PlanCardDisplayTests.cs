using System.Linq;
using NUnit.Framework;
using Mustaverse.DEAL.EditorTools.PlanCard;
using UnityEngine.UIElements;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// What the plan card shows for a given preview. The previews are put together by hand, so these tests need
    /// no plan and write nothing.
    /// </summary>
    public class PlanCardDisplayTests
    {
        private static DealPlanPreview Preview()
        {
            var preview = new DealPlanPreview { PlanPath = "Assets/Some.plan.json", OutputFolder = "Assets/Out", Game = "Some" };
            preview.Items.Add(new DealPlanItem { Id = "Kept", Type = "KeptType", Path = "Assets/Out/Kept.asset", Change = DealPlanChange.Unchanged });
            preview.Items.Add(new DealPlanItem { Id = "Made", Type = "MadeType", Path = "Assets/Out/Made.asset", Change = DealPlanChange.New });
            return preview;
        }

        private static string Text(VisualElement root, string name) => root.Q<Label>(name)?.text;

        [Test]
        public void WithoutAPlan_TheCardSaysWhatItDoes()
        {
            var card = new DealPlanCard();

            var empty = card.Q("plan-empty");
            Assert.IsNotNull(empty);
            string said = string.Join(" ", empty.Query<Label>().ToList().Select(l => l.text));
            StringAssert.Contains("Nothing changes until you press Apply", said);
            StringAssert.Contains("Open…", said);
            Assert.IsNull(card.Q("plan-apply"));
        }

        [Test]
        public void TheFourNumbers_InBothLanguages()
        {
            var preview = Preview();
            preview.NewByKind[DealPlanAssetKind.Flow] = 1;
            preview.NewByKind[DealPlanAssetKind.State] = 2;
            preview.NewByKind[DealPlanAssetKind.Block] = 3;
            preview.ChangedFiles.Add("Assets/Out/Changed.asset");
            preview.UnchangedFiles = 4;
            preview.BlockTypes.AddRange(new[] { "A", "B", "C" });
            preview.EditionsUnknownReason = DealBlockEditions.Unknown.NoList;
            var card = new DealPlanCard();

            card.ShowPreview(preview);

            Assert.AreEqual("Creates 6 assets: flow 1, states 2, blocks 3", Text(card, "plan-fact-new"));
            Assert.AreEqual("This plan does not make scenes", Text(card, "plan-fact-scenes"), "never \"0 scenes\"");
            StringAssert.StartsWith("Changes existing files: 1 (4 more", Text(card, "plan-fact-changes"));
            Assert.IsTrue(card.Q("plan-fact-changes").ClassListContains("deal-plan__fact--changes"));
            StringAssert.StartsWith("Paid blocks: cannot tell (3 kinds", Text(card, "plan-fact-paid"));

            card.Chinese = true;

            Assert.AreEqual("新增 6 個資產：流程 1、狀態 2、積木 3", Text(card, "plan-fact-new"));
            Assert.AreEqual("這份計畫不建場景", Text(card, "plan-fact-scenes"));
            StringAssert.StartsWith("修改既有檔案：1 個", Text(card, "plan-fact-changes"));
            StringAssert.StartsWith("用到付費積木：無法判斷", Text(card, "plan-fact-paid"));
        }

        [Test]
        public void TheBlockCatalogue_TellsPaidBlocks_WithoutTheInternalList()
        {
            const string json = "{ \"formatVersion\": 1, \"blocks\": [ { \"type\": \"OpenStep\" }, " +
                                "{ \"type\": \"PaidStep\", \"edition\": \"pro\" } ] }";
            var catalogue = new DealBlockCatalogEditions("Packages/deal", json);

            Assert.AreEqual(DealBlockEdition.Paid, catalogue.EditionOf("PaidStep", null), "a paid row needs no script");
            Assert.AreEqual(DealBlockEdition.Open, catalogue.EditionOf("OpenStep", "Packages/deal/Core/Runtime/OpenStep.cs"));
            Assert.AreEqual(DealBlockEdition.GameOwn, catalogue.EditionOf("MyStep", "Assets/Game/MyStep.cs"));
            Assert.AreEqual(DealBlockEdition.Unknown, catalogue.EditionOf("Lost", null));
            CollectionAssert.AreEquivalent(new[] { "PaidStep" }, catalogue.PaidTypes);

            StringAssert.EndsWith("it is a paid-edition block",
                DealPlanPreview.NamePaidBlock("assets[3]: there is no block or data type called \"PaidStep\"", catalogue));
            Assert.AreEqual("assets[3]: there is no block or data type called \"Typo\"",
                DealPlanPreview.NamePaidBlock("assets[3]: there is no block or data type called \"Typo\"", catalogue));
        }

        [Test]
        public void TheShippedCatalogue_CanBeRead_SoTheCardCanTell()
        {
            var catalogue = DealBlockCatalogEditions.ForThisProject();
            Assert.IsNotNull(catalogue, "the framework ships its block catalogue");
            Assert.AreEqual(DealBlockEdition.Open,
                catalogue.EditionOf("WaitSecondsAction", DealBlockEditions.FrameworkRoot() + "/Core/Runtime/WaitSecondsAction.cs"));
        }

        /// <summary> The samples' 52-card source the example plan takes its cards from. </summary>
        private const string SampleCardSourceGuid = "6f9935776c4344a42a48dcc59cc1381b";

        [Test]
        public void TheExamplePlanThatShipsWithTheDocumentation_PreviewsWithoutProblems()
        {
            string root = DealBlockEditions.FrameworkRoot();
            Assert.IsNotNull(root, "the framework is in the project");
            string plan = root + "/Documentation/BuildPlanExample/Blackjack.plan.json";
            Assert.IsTrue(System.IO.File.Exists(System.IO.Path.GetFullPath(plan)), "the example ships at " + plan);
            if (string.IsNullOrEmpty(UnityEditor.AssetDatabase.GUIDToAssetPath(SampleCardSourceGuid)))
                Assert.Ignore("The example plan takes its cards from the DEAL samples; import them (Package Manager → DEAL → Samples) to run this check.");

            var preview = DealPlanPreview.OfFile(plan, "Assets/DealExamplePlanCheck/DataSO");

            CollectionAssert.IsEmpty(preview.Problems, string.Join("\n", preview.Problems));
            CollectionAssert.IsEmpty(preview.MissingValues);
            Assert.Greater(preview.BlockTypes.Count, 10);
            Assert.IsNotNull(preview.PaidBlocks, "the card can tell which blocks are paid");
            CollectionAssert.IsEmpty(preview.PaidBlocks, "the example uses open blocks only");
            Assert.IsFalse(UnityEditor.AssetDatabase.IsValidFolder("Assets/DealExamplePlanCheck"), "a preview writes nothing");
        }

        [Test]
        public void PaidBlocks_WhenTheyCanBeTold_AreNamed()
        {
            var preview = Preview();
            preview.BlockTypes.AddRange(new[] { "A", "B" });
            preview.PaidBlocks = new System.Collections.Generic.List<string> { "B" };
            var card = new DealPlanCard();

            card.ShowPreview(preview);

            Assert.AreEqual("Paid blocks: 1 (B)", Text(card, "plan-fact-paid"));
        }

        [Test]
        public void AProblem_TurnsApplyOff_AndSaysWhy()
        {
            var preview = Preview();
            preview.Items.Clear();
            preview.Problems.Add("something in the plan is wrong");
            var card = new DealPlanCard();

            card.ShowPreview(preview);

            Assert.IsFalse(card.Q<Button>("plan-apply").enabledSelf);
            Assert.IsNotNull(card.Q("plan-problems"));
            StringAssert.Contains("problems", Text(card, "plan-apply-note"));
            Assert.IsNotNull(card.Q("plan-fact-pending"), "no numbers while the plan has problems");
        }

        [Test]
        public void MissingNamedValues_AreShownApartFromProblems()
        {
            var preview = Preview();
            preview.Items.Clear();
            preview.MissingValues.Add("Seconds");
            var card = new DealPlanCard();

            card.ShowPreview(preview);

            var missing = card.Q("plan-missing-values");
            Assert.IsNotNull(missing);
            StringAssert.Contains("Seconds", string.Join(" ", missing.Query<Label>().ToList().Select(l => l.text)));
            Assert.IsNull(card.Q("plan-problems"), "not listed as a problem");
            Assert.IsFalse(card.Q<Button>("plan-apply").enabledSelf);
            StringAssert.Contains("named value", Text(card, "plan-apply-note"));
        }

        [Test]
        public void ItemsThatChangeFiles_ComeFirst_AndShowWhatTheyWereAndBecome()
        {
            var preview = Preview();
            var changed = new DealPlanItem { Id = "Changed", Type = "ChangedType", Path = "Assets/Out/Changed.asset", Change = DealPlanChange.Changed };
            changed.Differences.Add(new DealPlanField { Name = "count", Before = "5", Value = "6" });
            preview.Items.Add(changed);
            var card = new DealPlanCard();
            card.ShowPreview(preview);

            card.ShowItems(true);
            var rows = card.Query(className: "deal-plan__item").ToList();

            Assert.AreEqual("plan-item-Changed", rows[0].name);
            Assert.IsTrue(rows[0].ClassListContains("deal-plan__item--changes"));
            Assert.AreEqual("plan-item-Made", rows[1].name);
            Assert.AreEqual("plan-item-Kept", rows[2].name);

            card.ToggleItem("Changed");
            var field = card.Q(className: "deal-plan__field");
            CollectionAssert.AreEqual(new[] { "count", "5", "→", "6" }, field.Query<Label>().ToList().Select(l => l.text).ToArray());
        }

        [Test]
        public void WithoutAnOutputFolder_ApplyIsOff()
        {
            var preview = Preview();
            preview.OutputFolder = null;
            var card = new DealPlanCard();

            card.ShowPreview(preview);

            Assert.IsFalse(card.Q<Button>("plan-apply").enabledSelf);
            StringAssert.Contains("output folder", Text(card, "plan-apply-note"));
        }
    }
}
