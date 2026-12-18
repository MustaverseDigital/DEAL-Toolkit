using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Mustaverse.DEAL.Dialog;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.UI;
using Mustaverse.DEAL.Utility;
using UnityEngine;
using EventType = Mustaverse.DEAL.EventType;
using Object = UnityEngine.Object;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// A computer player answers a choice with the game's seeded random numbers when the game has a
    /// seed, so two games with the same seed come out the same whatever Unity's own random numbers
    /// are doing. Without a seed it still answers, from Unity's random numbers as before.
    /// </summary>
    public class ComputerPlayerRandomTests
    {
        /// <summary> Local-only network that keeps what the computer player sent. </summary>
        private sealed class SentAnswers : INetworkAdapter
        {
            public readonly List<object> Answers = new();
            public GameObject Instantiate(string prefabId, Vector3 position, Quaternion rotation) => null;
            public void Destroy(GameObject go) { }
            public void SetCustomProperty(string key, object value) { }
            public void SetCardHolderProperty(CardHolder holder, string key, GenericProperty value) { }
            public void SetPlayerCustomProperty(Avatar avatar, string key, object value) { }
            public object GetCustomProperty(string key) => null;
            public GenericProperty GetCardHolderCustomProperty(CardHolder holder, string key) => null;
            public object GetPlayerCustomProperty(Avatar avatar, string key) => null;
            public void RaiseEvent(EventType eventType, BasePayload data) => Answers.Add(data.data);
            public void RPC(MonoBehaviour caller, string methodName, RpcTargetType target, object[] parameters) { }
            public GameObject FindGameObject(int uniqueId) => null;
            public int GetUniqueId(Object target) => 0;
            public bool CheckLocalView(GameObject target) => true;
            public bool IsSameViewOwner(GameObject go1, GameObject go2) => true;
            public void TransferOwnershipToMaster(GameObject go) { }
            public void TransferOwnership(GameObject go, Avatar newOwnerAvatar) { }
            public bool IsMasterClient() => true;
            public bool IsOwnedByMasterClient(GameObject go) => true;
        }

        private const int Options = 5;
        private const int Questions = 40;
        private static readonly FieldInfo EngineInstanceField =
            typeof(DealEngine).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic);

        private readonly List<Object> _spawned = new();
        private INetworkAdapter _previousAdapter;
        private DealEngine _previousEngine;
        private SentAnswers _network;
        private Avatar _computer;
        private PopDialogData _question;

        [SetUp]
        public void SetUp()
        {
            _previousAdapter = NetworkEventSystem.NetworkAdapter;
            _network = new SentAnswers();
            NetworkEventSystem.NetworkAdapter = _network;

            var engine = NewObject("Engine").AddComponent<DealEngine>();
            _previousEngine = (DealEngine)EngineInstanceField.GetValue(null);
            EngineInstanceField.SetValue(null, engine);
            engine.AllPlayerIds = new[] { 0 };

            _computer = NewObject("Computer player").AddComponent<Avatar>();

            var options = new DialogProperty[Options];
            for (var i = 0; i < Options; i++)
            {
                var item = ScriptableObject.CreateInstance<DialogPropertyItemInt>();
                item.value = i;
                _spawned.Add(item);
                options[i] = new DialogProperty { propertyType = GlobalEnum.PropertyType.Int, property = item };
            }
            _question = new PopDialogData
            {
                DialogType = DialogType.SingleSelect,
                CallbackEventKey = "NameSuit",
                DialogProperties = options,
            };
        }

        [TearDown]
        public void TearDown()
        {
            RNGProvider.Reset();
            EngineInstanceField.SetValue(null, _previousEngine);
            foreach (var o in _spawned) if (o) Object.DestroyImmediate(o);
            _spawned.Clear();
            NetworkEventSystem.NetworkAdapter = _previousAdapter ?? new DefaultNetworkAdapter();
        }

        private GameObject NewObject(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            return go;
        }

        private List<int> Ask(int times)
        {
            _network.Answers.Clear();
            for (var i = 0; i < times; i++) _computer.OnNpcProcessDialog(_question);
            return _network.Answers.Select(a => (int)a).ToList();
        }

        [Test]
        public void WithASeed_TheAnswersFollowTheSeed_NotUnitysRandomNumbers()
        {
            RNGProvider.Initialize(2026);
            Random.InitState(1);
            var first = Ask(Questions);

            RNGProvider.Initialize(2026);
            Random.InitState(999);
            var second = Ask(Questions);

            CollectionAssert.AreEqual(first, second, "same seed, different Unity random state: the answers must not change");

            var expected = new SeededRNG(2026);
            CollectionAssert.AreEqual(Enumerable.Range(0, Questions).Select(_ => expected.Range(0, Options)).ToList(), first,
                "each answer is the next number of the game's seeded generator");
            Assert.Greater(first.Distinct().Count(), 1, "a computer player still picks different options");
        }

        [Test]
        public void WithoutASeed_TheAnswersComeFromUnitysRandomNumbers()
        {
            RNGProvider.Reset();
            Random.InitState(77);
            var first = Ask(Questions);
            Random.InitState(77);
            var second = Ask(Questions);

            CollectionAssert.AreEqual(first, second);
            Assert.IsTrue(first.All(a => a >= 0 && a < Options));
        }

        [Test]
        public void Range_UsesTheSeededGeneratorWhenThereIsOne()
        {
            RNGProvider.Initialize(5);
            Random.InitState(3);
            var seeded = Enumerable.Range(0, 20).Select(_ => RNGProvider.Range(0, 7)).ToList();
            var expected = new SeededRNG(5);
            CollectionAssert.AreEqual(Enumerable.Range(0, 20).Select(_ => expected.Range(0, 7)).ToList(), seeded);

            RNGProvider.Reset();
            Random.InitState(3);
            var unity = Enumerable.Range(0, 20).Select(_ => RNGProvider.Range(0, 7)).ToList();
            Random.InitState(3);
            CollectionAssert.AreEqual(Enumerable.Range(0, 20).Select(_ => Random.Range(0, 7)).ToList(), unity);
        }
    }
}
