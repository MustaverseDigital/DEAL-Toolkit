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
                // Prevent creating new instances during application quit or when not playing
                if (_applicationIsQuitting || !Application.isPlaying)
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
            // Don't initialize if application is quitting
            if (_applicationIsQuitting || !Application.isPlaying)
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
            // Don't process dialog events if application is quitting
            if (_applicationIsQuitting || !Application.isPlaying)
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
