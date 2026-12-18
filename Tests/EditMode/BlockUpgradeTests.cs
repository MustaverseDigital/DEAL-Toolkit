using System.Collections.Generic;
using NUnit.Framework;
using Mustaverse.DEAL.EditorTools;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// The upgrade tool rewrites asset files of merged-away blocks so they keep doing what they did.
    /// Each test feeds it the text of an old asset and reads the result the way Unity would.
    /// </summary>
    public class BlockUpgradeTests
    {
        private static string Asset(string guid, string label, string fields) =>
            "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\nMonoBehaviour:\n" +
            "  m_ObjectHideFlags: 0\n" +
            $"  m_Script: {{fileID: 11500000, guid: {guid}, type: 3}}\n" +
            "  m_Name: Sample\n" +
            $"  m_EditorClassIdentifier: {label}\n" +
            fields;

        private const string ChangeValue = "92566f5925ba446b8eb093b0597036fd";

        [Test]
        public void ChangingByAnotherValue_PointsAtChangeValue_AndKeepsBothSides()
        {
            string old = Asset("40a44babcea94ef9a60e18bbb8e657ed", "",
                "  actor:\n    type: 6\n    specificIndex: 00000000\n  actorPropertyName: Health\n" +
                "  refActor:\n    type: 8\n    specificIndex: 00000000\n  refActorPropertyName: TotalScore\n  propertyValueAction: 1\n");

            string upgraded = DealBlockUpgrade.UpgradeText(old);

            StringAssert.Contains($"guid: {ChangeValue},", upgraded);
            StringAssert.Contains("\n  subjectActorParams:\n    type: 6\n", upgraded);
            StringAssert.Contains("\n  propertyName: Health\n", upgraded);
            StringAssert.Contains("\n  refActor:\n    type: 8\n", upgraded);
            StringAssert.Contains("\n  refActorPropertyName: TotalScore\n", upgraded);
            StringAssert.Contains("\n  propertyValueAction: 1\n", upgraded);
            StringAssert.Contains("\n  valueSource: 1\n", upgraded);
            StringAssert.DoesNotContain("\n  actor:", upgraded);
            StringAssert.DoesNotContain("\n  actorPropertyName:", upgraded);
            Assert.IsTrue(upgraded.EndsWith("\n"), "the file still ends with a line break");
        }

        [Test]
        public void CopyingAValue_BecomesSetFromAnotherValue()
        {
            string old = Asset("df5b46a897984bf2ae99fa763275f9c2", "Mustaverse.DEAL.Runtime::Mustaverse.DEAL.FSM.Action.SharePropertyAction",
                "  sourceActorParams:\n    type: 1\n  sourcePropertyName: named_suit\n  targetActorParams:\n    type: 6\n  targetPropertyName: NamedSuit\n");

            string upgraded = DealBlockUpgrade.UpgradeText(old);

            StringAssert.Contains($"guid: {ChangeValue},", upgraded);
            StringAssert.Contains("\n  refActor:\n    type: 1\n  refActorPropertyName: named_suit\n", upgraded);
            StringAssert.Contains("\n  subjectActorParams:\n    type: 6\n  propertyName: NamedSuit\n", upgraded);
            StringAssert.Contains("\n  propertyValueAction: 4\n", upgraded);
            StringAssert.Contains("\n  valueSource: 1\n", upgraded);
            StringAssert.Contains("m_EditorClassIdentifier: Mustaverse.DEAL.Runtime::Mustaverse.DEAL.FSM.Action.ChangeValueAction\n", upgraded);
        }

        [Test]
        public void ATypedDecimal_KeepsItsNumber_AsADecimal()
        {
            string old = Asset("f0e8ee2b7da74c2ea6fbbd3f56db4044", "",
                "  subjectActorParams:\n    type: 1\n  propertyName: MaxTime\n  propertyValueAction: 4\n  propertyValue: 45\n");

            string upgraded = DealBlockUpgrade.UpgradeText(old);

            StringAssert.Contains("\n  propertyValueAction: 4\n  decimalValue: 45\n", upgraded);
            StringAssert.Contains("\n  numberKind: 1\n", upgraded);
        }

        [Test]
        public void ADraw_BecomesDealPreFromAnotherPile_AndDealPostTakingFromTheTarget()
        {
            string pick = DealBlockUpgrade.UpgradeText(Asset("a6de1dbbc59447428bef92100fd95d2d", "", "  subjectActorParams:\n    type: 1\n  targetActorParams:\n    type: 5\n"));
            string move = DealBlockUpgrade.UpgradeText(Asset("5aad3ed29329485f874756a75aaf4d66", "", "  subjectActorParams:\n    type: 1\n  targetActorParams:\n    type: 5\n  ActionType: Send\n"));

            StringAssert.Contains("guid: 915c1868180d4fb6ad232e55b5b2bf76,", pick);
            StringAssert.Contains("\n  pickFromAnotherPile: 1\n", pick);
            StringAssert.Contains("guid: 16044f79fd62470d9e13ee4434fbe3fc,", move);
            StringAssert.Contains("\n  mode: 1\n", move);
            StringAssert.Contains("\n  ActionType: Send\n", move);
        }

        [Test]
        public void AllSameSuit_BecomesSuitMatchForEveryCard_WithNoParticularSuit()
        {
            string old = Asset("a4a30f00fd9847f49c70d2d713e6b214", "", "  minCards: 3\n");

            string upgraded = DealBlockUpgrade.UpgradeText(old);

            StringAssert.Contains("guid: 01f37a7003ec4d19b11c05613263f87d,", upgraded);
            StringAssert.Contains("\n  minStack: 3\n", upgraded);
            StringAssert.Contains("\n  requiredSuit: 5\n", upgraded);
            StringAssert.Contains("\n  everyCardMustMatch: 1\n", upgraded);
        }

        [TestCase("01", "1")]
        [TestCase("00", "0")]
        [TestCase("", "0")]
        [TestCase("0100", "1")]
        public void TheLockBlocksListOfSwitches_BecomesOneSwitch(string stored, string expected)
        {
            string old = Asset("edf25e8222f5f8a4b982fd99e30924e4", "", $"  actorParams: {stored}\n");

            string upgraded = DealBlockUpgrade.UpgradeText(old);

            StringAssert.Contains($"\n  locked: {expected}\n", upgraded);
            StringAssert.DoesNotContain("actorParams", upgraded);
        }

        [Test]
        public void ARenamedBlock_OnlyGetsItsTypeLabelRefreshed()
        {
            string old = Asset(ChangeValue, "Mustaverse.DEAL.Runtime::Mustaverse.DEAL.FSM.Action.UpdatePlayerPropertyIntAction",
                "  subjectActorParams:\n    type: 1\n  propertyName: Chips\n  propertyValueAction: 0\n  propertyValue: 5\n");

            string upgraded = DealBlockUpgrade.UpgradeText(old);

            Assert.AreEqual(old.Replace("UpdatePlayerPropertyIntAction", "ChangeValueAction"), upgraded);
        }

        [Test]
        public void AnAssetThatIsAlreadyUpToDate_ComesBackUntouched_SoTheToolCanRunTwice()
        {
            string old = Asset("40a44babcea94ef9a60e18bbb8e657ed", "", "  actor:\n    type: 6\n  actorPropertyName: Health\n  refActor:\n    type: 8\n  refActorPropertyName: TotalScore\n  propertyValueAction: 1\n");
            string once = DealBlockUpgrade.UpgradeText(old);

            Assert.AreSame(once, DealBlockUpgrade.UpgradeText(once));
            string unrelated = Asset("00000000000000000000000000000001", "", "  actor: 3\n");
            Assert.AreSame(unrelated, DealBlockUpgrade.UpgradeText(unrelated));
        }

        [Test]
        public void ARetiredBlock_IsReported_NotConverted()
        {
            string old = Asset("84a3054583f1c4cbe8b55cba6460b7e0", "", "  requiredRank: Flush\n  invert: 0\n");
            var retired = new List<string>();

            Assert.AreSame(old, DealBlockUpgrade.UpgradeText(old, retired));
            CollectionAssert.AreEqual(new[] { "HandRankCondition" }, retired);
        }

        [Test]
        public void AFileWithSeveralObjects_UpgradesEachOnItsOwn()
        {
            string first = Asset("a6de1dbbc59447428bef92100fd95d2d", "", "  subjectActorParams:\n    type: 1\n");
            string second = "--- !u!114 &11400002\nMonoBehaviour:\n  m_Script: {fileID: 11500000, guid: bbfae0f6025b409cb609ae7dfe403b50, type: 3}\n  m_Name: Wait\n  m_EditorClassIdentifier: \n  eventName: ready\n";

            string upgraded = DealBlockUpgrade.UpgradeText(first + second);

            int split = upgraded.IndexOf("--- !u!114 &11400002", System.StringComparison.Ordinal);
            StringAssert.Contains("pickFromAnotherPile: 1", upgraded.Substring(0, split));
            StringAssert.DoesNotContain("from: 1", upgraded.Substring(0, split));
            StringAssert.Contains("\n  from: 1\n", upgraded.Substring(split));
            StringAssert.Contains("guid: 54857e2c2b6944e1ab809e6140f42c79,", upgraded.Substring(split));
        }
    }
}
