using System.Collections.Generic;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// Interface for network adapter <para/>
    /// Implement this interface to adapt to different network solutions <para/>
    /// The default method is used for local, an example of photon implementation can be found in sample package
    /// </summary>
    public interface INetworkAdapter
    {
        GameObject Instantiate(string prefabId, Vector3 position, Quaternion rotation);
        void Destroy(GameObject go);
        void SetCustomProperty(string key, object value);
        void SetCardHolderProperty(CardHolder holder, string key, GenericProperty value);
        void SetPlayerCustomProperty(Avatar avatar, string key, object value);
        object GetCustomProperty(string key);
        GenericProperty GetCardHolderCustomProperty(CardHolder holder, string key);
        object GetPlayerCustomProperty(Avatar avatar, string key);
        void RaiseEvent(EventType eventType, BasePayload data);
        void RPC(MonoBehaviour caller, string methodName, RpcTargetType target, object[] parameters);
        GameObject FindGameObject(int uniqueId);
        int GetUniqueId(Object target);
        bool CheckLocalView(GameObject target);
        bool IsSameViewOwner(GameObject go1, GameObject go2);
        void TransferOwnershipToMaster(GameObject go);
        void TransferOwnership(GameObject go, Avatar newOwnerAvatar);
        bool IsMasterClient();
        bool IsOwnedByMasterClient(GameObject go);
    }
    
    public class DefaultNetworkAdapter : INetworkAdapter
    {
        private readonly Dictionary<string, object> _customProperties = new Dictionary<string, object>();
        private readonly Dictionary<int, GameObject> _uniqueIdToGameObject = new Dictionary<int, GameObject>();
        private readonly Dictionary<GameObject, GameObject> _parentDict = new Dictionary<GameObject, GameObject>();
        private static readonly HashSet<string> PrefabsWithoutCallback = new HashSet<string>();

        public GameObject Instantiate(string prefabPath, Vector3 position, Quaternion rotation)
        {
            var prefab = Resources.Load(prefabPath) as GameObject;
            var go = Object.Instantiate(prefab, position, rotation);
            var uniqueId = GetUniqueId(go);
            _uniqueIdToGameObject[uniqueId] = go;
            if (!PrefabsWithoutCallback.Contains(prefabPath))
            {
                var list = go.GetComponents<IDealInstantiateCallback>();
                if (list.Length > 0)
                {
                    foreach (IDealInstantiateCallback callbackComponent in list)
                    {
                        callbackComponent.OnInstantiate();
                    }
                }
                else
                {
                    PrefabsWithoutCallback.Add(prefabPath);
                }
            }
            return go;
        }

        public void Destroy(GameObject go)
        {
            Object.Destroy(go);
        }

        public void SetCustomProperty(string key, object value)
        {
            _customProperties[key] = value;
        }
        
        public void SetCardHolderProperty(CardHolder holder, string key, GenericProperty value)
        {
            holder.SetLocalCustomProperty(key, value);
        }
        
        public void SetPlayerCustomProperty(Avatar avatar, string key, object value)
        {
            avatar.SetLocalCustomProperty(key, value);
        }

        public object GetCustomProperty(string key)
        {
            return _customProperties[key];
        }
        
        public GenericProperty GetCardHolderCustomProperty(CardHolder holder, string key)
        {
            return holder.GetLocalCustomProperty(key);
        }
        
        public object GetPlayerCustomProperty(Avatar avatar, string key)
        {
            return avatar.GetLocalCustomProperty(key);
        }

        public void RaiseEvent(EventType eventType, BasePayload data)
        {
            var receivers = data.receiverViewIds;
            var localViewId = DealEngine.Instance.LocalAvatarId;
            // Simulate sending data through network
            var jsonData = JsonConverter.ToJson(data);
            DealLogger.Log(LogCategory.Network, $"[Raise Event] Event type: {eventType}, data: {jsonData}");
            if (receivers == null || receivers.Length == 0) // No receiver specified, broadcast to all
            {
                NetworkEventSystem.ReceiveEvent(eventType, jsonData);
            }
            else
            {
                foreach (var receiver in receivers)
                {
                    if (receiver == localViewId) // Receiver includes self
                    {
                        NetworkEventSystem.ReceiveEvent(eventType, jsonData);
                        return;
                    }
                }
            }
        }

        public void RPC(MonoBehaviour caller, string methodName, RpcTargetType target, object[] parameters)
        {
            caller.GetType().GetMethod(methodName)?.Invoke(caller, parameters);
        }

        public GameObject FindGameObject(int uniqueId)
        {
            _uniqueIdToGameObject.TryGetValue(uniqueId, out var go);
            return go;
        }

        public int GetUniqueId(Object target)
        {
            return target.GetInstanceID();
        }

        public bool CheckLocalView(GameObject target)
        {
            return true;
        }

        public bool IsSameViewOwner(GameObject go1, GameObject go2)
        {
            return true;
        }

        public void TransferOwnershipToMaster(GameObject go)
        {
            if (_parentDict.TryGetValue(go, out var parent))
            {
                _parentDict.Remove(go);
            }
        }

        public void TransferOwnership(GameObject go, Avatar newOwnerAvatar)
        {
            _parentDict[go] = newOwnerAvatar.gameObject;
        }

        public bool IsMasterClient()
        {
            return true;
        }
        
        public bool IsOwnedByMasterClient(GameObject go)
        {
            return true;
        }
    }
}