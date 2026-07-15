using UnityEngine;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// Singleton placeholder CardSO used for cards that should be hidden from a player.
    /// When a card is dealt to an opponent, their client receives HiddenCardSO instead of real data.
    /// The visual layer should show a card-back when CardSO is HiddenCardSO.
    /// </summary>
    [CreateAssetMenu(fileName = "HiddenCardSO", menuName = "DEAL/Data/Hidden Card")]
    public class HiddenCardSO : CardSO
    {
        private static HiddenCardSO _instance;

        /// <summary>
        /// Runtime singleton instance. Created automatically if no asset exists.
        /// Prefer assigning an asset via GlobalInfoSO for customization.
        /// </summary>
        public static HiddenCardSO Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = Resources.Load<HiddenCardSO>("HiddenCardSO");
                    if (_instance == null)
                    {
                        _instance = CreateInstance<HiddenCardSO>();
                        _instance.name = "HiddenCard";
                        _instance.hideFlags = HideFlags.DontSave;
                    }
                }
                return _instance;
            }
        }

        /// <summary>
        /// Check if a CardSO is the hidden placeholder.
        /// </summary>
        public static bool IsHidden(CardSO cardSO)
        {
            return cardSO == null || cardSO is HiddenCardSO;
        }
    }
}
