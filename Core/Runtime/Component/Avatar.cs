using System.Collections.Generic;
using Mustaverse.DEAL.Poker;
using System.Linq;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Helper;
using Mustaverse.DEAL.UI;
using Mustaverse.DEAL.Utility;
using UnityEngine;
using TMPro;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// Avatar class for player representation in the game
    /// </summary>
    public class Avatar : MonoBehaviour, IDealInstantiateCallback
    {
        public int PlayerId;
        public int SeatId = -1;
        public TMP_Text NameText;
        public bool is_Ready = false;
        public bool IsEliminated = false;
        public GlobalEnum.AvatarType AvatarType;
        public BaseDeck[] deck;
        private readonly Dictionary<string, object> _customProperties = new Dictionary<string, object>();

        private static int _counter = -1;
        private static readonly string[] Names = new [] {"Alice", "Bob", "Carol", "Dave", "Eve", "Frank", "Grace", "Heidi", "Ivan", "Judy", "Mallory", "Oscar", "Peggy", "Sybil", "Trent", "Walter"};

        // for debug
        public void SetSeat(int i)
        {
            SeatId = i;
            is_Ready = i != -1;
        }

        public void SetReady()
        {
            is_Ready = true;
        }

        public void Eliminate()
        {
            IsEliminated = true;
        }

        public void OnInstantiate()
        {
            DealEngine.Instance.AvatarJoin(this);
            PlayerId = NetworkEventSystem.GetUniqueId(this);
        }
        
        public void SetCustomProperty(string key, object value)
        {
            NetworkEventSystem.SetPlayerCustomProperty(this, key, value);
        }
        
        public void SetLocalCustomProperty(string key, object value)
        {
            if (_customProperties.ContainsKey(key))
            {
                _customProperties[key] = value;
            }
            else
            {
                _customProperties.Add(key, value);
            }
        }
        
        public object GetCustomProperty(string key)
        {
            return NetworkEventSystem.GetPlayerCustomProperty(this, key);
        }
        
        public object GetLocalCustomProperty(string key)
        {
            return _customProperties.GetValueOrDefault(key);
        }

        public void RandomName()
        {
            if (NameText == null)
            {
                return;
            }
            if (_counter == -1)
            {
                _counter = Random.Range(0, Names.Length);
            }
            else
            {
                _counter = (_counter + 1) % Names.Length;
            }
            NameText.text = Names[_counter];
        }

        public bool IsMine => NetworkEventSystem.CheckLocalView(this);
        public int ViewId => NetworkEventSystem.GetUniqueId(this);
        public bool IsAI => AvatarType is GlobalEnum.AvatarType.Npc or GlobalEnum.AvatarType.OtherNpc;

        public void OnNpcProcessDialog(PopDialogData data)
        {
            switch (data.DialogType)
            {
                case DialogType.Confirm:
                    OnDialogVoid(data);
                    break;
                case DialogType.SingleSelect:
                    // The game's seeded numbers when there are any, so the same seed plays the same game.
                    var choice = RNGProvider.Range(0, data.DialogProperties.Length);
                    OnDialogSingleProperty(data, data.DialogProperties[choice]);
                    break;
                case DialogType.IntSlider:
                case DialogType.SingleDropdown:
                default:
                    break;
            }
        }

        public void OnDialogVoid(PopDialogData data)
        {
            var payload = new ActionPayload()
            {
                eventKey = data.CallbackEventKey,
                receiverViewIds = DealEngine.Instance.AllPlayerIds,
                senderViewId = ViewId,
                dataType = GlobalEnum.PropertyType.Void,
                actionTargetId = data.CallbackActionTargetId,
                actionName = data.CallbackActionName,
            };
            NetworkEventSystem.BroadcastEvent(EventType.ACTION_EVENT, payload);
        }

        public void OnDialogSingleProperty(PopDialogData data, DialogProperty dialogProperty)
        {
            var payload = new ActionPayload()
            {
                eventKey = data.CallbackEventKey,
                receiverViewIds = DealEngine.Instance.AllPlayerIds,
                senderViewId = ViewId,
                dataType = dialogProperty.propertyType,
                actionTargetId = data.CallbackActionTargetId,
                actionName = data.CallbackActionName,
                data = dialogProperty.property.BaseValue,
            };
            NetworkEventSystem.BroadcastEvent(EventType.ACTION_EVENT, payload);
        }

        public IEnumerable<BaseCard>[] GenerateAutoPickCombinations(List<BaseCard> cardPool, CardChoice cardChoice)
        {
            // TODO: Make it changeable
            if (cardPool.Count <= 0)
            {
                DealLogger.LogError(LogCategory.Avatar, $"Deck max amount in deck {gameObject.name} is 0");
                return null;
            }
            return BattleWeightDesc(cardPool, cardChoice.count).ToArray();
            return GetWeightDescCombinations(cardPool, cardChoice.count).ToArray();
        }
        
        public static IEnumerable<IEnumerable<BaseCard>> BattleWeightDesc(List<BaseCard> cards, int count)
        {
            // order cards by suit and number, with A being the highest and 2 being the lowest
            var orderedCards = cards.OrderBy(card => card.CardSO.Suit())
                .ThenByDescending(card => (card.CardSO.Number() - 2) % 13)
                .ToList();
            var groupNum = cards.Count / count;
            // create group as array of lists
            var group = new List<BaseCard>[groupNum];
            // for each card, find the group with the smallest sum of weight and add the card to the group
            foreach (var card in orderedCards)
            {
                var minSum = int.MaxValue;
                var minIndex = 0;
                for (var i = 0; i < groupNum; i++)
                {
                    var sum = group[i]?.Sum(c => (c.CardSO.Number() - 2) % 13) ?? 0;
                    if (sum < minSum && (group[i]?.Count ?? 0) < count)
                    {
                        minSum = sum;
                        minIndex = i;
                    }
                }
                if (group[minIndex] == null)
                {
                    group[minIndex] = new List<BaseCard>();
                }
                group[minIndex].Add(card);
            }
            // randomize the order of the cards in each group
            foreach (var g in group)
            {
                RNGProvider.Shuffle(g);
            }
            // return the groups
            return group;
        }
        
        /// <summary>
        /// Helper method to generate all possible combinations of cards in the deck with weight for AI players to make decisions
        /// </summary>
        /// <param name="cards"></param>
        /// <param name="count"></param>
        /// <returns></returns>
        public static IEnumerable<IEnumerable<BaseCard>> GetWeightDescCombinations(List<BaseCard> cards, int count)
        {
            if (count == 1)
                return cards.Select(card => new[] { card })
                    .OrderByDescending(arg => int.Parse(arg[0].CardSO.SpecialCardDict["AI_Weight"]));
            return cards.SelectMany((card, index) =>
                    GetWeightDescCombinations(cards.Skip(index + 1).ToList(), count - 1)
                        .Select(combination => new[] { card }.Concat(combination)))
                .Where(combination => combination.Count() == count)
                .OrderByDescending(arg => arg.Sum(card => int.Parse(card.CardSO.SpecialCardDict["AI_Weight"])));
        }
    }
}
