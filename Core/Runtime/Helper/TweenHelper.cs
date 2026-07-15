using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// TweenHelper is a singleton class that provides a set of helper functions for tweening. will use facade pattern to hide the implementation of DOTween in the future.
    /// </summary>
    public class TweenHelper : MonoBehaviour
    {
        private static TweenHelper _instance = null;
        public static TweenHelper Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<TweenHelper>();
                    if (_instance == null)
                    {
                        var _cache = new GameObject("TweenHelper");
                        _instance = _cache.AddComponent<TweenHelper>();
                    }
                }

                return _instance;
            }
        }

        private int _runningCount = 0;

        public bool CheckRunning()
        {
            return _runningCount > 0;
        }

        /// <summary>
        /// Moves a card to a specified card holder.
        /// </summary>
        /// <param name="c">The card to be moved.</param>
        /// <param name="h">The card holder to move the card to.</param>
        /// <param name="onComplete">An optional callback to be invoked when the sequence completes.</param>
        /// <returns>The created sequence.</returns>
        public virtual void CardToHolder(BaseCard c, CardHolder h, Action onComplete = null)
        {
            StartCoroutine(MoveCardToHolder(c, h, onComplete));
        }

        /// <summary>
        /// Moves a group of cards to a specified card holder.
        /// </summary>
        /// <param name="cds">The cards to be moved.</param>
        /// <param name="h">The card holder to move the cards to.</param>
        /// <param name="onComplete">An optional callback to be invoked everytime a card has been moved.</param>
        /// <param name="onCompleteAll">An optional callback to be invoked when all cards have been moved.</param>
        public virtual void CardsToHolder(IEnumerable<BaseCard> cds, CardHolder h, Action<BaseCard> onComplete = null, Action onCompleteAll = null)
        {
            // Move each card in the group to the holder using coroutine
            StartCoroutine(MoveCardsToHolder(cds, h, onComplete, onCompleteAll));
        }

        private IEnumerator MoveCardToHolder(BaseCard c, CardHolder h, Action onComplete = null)
        {
            _runningCount++;
            // Lerp the card to the holder
            c.IsMoving = true;
            var t = 0f;
            var startPos = c.transform.position;
            var startRot = c.transform.rotation;
            var endPos = h.transform.position;
            var endRot = h.transform.rotation;
            while (t < 1)
            {
                t += Time.deltaTime;
                c.transform.SetPositionAndRotation(Vector3.Lerp(startPos, endPos, t), Quaternion.Lerp(startRot, endRot, t));
                // Debug.Log($"Card {c.CardSO.Number}{c.CardSO.Suit} moving from {startPos} to {endPos}. Dest = {h.name}, t = {t}");
                yield return null;
            }
            c.transform.position = endPos;
            c.transform.rotation = endRot;
            // Debug.Log($"Card {c.name} moved to {h.name}");
            c.IsMoving = false;
            onComplete?.Invoke();
            _runningCount--;
            yield return null;
        }

        private IEnumerator MoveCardsToHolder(IEnumerable<BaseCard> cds, CardHolder h, Action<BaseCard> onComplete = null, Action onCompleteAll = null)
        {
            _runningCount++;
            foreach (var c in cds)
            {
                CardToHolder(c, h, () =>
                {
                    onComplete?.Invoke(c);
                });
                yield return new WaitForSeconds(0.1f);
            }
            // Debug.Log("OnCompleteAll");
            onCompleteAll?.Invoke();
            _runningCount--;
            yield return null;
        }

        /// <summary>
        /// Moves a chip to a specified chip holder.
        /// </summary>
        /// <param name="c">The chip to move.</param>
        /// <param name="h">The chip holder to move the chip to.</param>
        /// <param name="onComplete">An optional callback to invoke when the movement is complete.</param>
        public virtual void BufferChipToHolder(Chip c, ChipHolder h, Action onComplete = null)
        {
            // Implement the tweening logic here
        }

        /// <summary>
        /// Moves a card to a specified deck slot.
        /// </summary>
        /// <param name="c">The card to move.</param>
        /// <param name="col">The column index of the deck slot.</param>
        /// <param name="row">The row index of the deck slot.</param>
        public virtual void DeckSlotMove(BaseCard c, int col, int row)
        {
            // Implement the tweening logic here
        }

        /// <summary>
        /// Reveal the specified card by flipping it.
        /// </summary>
        /// <param name="c">The card to show.</param>
        public virtual void ShowCard(BaseCard c)
        {
            // Implement the tweening logic here
        }
    }
}
