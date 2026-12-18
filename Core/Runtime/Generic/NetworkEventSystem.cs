using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mustaverse.DEAL
{
    public class EventMsg
    {
        public EventType Type
        {
            get;
            set;
        }

        public BasePayload Data
        {
            get;
            set;
        }
    }

    public interface IEventListener
    {
        void OnEvent(EventMsg e);
    }

    /// <summary>
    /// The NetworkEventSystem class provides a centralized event system for network events.
    /// It allows attaching and detaching event listeners, broadcasting events, and handling network-related operations.
    /// </summary>
    public static class NetworkEventSystem
    {
        public static readonly Dictionary<EventType, Type> EventPayloadMap = new Dictionary<EventType, Type>()
        {
            {EventType.STATE_EVENT, typeof(StateEventPayload)},
            {EventType.ACTION_EVENT, typeof(ActionPayload)},
            {EventType.VIEW_EVENT, typeof(BasePayload)},
        };

        private static Dictionary<string, object> _customProperties = new Dictionary<string, object>();

        public static INetworkAdapter NetworkAdapter
        {
            get => networkAdapter;
            set
            {
                if (value == null)
                {
                    DealLogger.LogWarning(LogCategory.Network, "PhotonNetwork.NetworkAdapter cannot be set to null. It will default back to using the 'DefaultNetworkAdapter'");
                    networkAdapter = new DefaultNetworkAdapter();
                }
                else
                {
                    networkAdapter = value;
                }
            }
        }
        private static INetworkAdapter networkAdapter;

        static NetworkEventSystem()
        {
#if !UNITY_EDITOR || !UNITY_2019_4_OR_NEWER
            StaticReset();  // in builds, we just reset/init the client once; in OLDER unity editor versions there is no RuntimeInitializeOnLoadMethod, so call reset
#endif
        }

#if UNITY_EDITOR && UNITY_2019_4_OR_NEWER
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
#endif
        private static void StaticReset()
        {
            NetworkAdapter = new DefaultNetworkAdapter();
        }

        private static Dictionary<string, List<IEventListener>> _eventListeners = new Dictionary<string, List<IEventListener>>();
        /// <summary>
        /// Attach a listener to an event type.
        /// </summary>
        /// <param name="eventName"> The string event name to attach the listener to. </param>
        /// <param name="listener"> The listener to attach to, must implement IEventListener. </param>
        public static void AttachListener(string eventName, IEventListener listener)
        {
            if (!_eventListeners.TryGetValue(eventName, out var listeners))
            {
                listeners = new List<IEventListener>();
                _eventListeners.Add(eventName, listeners);
            }
            listeners.Add(listener);
        }

        /// <summary>
        /// Detach a listener from an event type.
        /// </summary>
        /// <param name="eventName"> The string event name to detach the listener from. </param>
        /// <param name="listener"> The listener to detach, must implement IEventListener. </param>
        public static void DetachListener(string eventName, IEventListener listener)
        {
            if (_eventListeners.TryGetValue(eventName, out var listeners))
            {
                listeners.Remove(listener);
                if (listeners.Count <= 0)
                {
                    _eventListeners.Remove(eventName);
                }
            }
        }

        /// <summary>
        /// Attach a listener to an event type.
        /// </summary>
        /// <param name="eventType"> The event type to attach the listener to. </param>
        /// <param name="listener"> The listener to attach to, must implement IEventListener. </param>
        public static void AttachListener(EventType eventType, IEventListener listener)
        {
            AttachListener(eventType.ToString(), listener);
        }

        /// <summary>
        /// Detach a listener from an event type.
        /// </summary>
        /// <param name="eventType"> The event type to detach the listener from. </param>
        /// <param name="listener"> The listener to detach, must implement IEventListener. </param>
        public static void DetachListener(EventType eventType, IEventListener listener)
        {
            DetachListener(eventType.ToString(), listener);
        }
        
        /// <summary>
        /// Broadcast an event to all connected clients, can also be used to send events to the local client.
        /// </summary>
        /// <param name="eventType"> The event type to broadcast. </param>
        /// <param name="data"> The data to send with the event. </param>
        public static void BroadcastEvent(EventType eventType, BasePayload data)
        {
            NetworkAdapter.RaiseEvent(eventType, data);
        }

        /// <summary>
        /// Called when an event is received from the selected network adapter.
        /// </summary>
        /// <param name="eventType"> The event type received. </param>
        /// <param name="data"> The data received with the event. </param>
        public static void ReceiveEvent(EventType eventType, string data)
        {
            DealLogger.Log(LogCategory.Network, $"[Receive Event] Event type: {eventType}, data: {data}");

            if (!EventPayloadMap.TryGetValue(eventType, out var payloadType))
            {
                DealLogger.Log(LogCategory.Network, $"No payload type found for event type {eventType}");
                return;
            }

            var payload = JsonConverter.FromJson(data, payloadType) as BasePayload;
            if (payload is { receiverViewIds: { Length: > 0 } })
            {
                // Only proceed if DealEngine.Instance.LocalAvatar.PlayerId is in payload.receiverViewIds
                if (!payload.receiverViewIds.Contains(DealEngine.Instance.LocalAvatarId)) return;
            }

            DealNotices.RaiseEventReceived(eventType, payload, data);

            if (!_eventListeners.TryGetValue(eventType.ToString(), out var listeners)) return;
            foreach (var listener in listeners)
            {
                listener.OnEvent(new EventMsg()
                {
                    Type = eventType,
                    Data = payload,
                });
            }
        }

        /// <summary>
        /// Instantiate a prefab on the network.
        /// </summary>
        /// <param name="prefabPath"> The path to the prefab to instantiate. </param>
        /// <param name="position"> The position to instantiate the prefab at. </param>
        /// <param name="rotation"> The rotation to instantiate the prefab with. </param>
        /// <returns> The instantiated GameObject. </returns>
        public static GameObject Instantiate(string prefabPath, Vector3 position, Quaternion rotation)
        {
            return networkAdapter.Instantiate(prefabPath, position, rotation);
        }
        
        /// <summary>
        /// Destroy a GameObject on the network.
        /// </summary>
        /// <param name="go"> The GameObject to destroy. </param>
        public static void Destroy(GameObject go)
        {
            networkAdapter.Destroy(go);
        }

        /// <summary>
        /// Find a GameObject by its uniqueId.
        /// </summary>
        /// <param name="uniqueId"> The uniqueId of the GameObject to find. </param>
        /// <returns> The GameObject found. </returns>
        public static GameObject Find(int uniqueId)
        {
            return networkAdapter.FindGameObject(uniqueId);
        }

        /// <summary>
        /// Find a Component via its GameObject uniqueId.
        /// </summary>
        /// <param name="uniqueId"> The uniqueId of the GameObject to find. </param>
        /// <typeparam name="T"> The type of Component to find. </typeparam>
        /// <returns> The Component found. </returns>
        public static T Find<T>(int uniqueId) where T : Component
        {
            return Find(uniqueId).GetComponent<T>();
        }

        /// <summary>
        /// Get the uniqueId of a GameObject.
        /// </summary>
        /// <param name="target"> The Component to get the uniqueId of. </param>
        /// <returns> The uniqueId of the Component's GameObject. </returns>
        public static int GetUniqueId(Component target)
        {
            return GetUniqueId(target.gameObject);
        }

        /// <summary>
        /// Get the uniqueId of a Unity Object.
        /// </summary>
        /// <param name="target"> The Object to get the uniqueId of. </param>
        /// <returns> The uniqueId of the GameObject. </returns>
        public static int GetUniqueId(Object target)
        {
            return networkAdapter.GetUniqueId(target);
        }

        /// <summary>
        /// Check if the owner of a GameObject is the local client.
        /// </summary>
        /// <param name="target"> The Component to check the owner of. </param>
        /// <returns> True if the owner of the GameObject is the local client, false otherwise. </returns>
        public static bool CheckLocalView(Component target)
        {
            return CheckLocalView(target.gameObject);
        }

        /// <summary>
        /// Check if the owner of a GameObject is the local client.
        /// </summary>
        /// <param name="target"> The GameObject to check the owner of. </param>
        /// <returns> True if the owner of the GameObject is the local client, false otherwise. </returns>
        public static bool CheckLocalView(GameObject target)
        {
            return networkAdapter.CheckLocalView(target);
        }

        /// <summary>
        /// Check if two GameObjects are owned by the same client.
        /// </summary>
        /// <param name="a"> The first Component to check the owner of. </param>
        /// <param name="b"> The second Component to check the owner of. </param>
        /// <returns> True if the GameObjects are owned by the same client, false otherwise. </returns>
        public static bool IsSameViewOwner(Component a, Component b)
        {
            return IsSameViewOwner(a.gameObject, b.gameObject);
        }

        /// <summary>
        /// Check if two GameObjects are owned by the same client.
        /// </summary>
        /// <param name="a"> The first GameObject to check the owner of. </param>
        /// <param name="b"> The second GameObject to check the owner of. </param>
        /// <returns> True if the GameObjects are owned by the same client, false otherwise. </returns>
        public static bool IsSameViewOwner(GameObject a, GameObject b)
        {
            return networkAdapter.IsSameViewOwner(a, b);
        }

        public static bool IsMasterClient => networkAdapter.IsMasterClient();
        
        public static bool IsOwnedByMasterClient(GameObject go) => networkAdapter.IsOwnedByMasterClient(go);

        public static void SetCustomProperty(string key, object value)
        {
            networkAdapter.SetCustomProperty(key, value);
        }

        public static void SetCardHolderProperty(CardHolder holder, string key, GenericProperty value)
        {
            networkAdapter.SetCardHolderProperty(holder, key, value);
        }
        
        public static void SetPlayerCustomProperty(Avatar avatar, string key, object value)
        {
            networkAdapter.SetPlayerCustomProperty(avatar, key, value);
        }

        public static void SetLocalCustomProperty(string key, object value)
        {
            _customProperties[key] = value;
        }

        public static object GetCustomProperty(string key)
        {
            return networkAdapter.GetCustomProperty(key);
        }

        public static GenericProperty GetCardHolderCustomProperty(CardHolder holder, string key)
        {
            return networkAdapter.GetCardHolderCustomProperty(holder, key);
        }
        
        public static object GetPlayerCustomProperty(Avatar avatar, string key)
        {
            return networkAdapter.GetPlayerCustomProperty(avatar, key);
        }

        public static object GetLocalCustomProperty(string key)
        {
            return _customProperties[key];
        }

        public static void RPC(MonoBehaviour caller, string methodName, RpcTargetType target, params object[] parameters)
        {
            NetworkAdapter.RPC(caller, methodName, target, parameters);
        }

        /// <summary>
        /// Transfer ownership of a GameObject to a new client.
        /// </summary>
        /// <param name="go"> The GameObject to transfer ownership of. </param>
        /// <param name="newOwnerAvatar"> The Avatar of the new owner. </param>
        public static void TransferOwnership(GameObject go, Avatar newOwnerAvatar)
        {
            NetworkAdapter.TransferOwnership(go, newOwnerAvatar);
        }

        /// <summary>
        /// Transfer ownership of a GameObject to the master client.
        /// </summary>
        /// <param name="go"> The GameObject to transfer ownership of. </param>
        public static void TransferOwnershipToMaster(GameObject go)
        {
            NetworkAdapter.TransferOwnershipToMaster(go);
        }
        
        public static void InvokeCachedEvent<T>(T component, string eventName, GlobalEnum.PropertyType dataType, object data) where T : Object
        {
            switch (dataType)
            {
                case GlobalEnum.PropertyType.Int:
                {
                    var cachedEvent = new CachedEvent<T, int>(component, eventName);
                    cachedEvent.Invoke((int) data);
                    break;
                }
                case GlobalEnum.PropertyType.Float:
                {
                    var cachedEvent = new CachedEvent<T, float>(component, eventName);
                    cachedEvent.Invoke((float) data);
                    break;
                }
                case GlobalEnum.PropertyType.Bool:
                {
                    var cachedEvent = new CachedEvent<T, bool>(component, eventName);
                    cachedEvent.Invoke((bool) data);
                    break;
                }
                case GlobalEnum.PropertyType.String:
                {
                    var cachedEvent = new CachedEvent<T, string>(component, eventName);
                    cachedEvent.Invoke((string) data);
                    break;
                }
                case GlobalEnum.PropertyType.Void:
                {
                    var cachedEvent = new CachedEvent<T>(component, eventName);
                    cachedEvent.Invoke();
                    break;
                }
                case GlobalEnum.PropertyType.ActorArgs:
                {
                    var cachedEvent = new CachedEvent<T, ActorArgs>(component, eventName);
                    cachedEvent.Invoke((ActorArgs) data);
                    break;
                }
                case GlobalEnum.PropertyType.CardSO:
                {
                    var cachedEvent = new CachedEvent<T, CardSOJsonData>(component, eventName);
                    cachedEvent.Invoke((CardSOJsonData) data);
                    break;
                }
                default:
                    DealLogger.LogError(LogCategory.Network, $"Unknown data type {dataType}");
                    break;
            }
        }
    }

    public enum EventType : byte
    {
        STATE_EVENT = 0,
        ACTION_EVENT = 1,
        VIEW_EVENT = 2,
    }

    public enum RpcTargetType : byte
    {
        All = 0, // everyone including this client
        Others = 1, // everyone except this client
        MasterClient = 2, // only the master client
        AllBuffered = 3, // everyone including this client, buffered (offline)
        OthersBuffered = 4, // everyone except this client, buffered (offline)
        AllViaServer = 5, // everyone including this client (but not buffered)
        AllBufferedViaServer = 6 // everyone including this client, buffered (via server)
    }

    public interface IDealInstantiateCallback
    {
        void OnInstantiate();
    }

    [Serializable]
    public class CachedEvent<T> where T : Object
    {
        public T target;
        public string methodName;
        protected static Dictionary<string, Action> _cachedCallbacks = new Dictionary<string, Action>();

        public CachedEvent(Object target, string methodName)
        {
            this.target = (T)target;
            this.methodName = methodName;
        }

        public void Invoke()
        {
            var key = $"{target.GetInstanceID()}.{methodName}";
            if (!_cachedCallbacks.TryGetValue(key, out var callback))
            {
                callback = InitCallback();
                _cachedCallbacks.Add(key, callback);
            }
            callback?.Invoke();
        }

        public virtual Action InitCallback()
        {
            var methodInfo = typeof(T).GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (methodInfo == null)
            {
                DealLogger.LogError(LogCategory.Event, $"Method {methodName} not found in type {typeof(T).ToString()}");
                return null;
            }
            return (Action)Delegate.CreateDelegate(typeof(Action), target, methodInfo);
        }
    }

    [Serializable]
    public class CachedEvent<T, T1> : CachedEvent<T> where T : Object
    {
        protected new static Dictionary<string, Action<T1>> _cachedCallbacks = new Dictionary<string, Action<T1>>();

        public CachedEvent(Object target, string methodName) : base(target, methodName)
        {
        }

        public void Invoke(T1 arg1)
        {
            var key = $"{target.GetInstanceID()}.{methodName}";
            if (!_cachedCallbacks.TryGetValue(key, out var callback))
            {
                callback = InitCallback();
                _cachedCallbacks.Add(key, callback);
            }
            callback?.Invoke(arg1);
        }

        public new Action<T1> InitCallback()
        {
            var methodInfo = typeof(T).GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (methodInfo == null)
            {
                DealLogger.LogError(LogCategory.Event, $"Method {methodName} not found in type {typeof(T).ToString()}");
                return null;
            }
            return (Action<T1>)Delegate.CreateDelegate(typeof(Action<T1>), target, methodInfo);
        }
    }

    // TODO: Static version under construction...
    // [Serializable]
    // public class CachedStaticEvent // To cache the delegate and avoid repeated reflection
    // {
    //     public string typeName, methodName;
    //     private static Dictionary<string, Action> _cachedCallbacks = new Dictionary<string, Action>();
    //     
    //     public CachedStaticEvent(string typeName, string methodName)
    //     {
    //         this.typeName = typeName;
    //         this.methodName = methodName;
    //     }
    //     
    //     public CachedStaticEvent(object target, string methodName)
    //     {
    //         this.typeName = $"{target.GetType().ToString()}, {target.GetType().Assembly.GetName().Name}";
    //         this.methodName = methodName;
    //     }
    //     
    //     public void Invoke()
    //     {
    //         var key = $"{typeName}.{methodName}";
    //         if (!_cachedCallbacks.TryGetValue(key, out var callback))
    //         {
    //             callback = InitCallback();
    //             _cachedCallbacks.Add(key, callback);
    //         }
    //         callback?.Invoke();
    //     }
    //     
    //     public void Invoke(params object[] args)
    //     {
    //         var key = $"{typeName}.{methodName}";
    //         if (!_cachedCallbacks.TryGetValue(key, out var callback))
    //         {
    //             callback = InitCallback();
    //             _cachedCallbacks.Add(key, callback);
    //         }
    //         if (args.Length == 0)
    //             callback?.Invoke();
    //         else
    //             callback?.DynamicInvoke(args);
    //     }
    //     
    //     public virtual Action InitCallback()
    //     {
    //         var target = Type.GetType(typeName, true, false);
    //         var methodInfo = target.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
    //         if (methodInfo == null)
    //         {
    //             Debug.LogError($"Method {methodName} not found in type {typeName}");
    //             return null;
    //         }
    //         var d = (Action) Delegate.CreateDelegate(typeof(Action), methodInfo);
    //         return d;
    //     }
    // }
}
