using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// LocalizedString now lives in the DEAL namespace (Generic/LocalizedString.cs)
// and no longer requires the Localization submodule.

namespace Mustaverse.DEAL.CardTrait
{
    [Serializable]
    public abstract class Trait
    {
        [SerializeField] 
        protected LocalizedString description;
        public string Description => description;
        /// <summary>未解析的描述本體(含參數)。給要單獨取用某個參數的 UI 用。</summary>
        public LocalizedString DescriptionSource => description;
        [SerializeField] 
        protected bool isStatic;
        public bool IsStatic => isStatic;
    }

    /// <summary>
    /// 延遲載入的特性從哪裡來。預設從 Resources 讀(<see cref="ResourcesTraitInfoLoader"/>);
    /// 遊戲改用 Addressables 或自己的資源系統時實作這個介面,設到 <see cref="TraitInfoLoader.Current"/>。
    /// </summary>
    public interface ITraitInfoLoader
    {
        /// <summary>同步載入;找不到回 null。</summary>
        TraitInfo Load(string path);

        /// <summary>非同步載入;載完(或找不到,給 null)時呼叫一次 <paramref name="done"/>,可以在同一個呼叫內就回呼。</summary>
        void LoadAsync(string path, Action<TraitInfo> done);
    }

    /// <summary>目前使用的延遲載入來源。</summary>
    public static class TraitInfoLoader
    {
        private static ITraitInfoLoader _current = ResourcesTraitInfoLoader.Instance;

        /// <summary>設成 null 會回到預設的 Resources 載入。</summary>
        public static ITraitInfoLoader Current
        {
            get => _current;
            set => _current = value ?? ResourcesTraitInfoLoader.Instance;
        }
    }

    /// <summary>預設來源:路徑是 Resources 底下的路徑(不含副檔名)。</summary>
    public sealed class ResourcesTraitInfoLoader : ITraitInfoLoader
    {
        public static readonly ResourcesTraitInfoLoader Instance = new ResourcesTraitInfoLoader();

        public TraitInfo Load(string path) => Resources.Load<TraitInfo>(path);

        public void LoadAsync(string path, Action<TraitInfo> done)
        {
            var request = Resources.LoadAsync<TraitInfo>(path);
            if (request.isDone) { done?.Invoke(request.asset as TraitInfo); return; }
            request.completed += _ => done?.Invoke(request.asset as TraitInfo);
        }
    }

    /// <summary>
    /// 卡片定義上的一個特性。一般是直接引用 <see cref="traitInfo"/>;
    /// 延遲載入時 <see cref="traitInfo"/> 留空、只存 <see cref="resourcePath"/>,用到時才透過
    /// <see cref="TraitInfoLoader"/> 載入 —— 適合只給畫面用的重資產(例如卡片的 3D 外觀),
    /// 載入卡片定義時不會連帶把它們載進來。
    /// </summary>
    [Serializable]
    public class TraitInfoEntry
    {
        public string name;
        public TraitInfo traitInfo;

        [Tooltip("延遲載入:traitInfo 留空,只存給載入來源的路徑,用到時才載。" +
                 "預設的來源是 Resources(路徑不含副檔名)。")]
        public string resourcePath;

        [NonSerialized] private TraitInfo _loaded;
        [NonSerialized] private bool _loading;
        [NonSerialized] private Action _waiting;

        /// <summary>這個特性是延遲載入的(沒有直接引用,只有路徑)。</summary>
        public bool IsDeferred => traitInfo == null && !string.IsNullOrEmpty(resourcePath);

        /// <summary>已經可以用了(直接引用,或延遲載入的已經載好)。</summary>
        public bool IsReady => traitInfo != null || _loaded != null;

        /// <summary>不載入,只回傳已經有的(直接引用或已載好的);延遲載入還沒載時回 null。</summary>
        public TraitInfo Loaded => traitInfo != null ? traitInfo : _loaded;

        /// <summary>
        /// 取得特性;延遲載入還沒載時同步載入。會卡一下,能先 <see cref="LoadAsync"/> 的地方就先載。
        /// </summary>
        public TraitInfo Resolve()
        {
            if (traitInfo != null) return traitInfo;
            if (_loaded == null && IsDeferred)
            {
                _loaded = TraitInfoLoader.Current.Load(resourcePath);
                if (_loaded == null) WarnMissing();
            }
            return _loaded;
        }

        /// <summary>非同步載入;已經可以用時下一行就回呼。同一個項目同時只送一個請求。</summary>
        public void LoadAsync(Action done)
        {
            if (!IsDeferred || _loaded != null) { done?.Invoke(); return; }
            _waiting += done;
            if (_loading) return;
            _loading = true;
            TraitInfoLoader.Current.LoadAsync(resourcePath, Finish);
        }

        /// <summary>放掉已載入的參考;真正釋放記憶體由載入來源決定(Resources 要等 <c>Resources.UnloadUnusedAssets</c>)。</summary>
        public void ReleaseDeferred()
        {
            if (!IsDeferred) return;
            _loaded = null;
        }

        private void Finish(TraitInfo asset)
        {
            _loading = false;
            if (_loaded == null) _loaded = asset;
            if (_loaded == null) WarnMissing();
            var waiting = _waiting;
            _waiting = null;
            waiting?.Invoke();
        }

        private void WarnMissing() =>
            DealLogger.LogWarning(LogCategory.Card, $"[TraitInfoEntry] '{name}': nothing to load at '{resourcePath}'");
    }
    
    [Serializable]
    public abstract class TraitInfo : ScriptableObject
    {
        public abstract object BaseValue { get; }
    }

    [Serializable]
    public abstract class TraitInfo<T> : TraitInfo where T : Trait
    {
        [SerializeField]
        protected T trait;
        public T Trait => trait;
        public override object BaseValue => trait;
    }
    
    [Serializable]
    public class TraitInfoArray
    {
        [SerializeField]
        public List<TraitInfoEntry> props;

        /// <summary>在已經可以用的特性裡找;延遲載入、還沒載的不會被載入,也不會被比對。</summary>
        public TraitInfo FirstOrDefault(Func<TraitInfo, bool> func)
        {
            return props?.Select(e => e?.Loaded).Where(t => t != null).FirstOrDefault(func);
        }

        /// <summary>依名稱取得;延遲載入的會在這裡同步載入。</summary>
        public TraitInfo GetByName(string name)
        {
            return props?.FirstOrDefault(e => e != null && e.name == name)?.Resolve();
        }

        /// <summary>依名稱取得,不載入;延遲載入還沒載時回 null。</summary>
        public TraitInfo GetLoadedByName(string name)
        {
            return props?.FirstOrDefault(e => e != null && e.name == name)?.Loaded;
        }

        /// <summary>還有延遲載入、尚未載好的特性。</summary>
        public bool HasPendingDeferred
        {
            get
            {
                if (props == null) return false;
                foreach (var e in props)
                    if (e != null && e.IsDeferred && !e.IsReady) return true;
                return false;
            }
        }

        /// <summary>非同步載入所有延遲載入的特性,全部載好後回呼一次(沒有要載的就立刻回呼)。</summary>
        public void LoadDeferredAsync(Action done)
        {
            int pending = 1;
            void One()
            {
                if (--pending == 0) done?.Invoke();
            }
            if (props != null)
            {
                foreach (var e in props)
                {
                    if (e == null || !e.IsDeferred || e.IsReady) continue;
                    pending++;
                    e.LoadAsync(One);
                }
            }
            One();
        }

        /// <summary>放掉所有延遲載入的特性;記憶體在下一次 <c>Resources.UnloadUnusedAssets</c> 釋放。</summary>
        public void ReleaseDeferred()
        {
            if (props == null) return;
            foreach (var e in props) e?.ReleaseDeferred();
        }
    }
}