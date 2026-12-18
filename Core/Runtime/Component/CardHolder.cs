using System;
using Mustaverse.DEAL.Poker;
using System.Collections.Generic;
using System.Linq;
using Mustaverse.DEAL.Combatant;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// Base class of all card holders.
    ///
    /// LEGACY (remove after v2 FSM verified stable): CardHolder implements
    /// <see cref="ICombatant"/> as a zero-op shim so legacy FSM v1 paths
    /// (which store boss HP on <c>SystemDeckArray[0].CustomProperty["Health"]</c>)
    /// keep working through the new interface. The shim reads/writes the same
    /// <c>Health</c> / <c>MaxHealth</c> CustomProperty bag and forwards events.
    ///
    /// CLEANUP PLAN once v2 FSM is the only path:
    ///   1. Remove the <c>: ICombatant</c> declaration on CardHolder
    ///   2. Delete the "ICombatant shim" region below
    ///   3. Delete the Health/MaxHealth branch in <see cref="OnLocalCustomPropertyChanged"/>
    ///   4. Search for <c>SystemDeck[0].Health</c> / <c>SetCustomProperty("Health"</c> usages and migrate to CombatantEntity
    ///   5. Restore CardHolder to pure card storage semantics
    /// </summary>
    public abstract class CardHolder : MonoBehaviour, ICombatant
    {
        public int Index;
        public ActionActor Actor;
        public Avatar avatar;
        public abstract int GetHolderId();
        public abstract int GetSize();
        public readonly List<BaseCard> CardPickBuffer = new List<BaseCard>();
        public CardChoice CardPickChoice;
        public Avatar CardPickExecutor;
        /// <summary>
        /// Pick cards from this holder based on given rules
        /// </summary>
        /// <param name="choice"></param>
        /// <returns>An array of cards picked</returns>
        public abstract BaseCard[] PickCards(CardChoice choice);
        protected int colume = 6;
        public readonly Dictionary<string, GenericProperty> CustomProperties = new Dictionary<string, GenericProperty>();

        /// <summary>
        /// Raised after a stored value of this holder was set on this device: the value's name and its new content.
        /// A label that shows a value (chips, a pot) listens here instead of looking every frame.
        /// </summary>
        public event Action<string, GenericProperty> CustomPropertyChanged;

        /// <summary>
        /// Transfer a single card to another holder
        /// </summary>
        /// <param name="c"> The card to transfer </param>
        /// <param name="newOwner"> The new owner of the card </param>
        public virtual void TransferCard(BaseCard c, CardHolder newOwner)
        {
            if (newOwner == null)
            {
                DealLogger.LogWarning(LogCategory.Card, "Invalid target holder");
                return;
            }

            ClearOwnership(c);
            newOwner.ClaimOwnership(c);
        }

        /// <summary>
        /// Transfer a group of cards to another holder
        /// </summary>
        /// <param name="cards"> The cards to transfer </param>
        /// <param name="newOwner"> The new owner of the cards </param>
        public virtual void TransferCards(IEnumerable<BaseCard> cards, CardHolder newOwner)
        {
            if (newOwner == null)
            {
                DealLogger.LogWarning(LogCategory.Card, "Invalid target holder");
                return;
            }

            var baseCards = cards as BaseCard[] ?? cards.ToArray();
            foreach (var c in baseCards)
            {
                ClearOwnership(c);
                newOwner.ClaimOwnership(c);
            }
        }

        /// <summary>
        /// Callback to be invoked whenever this holder's cards have changed and need to be refreshed
        /// </summary>
        public virtual void OnRefreshData(bool force=false) { }

        /// <summary>
        /// Release ownership of a card, will first trigger special move if any exists
        /// </summary>
        /// <param name="c"> The card to release </param>
        public virtual void ClearOwnership(BaseCard c)
        {
            var releasePayload = new ActionPayload()
            {
                eventKey = "Card",
                dataType = GlobalEnum.PropertyType.Void,
                receiverViewIds = DealEngine.Instance.AllPlayerIds,
                actionTargetId = NetworkEventSystem.GetUniqueId(c),
                actionName = "ReleaseOwnership",
            };
            NetworkEventSystem.BroadcastEvent(EventType.ACTION_EVENT, releasePayload);
        }

        /// <summary>
        /// Claim ownership of a card
        /// </summary>
        /// <param name="c"> The card to claim </param>
        public virtual void ClaimOwnership(BaseCard c)
        {
            var tryLockPayload = new ActionPayload()
            {
                eventKey = "Card",
                receiverViewIds = DealEngine.Instance.AllPlayerIds,
                actionTargetId = NetworkEventSystem.GetUniqueId(c),
                actionName = "TryLockOwnership",
                dataType = GlobalEnum.PropertyType.ActorArgs,
                data = new ActorArgs()
                {
                    actor = Actor,
                    actorParams = GetHolderId(),
                    secondParams = Index,
                },
            };
            NetworkEventSystem.BroadcastEvent(EventType.ACTION_EVENT, tryLockPayload);
            
            int[] syncCardReceivers;
            if (Actor == ActionActor.SystemDeck || Actor == ActionActor.SystemTile)
            {
                syncCardReceivers = DealEngine.Instance.AllPlayerIds;
            }
            else
            {
                syncCardReceivers = new []{avatar.PlayerId};
            }
            var syncCardDataPayload = new ActionPayload()
            {
                eventKey = "Card",
                receiverViewIds = syncCardReceivers,
                actionTargetId = NetworkEventSystem.GetUniqueId(c),
                actionName = "SyncCardData",
                dataType = GlobalEnum.PropertyType.CardSO,
                data = new CardSOJsonData()
                {
                    Suit = c.CardSO.Suit().ToString(),
                    Number = c.CardSO.Number(),
                    CardSOUniqueId = NetworkEventSystem.GetUniqueId(c.CardSO),
                    IsSpecialCard = c.CardSO.IsSpecialCard,
                    SpecialCardData = c.CardSO.SpecialCardData,
                    SourceUniqueId = NetworkEventSystem.GetUniqueId(c.InitialOwner)
                }
            };
            NetworkEventSystem.BroadcastEvent(EventType.ACTION_EVENT, syncCardDataPayload);

            // If the local player is NOT an authorized receiver, hide the card data
            // by replacing it with HiddenCardSO instead of nulling it (which was previously broken).
            // An empty receiver list means no per-player visibility filtering is in effect
            // (offline/single-client play never populates AllPlayerIds) — never hide from ourselves then.
            // A seat this device plays itself — a computer player it hosts, or another person sharing the
            // device — keeps its data here too: without it this device could not judge that seat's cards.
            // What the screen may show of such a hand is a separate question, see ShowsFaceOnThisScreen.
            if (syncCardReceivers != null && syncCardReceivers.Length > 0 && !syncCardReceivers.Contains(DealEngine.Instance.LocalAvatarId)
                && !IsPlayedOnThisDevice)
            {
                c.HideCardData();
            }
        }

        /// <summary> True when this pile belongs to a seat that this device plays (its own, or one it hosts). </summary>
        public bool IsPlayedOnThisDevice => avatar != null && avatar.IsMine;

        /// <summary>
        /// Whether this screen draws the cards of this pile face up. Table piles always; a seat's hand
        /// according to the game's <see cref="GlobalInfoSO.LocalHands"/> setting.
        /// </summary>
        public virtual bool ShowsFaceOnThisScreen
        {
            get
            {
                if (avatar == null) return true;
                var engine = DealEngine.Instance;
                if (engine == null || engine.GlobalInfoSO == null) return true;
                switch (engine.GlobalInfoSO.LocalHands)
                {
                    case LocalHandVisibility.Open:
                        return true;
                    case LocalHandVisibility.CurrentPlayerOnly:
                        return engine.StateMachineComponent != null && engine.StateMachineComponent.CurrentAvatar == avatar;
                    default:
                        return avatar == engine.LocalAvatar;
                }
            }
        }

        /// <summary>
        /// Triggered when a card is claimed by this holder
        /// </summary>
        /// <param name="c"> The card claimed </param>
        public virtual void OnCardClaimed(BaseCard c) { }
        /// <summary>
        /// Triggered when a card is cleared from this holder
        /// </summary>
        /// <param name="c"> The card cleared </param>
        public virtual void OnCardCleared(BaseCard c) { }

        /// <summary>
        /// Set custom properties for this holder
        /// </summary>
        /// <param name="key"> The key of the property </param>
        /// <param name="value"> The value of the property </param>
        public void SetCustomProperties(string key, int value)
        {
            var genericProperty = new GenericProperty()
            {
                type = GlobalEnum.PropertyType.Int,
                value = value
            };
            SetLocalCustomProperty(key, genericProperty);
        }

        public void SetCustomProperty(string key, GenericProperty value)
        {
            NetworkEventSystem.SetCardHolderProperty(this, key, value);
        }
        
        public void SetLocalCustomProperty(string key, GenericProperty value)
        {
            if (!CustomProperties.ContainsKey(key))
            {
                CustomProperties.Add(key, value);
            }
            CustomProperties[key] = value;
            OnLocalCustomPropertyChanged(key, value);
            CustomPropertyChanged?.Invoke(key, value);
        }
        
        protected virtual void OnLocalCustomPropertyChanged(string key, GenericProperty value)
        {
            DealLogger.Log(LogCategory.Card, $"Set {this.gameObject.name} custom property {key} to {value.value}");

            // ICombatant shim: forward Health / MaxHealth CustomProperty writes as
            // ICombatant events so legacy v1 boss HP paths still notify subscribers
            // that subscribed via the new interface.
            if (value == null) return;
            switch (key)
            {
                case CombatantPropertyKeys.Health:
                case CombatantPropertyKeys.MaxHealth:
                {
                    int hp = ((ICombatant)this).CurrentHP;
                    int max = ((ICombatant)this).MaxHP;
                    _onHPChanged?.Invoke(hp, max);
                    if (hp <= 0 && key == CombatantPropertyKeys.Health)
                        _onDeath?.Invoke();
                    break;
                }
            }
        }

        // -------- LEGACY: ICombatant shim (delete after v2 FSM verified) --------
        // This entire region exists only to keep legacy single-boss FSM v1
        // working during the entity-component migration. Delete once every
        // stage uses GemBattle_FSMSO_v2 and CombatantEntity owns authoritative HP.

        private event Action<int, int> _onHPChanged;
        private event Action _onDeath;

        event Action<int, int> ICombatant.OnHPChanged
        {
            add => _onHPChanged += value;
            remove => _onHPChanged -= value;
        }

        event Action ICombatant.OnDeath
        {
            add => _onDeath += value;
            remove => _onDeath -= value;
        }

        string ICombatant.RuntimeId => name;

        int ICombatant.CurrentHP
        {
            get
            {
                var prop = GetLocalPropertySilent(CombatantPropertyKeys.Health);
                return prop != null && prop.type == GlobalEnum.PropertyType.Int ? prop.ToInt() : 0;
            }
        }

        int ICombatant.MaxHP
        {
            get
            {
                var prop = GetLocalPropertySilent(CombatantPropertyKeys.MaxHealth);
                return prop != null && prop.type == GlobalEnum.PropertyType.Int ? prop.ToInt() : 0;
            }
        }

        bool ICombatant.IsDead => ((ICombatant)this).CurrentHP <= 0;

        void ICombatant.TakeDamage(int amount)
        {
            if (amount <= 0) return;
            var self = (ICombatant)this;
            if (self.IsDead) return;
            int next = Mathf.Max(0, self.CurrentHP - amount);
            WriteHealth(next);
        }

        void ICombatant.Heal(int amount)
        {
            if (amount <= 0) return;
            var self = (ICombatant)this;
            if (self.IsDead) return;
            int next = Mathf.Min(self.MaxHP, self.CurrentHP + amount);
            WriteHealth(next);
        }

        private void WriteHealth(int value)
        {
            SetCustomProperty(CombatantPropertyKeys.Health, new GenericProperty
            {
                type = GlobalEnum.PropertyType.Int,
                value = value
            });
        }

        private GenericProperty GetLocalPropertySilent(string key)
        {
            return CustomProperties.TryGetValue(key, out var prop) ? prop : null;
        }

        public GenericProperty GetCustomProperty(string key)
        {
            return NetworkEventSystem.GetCardHolderCustomProperty(this, key);
        }
        
        public GenericProperty GetLocalCustomProperty(string key)
        {
            if (CustomProperties.ContainsKey(key))
            {
                return CustomProperties[key];
            }
            else
            {
                DealLogger.LogWarning(LogCategory.Card, $"Key {key} not found in custom properties");
                return null;
            }
        }

        public virtual bool OnCardSelected(BaseCard baseCard)
        {
            return false;
        }

        public abstract void RegisterCardSelection(Avatar executor, CardChoice cardChoice);
        
        public abstract void UnregisterCardSelection(Avatar executor);
        
        public bool VerifyCardSelection(BaseCard baseCard)
        {
            if (CardPickBuffer.Contains(baseCard))
            {
                return true;
            }
            return CardPickBuffer.Count < CardPickChoice.count;
        }
        
        public virtual void CheckSelection()
        {
            if (CardPickBuffer.Count == CardPickChoice.count)
            {
                CompleteCardSelection();
            }
        }
        
        public virtual void CompleteCardSelection()
        {
            if (CardPickExecutor == null) return;
            var payload = new ActionPayload()
            {
                eventKey = "Selection",
                receiverViewIds = DealEngine.Instance.AllPlayerIds,
                senderViewId = CardPickExecutor.ViewId,
            };
            CardPickExecutor = null;
            NetworkEventSystem.BroadcastEvent(EventType.ACTION_EVENT, payload);
        }
    }
}