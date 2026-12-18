using System.Collections.Generic;
using System.Reflection;
using Mustaverse.DEAL.Card;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.Modifier;
using NUnit.Framework;
using UnityEngine;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// 延遲載入的特性項目(只存 Resources 路徑):卡片的 3D 外觀用它,載入卡片定義時不會連帶載入 3D 資產。
    /// 這裡不放真的 Resources 資產,只測「沒載之前」的行為與卡片邏輯不受影響。
    /// </summary>
    public class DeferredTraitTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created) if (o != null) Object.DestroyImmediate(o);
            _created.Clear();
            TraitInfoLoader.Current = null;   // back to the default (Resources)
        }

        /// <summary>載入來源的替身:記錄被要求了幾次,非同步的回呼由測試決定什麼時候觸發。</summary>
        private sealed class FakeLoader : ITraitInfoLoader
        {
            public readonly Dictionary<string, TraitInfo> Assets = new Dictionary<string, TraitInfo>();
            public readonly List<string> SyncLoads = new List<string>();
            public readonly List<string> AsyncLoads = new List<string>();
            public bool HoldAsync;
            private readonly List<System.Action> _held = new List<System.Action>();

            public TraitInfo Load(string path)
            {
                SyncLoads.Add(path);
                return Assets.TryGetValue(path, out var asset) ? asset : null;
            }

            public void LoadAsync(string path, System.Action<TraitInfo> done)
            {
                AsyncLoads.Add(path);
                Assets.TryGetValue(path, out var asset);
                if (HoldAsync) _held.Add(() => done(asset));
                else done(asset);
            }

            public void ReleaseHeld()
            {
                var held = _held.ToArray();
                _held.Clear();
                foreach (var h in held) h();
            }
        }

        private T New<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            _created.Add(o);
            return o;
        }

        private ModifierTraitInfo Modifier()
        {
            var info = New<ModifierTraitInfo>();
            var trait = new ModifierTrait(new ModifierCondition[0], new ModifierEffect[0], ModifierType.ApplyOnEndOfTurn, 0);
            info.GetType().BaseType.GetField("trait", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(info, trait);
            return info;
        }

        private static TraitInfoEntry Deferred(string name) =>
            new TraitInfoEntry { name = name, resourcePath = "DeferredTraitTests/DoesNotExist/" + name };

        private CardSO Card(out ModifierTraitInfo modifier)
        {
            modifier = Modifier();
            var card = New<CardSO>();
            card.Traits = new TraitInfoArray
            {
                props = new List<TraitInfoEntry>
                {
                    Deferred("Diamond"),
                    new TraitInfoEntry { name = "Modifier", traitInfo = modifier },
                    Deferred("Outframe"),
                },
            };
            return card;
        }

        [Test]
        public void Entry_WithOnlyAPath_IsDeferredAndNotReady()
        {
            var e = Deferred("Diamond");
            Assert.IsTrue(e.IsDeferred);
            Assert.IsFalse(e.IsReady);
            Assert.IsNull(e.Loaded, "Loaded never loads");

            var direct = new TraitInfoEntry { name = "Modifier", traitInfo = Modifier(), resourcePath = "ignored" };
            Assert.IsFalse(direct.IsDeferred, "a direct reference wins over a path");
            Assert.IsTrue(direct.IsReady);
        }

        [Test]
        public void LookupsWithoutLoading_SkipDeferredEntries()
        {
            var card = Card(out var modifier);

            Assert.AreSame(modifier, card.Traits.FirstOrDefault(t => t is ModifierTraitInfo));
            Assert.IsNull(card.Traits.FirstOrDefault(t => !(t is ModifierTraitInfo)), "unloaded entries are not offered to the predicate");
            Assert.IsNull(card.Traits.GetLoadedByName("Diamond"));
            Assert.AreSame(modifier, card.Traits.GetLoadedByName("Modifier"));
            Assert.IsTrue(card.Traits.HasPendingDeferred);
        }

        [Test]
        public void CardModel_IgnoresDeferredEntries_SoTheTraitCountNeverChanges()
        {
            var card = Card(out var modifier);
            var model = new CardModel(card, null);

            Assert.AreEqual(1, model.Traits.Count, "only the logic trait is part of the card");
            Assert.AreEqual(1, model.BaseTraitCount);
            Assert.AreSame(modifier.Trait, model.Traits[0]);
        }

        [Test]
        public void LoadDeferredAsync_WithNothingToLoad_CallsBackAtOnce()
        {
            var card = New<CardSO>();
            card.Traits = new TraitInfoArray
            {
                props = new List<TraitInfoEntry> { new TraitInfoEntry { name = "Modifier", traitInfo = Modifier() } },
            };
            bool done = false;
            card.Traits.LoadDeferredAsync(() => done = true);
            Assert.IsTrue(done);
            Assert.IsFalse(card.Traits.HasPendingDeferred);
        }

        [Test]
        public void Loader_DefaultsToResources_AndNullRestoresTheDefault()
        {
            Assert.AreSame(ResourcesTraitInfoLoader.Instance, TraitInfoLoader.Current);
            TraitInfoLoader.Current = new FakeLoader();
            TraitInfoLoader.Current = null;
            Assert.AreSame(ResourcesTraitInfoLoader.Instance, TraitInfoLoader.Current);
        }

        [Test]
        public void Resolve_UsesTheConfiguredLoader_AndLoadsOnce()
        {
            var visual = Modifier();
            var loader = new FakeLoader();
            loader.Assets["cards/diamond"] = visual;
            TraitInfoLoader.Current = loader;
            var e = new TraitInfoEntry { name = "Diamond", resourcePath = "cards/diamond" };

            Assert.AreSame(visual, e.Resolve());
            Assert.AreSame(visual, e.Resolve());
            Assert.AreSame(visual, e.Loaded);
            Assert.AreEqual(1, loader.SyncLoads.Count, "a loaded entry is not loaded again");

            e.ReleaseDeferred();
            Assert.IsFalse(e.IsReady, "releasing drops the reference; the entry is still deferred");
            Assert.IsTrue(e.IsDeferred);
        }

        [Test]
        public void LoadAsync_SendsOneRequest_AndCallsEveryWaiter()
        {
            var visual = Modifier();
            var loader = new FakeLoader { HoldAsync = true };
            loader.Assets["cards/diamond"] = visual;
            TraitInfoLoader.Current = loader;
            var e = new TraitInfoEntry { name = "Diamond", resourcePath = "cards/diamond" };

            int calls = 0;
            e.LoadAsync(() => calls++);
            e.LoadAsync(() => calls++);
            Assert.AreEqual(1, loader.AsyncLoads.Count, "one request per entry at a time");
            Assert.AreEqual(0, calls);
            Assert.IsFalse(e.IsReady);

            loader.ReleaseHeld();
            Assert.AreEqual(2, calls);
            Assert.AreSame(visual, e.Loaded);

            e.LoadAsync(() => calls++);
            Assert.AreEqual(3, calls, "already loaded: calls back at once");
            Assert.AreEqual(1, loader.AsyncLoads.Count);
        }

        [Test]
        public void LoadAsync_ThatFinishesInsideTheCall_StillCallsBack()
        {
            var visual = Modifier();
            var loader = new FakeLoader();
            loader.Assets["cards/diamond"] = visual;
            TraitInfoLoader.Current = loader;
            var card = New<CardSO>();
            card.Traits = new TraitInfoArray
            {
                props = new List<TraitInfoEntry>
                {
                    new TraitInfoEntry { name = "Diamond", resourcePath = "cards/diamond" },
                    new TraitInfoEntry { name = "Missing", resourcePath = "cards/missing" },
                },
            };

            bool done = false;
            card.Traits.LoadDeferredAsync(() => done = true);

            Assert.IsTrue(done, "called back once every entry has answered, found or not");
            Assert.AreSame(visual, card.Traits.GetLoadedByName("Diamond"));
            Assert.IsNull(card.Traits.GetLoadedByName("Missing"));
        }

        [Test]
        public void Resolve_WhileAnAsyncLoadIsPending_ReturnsAtOnce_AndTheWaiterIsStillCalled()
        {
            var visual = Modifier();
            var loader = new FakeLoader { HoldAsync = true };
            loader.Assets["cards/diamond"] = visual;
            TraitInfoLoader.Current = loader;
            var e = new TraitInfoEntry { name = "Diamond", resourcePath = "cards/diamond" };

            bool called = false;
            e.LoadAsync(() => called = true);
            Assert.AreSame(visual, e.Resolve(), "a caller that cannot wait loads synchronously");
            Assert.IsFalse(called);

            loader.ReleaseHeld();
            Assert.IsTrue(called);
            Assert.AreSame(visual, e.Loaded);
        }

        [Test]
        public void Resolve_MissingPath_ReturnsNull_AndStaysDeferred()
        {
            var e = Deferred("Diamond");
            Assert.IsNull(e.Resolve());
            Assert.IsTrue(e.IsDeferred);
            e.ReleaseDeferred();
            Assert.IsFalse(e.IsReady);
        }
    }
}
