using NUnit.Framework;
using Mustaverse.DEAL.Utility;
using System.Collections.Generic;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// Phase 2 verification: SeededRNG determinism.
    /// "Replay with same seed produces identical game state."
    /// </summary>
    public class SeededRNGTests
    {
        [Test]
        public void SameSeedProduces_IdenticalSequence()
        {
            const int seed = 12345;
            var rng1 = new SeededRNG(seed);
            var rng2 = new SeededRNG(seed);

            for (int i = 0; i < 100; i++)
            {
                Assert.AreEqual(rng1.Range(0, 1000), rng2.Range(0, 1000),
                    $"Range mismatch at iteration {i}");
            }
        }

        [Test]
        public void DifferentSeeds_ProduceDifferentSequence()
        {
            var rng1 = new SeededRNG(111);
            var rng2 = new SeededRNG(222);

            bool anyDifferent = false;
            for (int i = 0; i < 20; i++)
            {
                if (rng1.Range(0, 10000) != rng2.Range(0, 10000))
                {
                    anyDifferent = true;
                    break;
                }
            }
            Assert.IsTrue(anyDifferent, "Different seeds should produce different sequences");
        }

        [Test]
        public void Shuffle_IsDeterministic()
        {
            const int seed = 42;

            var list1 = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
            var list2 = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };

            new SeededRNG(seed).Shuffle(list1);
            new SeededRNG(seed).Shuffle(list2);

            CollectionAssert.AreEqual(list1, list2, "Same seed should produce identical shuffle order");
        }

        [Test]
        public void Shuffle_ActuallyChangesOrder()
        {
            var list = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
            var original = new List<int>(list);

            new SeededRNG(99).Shuffle(list);

            // Extremely unlikely to remain identical with 10 elements
            CollectionAssert.AreNotEqual(original, list, "Shuffle should change the order");
        }

        [Test]
        public void Shuffle_PreservesAllElements()
        {
            var list = new List<int> { 10, 20, 30, 40, 50 };
            new SeededRNG(7).Shuffle(list);

            list.Sort();
            CollectionAssert.AreEqual(new List<int> { 10, 20, 30, 40, 50 }, list,
                "Shuffle should not add or remove elements");
        }

        [Test]
        public void Range_IntRespecsBounds()
        {
            var rng = new SeededRNG(1);
            for (int i = 0; i < 200; i++)
            {
                int val = rng.Range(5, 10);
                Assert.GreaterOrEqual(val, 5);
                Assert.Less(val, 10);
            }
        }

        [Test]
        public void Range_FloatRespectsBounds()
        {
            var rng = new SeededRNG(1);
            for (int i = 0; i < 200; i++)
            {
                float val = rng.Range(2f, 5f);
                Assert.GreaterOrEqual(val, 2f);
                Assert.Less(val, 5f);
            }
        }

        [Test]
        public void Pick_ReturnsElementFromList()
        {
            var rng = new SeededRNG(1);
            var list = new List<string> { "a", "b", "c" };

            for (int i = 0; i < 50; i++)
            {
                Assert.Contains(rng.Pick(list), list);
            }
        }

        [Test]
        public void Pick_EmptyListReturnsDefault()
        {
            var rng = new SeededRNG(1);
            Assert.IsNull(rng.Pick(new List<string>()));
            Assert.AreEqual(0, rng.Pick(new List<int>()));
        }

        [Test]
        public void PickMultiple_ReturnsCorrectCount()
        {
            var rng = new SeededRNG(1);
            var list = new List<int> { 1, 2, 3, 4, 5 };
            var picked = rng.PickMultiple(list, 3);

            Assert.AreEqual(3, picked.Count);
        }

        [Test]
        public void PickMultiple_NoDuplicates()
        {
            var rng = new SeededRNG(1);
            var list = new List<int> { 10, 20, 30, 40, 50 };
            var picked = rng.PickMultiple(list, 4);

            var set = new HashSet<int>(picked);
            Assert.AreEqual(picked.Count, set.Count, "PickMultiple should not have duplicates");
        }

        [Test]
        public void PickMultiple_ClampsToListSize()
        {
            var rng = new SeededRNG(1);
            var list = new List<int> { 1, 2, 3 };
            var picked = rng.PickMultiple(list, 10);

            Assert.AreEqual(3, picked.Count, "Should not return more than list size");
        }

        [Test]
        public void Seed_IsPreserved()
        {
            var rng = new SeededRNG(9999);
            Assert.AreEqual(9999, rng.Seed);
        }

        [Test]
        public void RNGProvider_InitializeAndReset()
        {
            RNGProvider.Initialize(42);
            Assert.IsTrue(RNGProvider.IsInitialized);
            Assert.IsNotNull(RNGProvider.Instance);
            Assert.AreEqual(42, RNGProvider.Instance.Seed);

            RNGProvider.Reset();
            Assert.IsFalse(RNGProvider.IsInitialized);
            Assert.IsNull(RNGProvider.Instance);
        }

        [Test]
        public void RNGProvider_DeterministicAcrossInit()
        {
            // Initialize twice with same seed → same first value
            RNGProvider.Initialize(100);
            int val1 = RNGProvider.Instance.Range(0, 10000);

            RNGProvider.Initialize(100);
            int val2 = RNGProvider.Instance.Range(0, 10000);

            Assert.AreEqual(val1, val2);
            RNGProvider.Reset();
        }
    }
}


