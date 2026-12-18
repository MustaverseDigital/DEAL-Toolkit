using UnityEngine;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// A pile that sets the size of the cards lying in it and lets an arriving card glide into place:
    /// a card takes the scale of its pile, so the other players' hands can be drawn smaller than yours.
    /// </summary>
    public class TablePile : BaseDeck
    {
        public override void OnCardClaimed(BaseCard c)
        {
            // Still at the place it came from: the layout has not moved it yet.
            var from = c.transform.position;
            base.OnCardClaimed(c);
            c.transform.localScale = Vector3.one;
            c.transform.localRotation = Quaternion.identity;

            if (!c.TryGetComponent<CardGlide>(out var glide)) glide = c.gameObject.AddComponent<CardGlide>();
            glide.StartFrom(from);
        }
    }
}
