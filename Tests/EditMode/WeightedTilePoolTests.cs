using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using System.Text.RegularExpressions;
using Mustaverse.DEAL.Utility;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// Verification for the Weighted Tile Pool feature.
    /// Covers TilePoolMode / WeightedCardEntry value semantics, RepopulateFromWeighted
    /// error paths, RNG dispatch, and the FlatList path.
    /// </summary>
    public class WeightedTilePoolTests
    {
        // ─── Test harness ────────────────────────────────────────────

        /// <summary>
        /// Test subclass that exposes the protected repopulation entry point and the
        /// protected runtime cardPool so the weighted/flat sampling logic can be exercised
        /// without instantiating card prefabs or a full DealEngine.
        /// </summary>
        private class TestTile : BaseTile
        {
            public void Setup(TileSO data, bool shuffle)
            {
                tileSO = data;
                shuffleOnRefresh = shuffle;
                cardPool = new List<CardSO>();
                cardBuffer = new List<BaseCard>();
            }

            public void TriggerRepopulate() => RepopulateCardPool();

            public List<CardSO> Pool => cardPool;
        }

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();

        private TestTile NewTile(TileSO data, bool shuffle = false)
        {
            var go = new GameObject("TestTile");
            _spawned.Add(go);
            var tile = go.AddComponent<TestTile>();
            tile.Setup(data, shuffle);
            return tile;
        }

        private TileSO NewTileSO()
        {
            var so = ScriptableObject.CreateInstance<TileSO>();
            so.CardPool = new List<CardSO>();
            so.WeightedCardPool = new List<WeightedCardEntry>();
            _assets.Add(so);
            return so;
        }

        private CardSO NewCard(string name)
        {
            var card = ScriptableObject.CreateInstance<CardSO>();
            card.name = name;
            _assets.Add(card);
            return card;
        }

        private static WeightedCardEntry Entry(CardSO card, int weight)
            => new WeightedCardEntry { card = card, weight = weight };

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned)
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();

            foreach (var a in _assets)
                if (a != null) UnityEngine.Object.DestroyImmediate(a);
            _assets.Clear();

            RNGProvider.Reset();
        }

        // ─── 6.1 TilePoolMode / WeightedCardEntry ────────────────────

        [Test]
        public void TilePoolMode_FlatList_IsZero()
        {
            Assert.AreEqual(0, (int)TilePoolMode.FlatList);
        }

        [Test]
        public void TilePoolMode_HasExactlyTwoValues()
        {
            Assert.AreEqual(2, Enum.GetValues(typeof(TilePoolMode)).Length);
        }

        [Test]
        public void WeightedCardEntry_StorageRoundTrip()
        {
            var entry = new WeightedCardEntry { weight = 5000 };
            Assert.AreEqual(5000, entry.weight);
        }

        // ─── 6.2 RepopulateFromWeighted error paths ──────────────────

        [Test]
        public void RepopulateFromWeighted_EmptyPool_ProducesEmpty()
        {
            var so = NewTileSO();
            so.Pool_Mode = TilePoolMode.Weighted;
            // WeightedCardPool already empty.
            var tile = NewTile(so);

            LogAssert.Expect(LogType.Error, new Regex("WeightedCardPool is empty"));
            tile.TriggerRepopulate();

            Assert.AreEqual(0, tile.Pool.Count);
        }

        [Test]
        public void RepopulateFromWeighted_AllInvalidWeights_ProducesEmpty()
        {
            var so = NewTileSO();
            so.Pool_Mode = TilePoolMode.Weighted;
            so.WeightedCardPool.Add(Entry(NewCard("A"), 0));
            so.WeightedCardPool.Add(Entry(NewCard("B"), -3));
            var tile = NewTile(so);

            LogAssert.Expect(LogType.Warning, new Regex("invalid weight"));
            LogAssert.Expect(LogType.Warning, new Regex("invalid weight"));
            LogAssert.Expect(LogType.Error, new Regex("All WeightedCardPool entries are invalid"));
            tile.TriggerRepopulate();

            Assert.AreEqual(0, tile.Pool.Count);
        }

        [Test]
        public void RepopulateFromWeighted_AllNullCards_ProducesEmpty()
        {
            var so = NewTileSO();
            so.Pool_Mode = TilePoolMode.Weighted;
            so.WeightedCardPool.Add(Entry(null, 5));
            so.WeightedCardPool.Add(Entry(null, 5));
            var tile = NewTile(so);

            LogAssert.Expect(LogType.Warning, new Regex("null card reference"));
            LogAssert.Expect(LogType.Warning, new Regex("null card reference"));
            LogAssert.Expect(LogType.Error, new Regex("All WeightedCardPool entries are invalid"));
            tile.TriggerRepopulate();

            Assert.AreEqual(0, tile.Pool.Count);
        }

        [Test]
        public void RepopulateFromWeighted_NullEntriesSkipped()
        {
            var cardA = NewCard("A");
            var cardB = NewCard("B");
            var so = NewTileSO();
            so.Pool_Mode = TilePoolMode.Weighted;
            so.WeightedCardPool.Add(Entry(null, 5));
            so.WeightedCardPool.Add(Entry(cardA, 5));
            so.WeightedCardPool.Add(Entry(cardB, 5));
            var tile = NewTile(so);

            LogAssert.Expect(LogType.Warning, new Regex("null card reference"));
            tile.TriggerRepopulate();

            // 2 valid entries → 2 slots, no nulls.
            Assert.AreEqual(2, tile.Pool.Count);
            CollectionAssert.DoesNotContain(tile.Pool, null);
            foreach (var c in tile.Pool)
                Assert.IsTrue(c == cardA || c == cardB);
        }

        [Test]
        public void RepopulateFromWeighted_InvalidWeightsSkipped()
        {
            var cardA = NewCard("A");
            var cardB = NewCard("B");
            var cardC = NewCard("C");
            var so = NewTileSO();
            so.Pool_Mode = TilePoolMode.Weighted;
            so.WeightedCardPool.Add(Entry(cardA, 0));
            so.WeightedCardPool.Add(Entry(cardB, 5));
            so.WeightedCardPool.Add(Entry(cardC, 5));
            var tile = NewTile(so);

            LogAssert.Expect(LogType.Warning, new Regex("invalid weight"));
            tile.TriggerRepopulate();

            // 2 valid entries (weight > 0) → 2 slots, never the weight=0 card.
            Assert.AreEqual(2, tile.Pool.Count);
            CollectionAssert.DoesNotContain(tile.Pool, cardA);
            foreach (var c in tile.Pool)
                Assert.IsTrue(c == cardB || c == cardC);
        }

        // ─── 6.3 RNG dispatch & FlatList path ────────────────────────

        [Test]
        public void RNGDispatch_SeededWhenInitialized()
        {
            var cardA = NewCard("A");
            var cardB = NewCard("B");
            var so = NewTileSO();
            so.Pool_Mode = TilePoolMode.Weighted;
            so.WeightedCardPool.Add(Entry(cardA, 1));
            so.WeightedCardPool.Add(Entry(cardB, 1));

            // Two tiles sampled under the same fresh seed must agree element-wise,
            // proving the seeded RNGProvider drove the draws (not UnityEngine.Random).
            RNGProvider.Initialize(7777);
            var t1 = NewTile(so);
            t1.TriggerRepopulate();
            var seq1 = new List<CardSO>(t1.Pool);

            RNGProvider.Initialize(7777);
            var t2 = NewTile(so);
            t2.TriggerRepopulate();
            var seq2 = new List<CardSO>(t2.Pool);

            CollectionAssert.AreEqual(seq1, seq2);
        }

        [Test]
        public void RNGDispatch_FallbackWhenUninitialized()
        {
            // No RNGProvider.Initialize → must fall back to UnityEngine.Random without throwing.
            Assert.IsFalse(RNGProvider.IsInitialized);

            var cardA = NewCard("A");
            var so = NewTileSO();
            so.Pool_Mode = TilePoolMode.Weighted;
            so.WeightedCardPool.Add(Entry(cardA, 3));
            var tile = NewTile(so);

            Assert.DoesNotThrow(() => tile.TriggerRepopulate());
            Assert.AreEqual(1, tile.Pool.Count);
            Assert.AreEqual(cardA, tile.Pool[0]);
        }

        [Test]
        public void FlatList_Mode_UsesCardPool()
        {
            var cardA = NewCard("A");
            var cardB = NewCard("B");
            var cardC = NewCard("C");
            var so = NewTileSO();
            so.Pool_Mode = TilePoolMode.FlatList;
            so.CardPool.AddRange(new[] { cardA, cardB, cardC, cardA });

            // shuffle off so the output is a faithful copy; multiset still asserted below.
            var tile = NewTile(so, shuffle: false);
            tile.TriggerRepopulate();

            Assert.AreEqual(so.CardPool.Count, tile.Pool.Count);
            CollectionAssert.AreEquivalent(so.CardPool, tile.Pool);
        }

        [Test]
        public void Weighted_Mode_SeededDeterminism()
        {
            // Property 7 (smoke): same seed → identical sequence across full reset.
            var cardA = NewCard("A");
            var cardB = NewCard("B");
            var cardC = NewCard("C");
            var so = NewTileSO();
            so.Pool_Mode = TilePoolMode.Weighted;
            so.WeightedCardPool.Add(Entry(cardA, 3));
            so.WeightedCardPool.Add(Entry(cardB, 1));
            so.WeightedCardPool.Add(Entry(cardC, 7));

            RNGProvider.Initialize(12345);
            var first = NewTile(so);
            first.TriggerRepopulate();
            var seqA = new List<CardSO>(first.Pool);

            RNGProvider.Reset();
            RNGProvider.Initialize(12345);
            var second = NewTile(so);
            second.TriggerRepopulate();
            var seqB = new List<CardSO>(second.Pool);

            CollectionAssert.AreEqual(seqA, seqB);
        }
    }
}
