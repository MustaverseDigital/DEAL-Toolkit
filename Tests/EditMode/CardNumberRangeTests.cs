using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Mustaverse.DEAL.Tests
{
    public class CardNumberRangeTests
    {
        private GameObject owner;
        private PokerTable table;

        [SetUp]
        public void SetUp()
        {
            owner = new GameObject("CardNumberRangeTest");
            table = owner.AddComponent<PokerTable>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(owner);

        [Test]
        public void UnconfiguredPoker_PreservesThirteenRanks()
        {
            Assert.That(table.MaxCardNumber, Is.EqualTo(13));
            Assert.That(table.GetModifiedNumber(13, 1), Is.EqualTo(1));
            Assert.That(table.GetModifiedNumber(1, -1), Is.EqualTo(13));
        }

        [TestCase(9, 1, 1)]
        [TestCase(1, -1, 9)]
        [TestCase(8, 3, 2)]
        [TestCase(2, -3, 8)]
        [TestCase(9, 3, 3)]
        [TestCase(1, -3, 7)]
        [TestCase(5, 18, 5)]
        [TestCase(5, -18, 5)]
        [TestCase(9, int.MaxValue, 1)]
        public void NineRanks_WrapSignedOffsets(int current, int offset, int expected)
        {
            Configure(9);
            Assert.That(table.GetModifiedNumber(current, offset), Is.EqualTo(expected));
        }

        [TestCase(9, 3, 9)]
        [TestCase(1, -3, 1)]
        [TestCase(4, 2, 6)]
        public void NineRanks_ClampWhenWrappingDisabled(int current, int offset, int expected)
        {
            Configure(9);
            Assert.That(table.GetModifiedNumber(current, offset, false), Is.EqualTo(expected));
        }

        private void Configure(int maximum)
        {
            var serialized = new SerializedObject(table);
            serialized.FindProperty("maxCardNumber").intValue = maximum;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
