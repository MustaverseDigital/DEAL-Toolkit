using TMPro;
using UnityEngine;

namespace Mustaverse.DEAL.UI
{
    /// <summary>
    /// Component that reads myRankCategory property from ownerDeck[0] and displays it in a TMP_Text component.
    /// </summary>
    public class RankCategoryDisplay : MonoBehaviour
    {
        [SerializeField] private TMP_Text rankCategoryText;
        [SerializeField] private Avatar targetAvatar; // If null, uses LocalAvatar
        [SerializeField] private string propertyName = "myRankCategory";
        [SerializeField] private string defaultText = "";
        [SerializeField] private float updateInterval = 0.1f; // Update every 0.1 seconds, set to 0 to disable auto-update

        private float lastUpdateTime;

        private void Awake()
        {
            // Auto-find TMP_Text if not assigned
            if (rankCategoryText == null)
            {
                rankCategoryText = GetComponent<TMP_Text>();
            }

            if (rankCategoryText == null)
            {
                DealLogger.LogWarning(LogCategory.UI, $"[RankCategoryDisplay] No TMP_Text component found on {gameObject.name}. Please assign one manually.");
            }
        }

        private void OnEnable()
        {
            // Update immediately when enabled
            UpdateRankCategory();
        }

        private void Update()
        {
            // Auto-update if interval is set
            if (updateInterval > 0 && Time.time - lastUpdateTime >= updateInterval)
            {
                UpdateRankCategory();
                lastUpdateTime = Time.time;
            }
        }

        /// <summary>
        /// Update the rank category display by reading from the deck's custom property
        /// </summary>
        public void UpdateRankCategory()
        {
            if (rankCategoryText == null)
            {
                return;
            }

            // Get target avatar
            Avatar avatar = targetAvatar;
            if (avatar == null && DealEngine.Instance != null)
            {
                avatar = DealEngine.Instance.LocalAvatar;
            }

            if (avatar == null)
            {
                rankCategoryText.text = defaultText;
                return;
            }

            // Get deck from avatar
            if (avatar.deck == null || avatar.deck.Length == 0)
            {
                rankCategoryText.text = defaultText;
                return;
            }

            var deck = avatar.deck[0];
            if (deck == null)
            {
                rankCategoryText.text = defaultText;
                return;
            }

            // Get custom property
            var rankCategoryProperty = deck.GetCustomProperty(propertyName);
            if (rankCategoryProperty == null)
            {
                rankCategoryText.text = defaultText;
                return;
            }

            // Extract string value from GenericProperty
            string rankCategory = null;
            if (rankCategoryProperty.type == GlobalEnum.PropertyType.String)
            {
                rankCategory = rankCategoryProperty.value as string;
            }
            else if (rankCategoryProperty.value != null)
            {
                rankCategory = rankCategoryProperty.value.ToString();
            }

            if (string.IsNullOrEmpty(rankCategory))
            {
                rankCategory = defaultText;
            }

            rankCategoryText.text = rankCategory;
        }

        /// <summary>
        /// Public method to manually set the rank category text (useful for testing or direct updates)
        /// </summary>
        public void SetRankCategory(string rankCategory)
        {
            if (string.IsNullOrEmpty(rankCategory))
            {
                rankCategory = defaultText;
            }

            if (rankCategoryText != null)
            {
                rankCategoryText.text = rankCategory;
            }
        }
    }
}
