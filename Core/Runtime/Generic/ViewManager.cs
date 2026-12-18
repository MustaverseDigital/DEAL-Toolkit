using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Mustaverse.DEAL.Event;

namespace Mustaverse.DEAL.UI
{
    public class ViewManager : MonoBehaviour, IEventListener
    {
        protected static ViewManager _instance = null;
        private static bool _applicationIsQuitting = false;

        public static ViewManager Instance
        {
            get
            {
                // 同 DealEngine.Instance:只有真的沒在跑才短路。
                // _applicationIsQuitting 在 WebGL 上會被切分頁誤觸,不能拿它當
                // 「不要再找 ViewManager」的依據。
                if (!Application.isPlaying)
                {
                    return _instance;
                }

                if (_instance == null)
                {
                    // Try to find any ViewManager (including subclasses) in the scene
                    _instance = FindFirstObjectByType<ViewManager>();
                    
                    // If no ViewManager found, log warning but don't create new one
                    if (_instance == null)
                    {
                        var currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                        DealLogger.LogWarning(LogCategory.UI, $"ViewManager.Instance: No ViewManager found in scene '{currentScene}'. Make sure a ViewManager or its subclass (a ViewManager subclass) exists in the scene.");
                    }
                }

                return _instance;
            }
        }

        public event Action<bool> OnCardHighlight;
        public event Action<SelectiveHighlightData> OnSelectiveCardHighlight;

        [SerializeField]
        protected DialogManager mDialogManager;

        protected virtual void Awake()
        {
            // 一個新的 ViewManager 正在 Awake,就表示應用還活著 —— 不論之前是否
            // 收過 OnApplicationQuit。WebGL 上 OnApplicationQuit 會在切分頁 /
            // pagehide 時就送出,但頁面不會真的關掉、遊戲繼續跑;而這個旗標原本
            // 只設不清,一旦被設過就永久封鎖下面的 AttachListener。
            //
            // 後果正是「教學卡在 TutorialStart」:TutorialStart 的最後一個 entry
            // action 廣播 VIEW_EVENT 去開教學面板,沒有 listener 就沒人開面板;
            // 而它的唯一出口條件是 EndOfSystemLockCondition,解鎖也來自那個面板,
            // 於是 systemLock 永遠是 true、tutorialOverlayActive 永遠是 false。
            // (間歇性就來自這裡:玩家這局有沒有切過分頁決定了會不會中。)
            _applicationIsQuitting = false;

            if (!Application.isPlaying)
            {
                return;
            }

            // If no instance exists, make this the instance
            if (_instance == null)
            {
                _instance = this;
            }
            // If an instance already exists and it's not this one, destroy this duplicate
            else if (_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            NetworkEventSystem.AttachListener(EventType.VIEW_EVENT, this);
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                NetworkEventSystem.DetachListener(EventType.VIEW_EVENT, this);
                _instance = null;
            }
            else
            {
                // 這一份不是 singleton,但它仍然可能註冊過(舊場景先 Awake、
                // 新場景搶到 _instance 的競態下)。不解除就會留下指向已銷毀物件的
                // listener,事件送過去等於掉進黑洞。
                NetworkEventSystem.DetachListener(EventType.VIEW_EVENT, this);
            }
        }

        private void OnApplicationQuit()
        {
            _applicationIsQuitting = true;
        }

        public virtual void OnEvent(EventMsg e)
        {
            if (e.Type == EventType.VIEW_EVENT && e.Data is BasePayload payload)
            {
                switch (payload.eventKey)
                {
                    case "OpenDialog":
                        OnOpenDialog(payload);
                        break;
                    case "SelectionModeHighlight":
                        if (payload.data is bool highlight)
                        {
                            DealLogger.Log(LogCategory.UI, $"ViewManager: Selection mode changed, highlight: {highlight}");
                            OnCardHighlight?.Invoke(highlight);
                        }
                        break;
                    case "SelectiveCardHighlight":
                        if (payload.data is SelectiveHighlightData selectiveData)
                        {
                            DealLogger.Log(LogCategory.UI, $"ViewManager: Selective highlight changed, active: {selectiveData.isActive}, targets: {selectiveData.targetCards?.Count ?? 0}");
                            OnSelectiveCardHighlight?.Invoke(selectiveData);
                        }
                        break;
                    // 可在此擴充更多 UI 相關事件
                }
            }
        }

        private void OnOpenDialog(BasePayload payload)
        {
            // 同 Awake 的說明:_applicationIsQuitting 在 WebGL 上會被「切分頁」誤觸,
            // 而且只設不清。若這裡還拿它擋事件,玩家在教學中途切一次分頁回來,
            // 下一個要開的對話框就直接被吞掉 —— 又是一種「卡住、沒有對話框」。
            if (!Application.isPlaying)
            {
                return;
            }

            var data = (PopDialogData)payload.data;
            if (data.TargetIds == null || data.TargetIds.Length == 0)
            {
                // Check if DealEngine instance is available before accessing it
                if (DealEngine.Instance == null)
                {
                    DealLogger.LogWarning(LogCategory.UI, "DealEngine.Instance is null, cannot access LocalAvatar for dialog");
                    return;
                }

                var localAvatar = DealEngine.Instance.LocalAvatar;
                if (localAvatar == null)
                {
                    DealLogger.LogWarning(LogCategory.UI, "LocalAvatar is null, cannot open dialog");
                    return;
                }

                data.CallbackActionTargetId = localAvatar.PlayerId;
                mDialogManager.OpenDialog(localAvatar, data);
            }
            else
            {
                foreach (var avatarId in data.TargetIds)
                {
                    data.CallbackActionTargetId = avatarId;
                    var avatar = NetworkEventSystem.Find<Avatar>(avatarId);
                    switch (avatar.AvatarType)
                    {
                        case GlobalEnum.AvatarType.Npc:
                            avatar.OnNpcProcessDialog(data);
                            break;
                        case GlobalEnum.AvatarType.Player:
                            mDialogManager.OpenDialog(avatar, data);
                            break;
                        default:
                            break;
                    }
                }
            }
        }
    }
}
