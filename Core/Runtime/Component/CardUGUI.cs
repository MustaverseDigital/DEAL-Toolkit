using UnityEngine.Events;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Mustaverse.DEAL.UI;

namespace Mustaverse.DEAL
{
    public class CardUGUI : BaseCard, IPointerEnterHandler, IPointerExitHandler, IDragHandler, IBeginDragHandler, IEndDragHandler, IPointerClickHandler, IPointerUpHandler, IPointerDownHandler
    {
        [SerializeField] private Image cardSprite;

        [Header("Selection")]
        public bool selected;
        public float selectionOffset = 50;

        [Header("Suit Selection Mode")]
        [SerializeField] private Image highlightImage; // 高亮效果圖片
        [SerializeField] private Color highlightColor = Color.yellow; // 高亮顏色
        private Color originalColor; // 原始顏色

        [Header("Events")]
        [HideInInspector] public UnityEvent<CardUGUI> PointerEnterEvent = new UnityEvent<CardUGUI>();
        [HideInInspector] public UnityEvent<CardUGUI> PointerExitEvent = new UnityEvent<CardUGUI>();
        [HideInInspector] public UnityEvent<CardUGUI, bool> PointerUpEvent = new UnityEvent<CardUGUI, bool>();
        [HideInInspector] public UnityEvent<CardUGUI> PointerDownEvent = new UnityEvent<CardUGUI>();
        [HideInInspector] public UnityEvent<CardUGUI> BeginDragEvent = new UnityEvent<CardUGUI>();
        [HideInInspector] public UnityEvent<CardUGUI> EndDragEvent = new UnityEvent<CardUGUI>();
        [HideInInspector] public UnityEvent<CardUGUI, bool> SelectEvent = new UnityEvent<CardUGUI, bool>();

        private void Start()
        {
            originalColor = cardSprite != null ? cardSprite.color : Color.white;
            StartCoroutine(SubscribeToViewManagerEvents());
        }

        private System.Collections.IEnumerator SubscribeToViewManagerEvents()
        {
            // 等待 ViewManager 初始化完成
            while (ViewManager.Instance == null)
            {
                yield return null;
            }

            ViewManager.Instance.OnCardHighlight += ShowSuitSelectionHighlight;
        }

        private void OnDestroy()
        {
            if (ViewManager.Instance != null)
                ViewManager.Instance.OnCardHighlight -= ShowSuitSelectionHighlight;
        }
        public override void initCard()
        {
            if (CardSO == null || cardSprite == null)
                return;
                
            var sp = Sprite.Create((Texture2D)CardSO.PortraitF, new Rect(0.0f, 0.0f, CardSO.PortraitF.width, CardSO.PortraitF.height), new Vector2(0.5f, 0.5f), 100.0f);
            cardSprite.sprite = sp;
            ResetCardData();
        }

        public override void FollowPointer(Vector3 pointerPosition, int slot = 0)
        {
            transform.position = new Vector3(pointerPosition.x + slot * 10, pointerPosition.y - slot * 10, slot);
            transform.rotation = Quaternion.identity * Quaternion.Euler(0, 0, slot * 5);
        }

        public int ParentIndex()
        {
            if (IsDragging)
            {
                // 在拖曳時，根據位置計算索引
                Transform parent = transform.parent;
                if (parent != null)
                {
                    int count = parent.childCount;
                    int index = 0;
                    for (int i = 0; i < count; i++)
                    {
                        Transform child = parent.GetChild(i);
                        if (child == transform) continue;
                        if (transform.position.x > child.position.x)
                        {
                            index++;
                        }
                    }
                    return index;
                }
            }
            return transform.parent.GetSiblingIndex();
        }

        public void Deselect()
        {
            if (selected)
            {
                selected = false;
                if (selected)
                    transform.localPosition += transform.up * selectionOffset;
                else
                    transform.localPosition = Vector3.zero;
            }
        }

        protected override void OnBeginSelectMethod()
        {
            base.OnBeginSelectMethod();
        }
        

        public void OnPointerEnter(PointerEventData eventData)
        {
            OnHoverEnter();
            PointerEnterEvent?.Invoke(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            OnHoverExit();
            PointerExitEvent?.Invoke(this);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            OnBeginSelect();
            BeginDragEvent?.Invoke(this);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsDragging)
            {
                return;
            }
            FollowPointer(eventData.position);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            OnEndSelect();
            EndDragEvent?.Invoke(this);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            var pokerTable = DealEngine.Instance.Table as PokerTable;
            if (pokerTable != null)
            {
                // 檢查是否處於任何選擇模式
                if (pokerTable.IsInSuitSelectionMode || 
                    pokerTable.IsInAddNumberSelectionMode || 
                    pokerTable.IsInMinusNumberSelectionMode)
                {
                    pokerTable.OnCardSelected(this);
                    return;
                }
            }

            // 原有的點擊邏輯
            OnSelect();
            SelectEvent?.Invoke(this, selected);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            PointerUpEvent?.Invoke(this, selected);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            PointerDownEvent?.Invoke(this);
        }

        /// <summary>
        /// 顯示花色選擇模式的高亮效果
        /// </summary>
        /// <param name="show">是否顯示高亮</param>
        public void ShowSuitSelectionHighlight(bool show)
        {
            DealLogger.Log(LogCategory.UI, $"CardUGUI: ShowSuitSelectionHighlight called, show: {show}, cardSprite: {cardSprite != null}, highlightImage: {highlightImage != null}");
            
            if (show)
            {
                // 使用高亮圖片或改變卡牌顏色
                if (highlightImage != null)
                {
                    highlightImage.gameObject.SetActive(true);
                    highlightImage.color = highlightColor;
                    DealLogger.Log(LogCategory.UI, $"CardUGUI: Using highlightImage for highlight");
                }
                else if (cardSprite != null)
                {
                    cardSprite.color = highlightColor;
                    DealLogger.Log(LogCategory.UI, $"CardUGUI: Using cardSprite color for highlight");
                }
            }
            else
            {
                // 恢復原始外觀
                if (highlightImage != null)
                {
                    highlightImage.gameObject.SetActive(false);
                    DealLogger.Log(LogCategory.UI, $"CardUGUI: Disabled highlightImage");
                }
                if (cardSprite != null && originalColor != default(Color))
                {
                    cardSprite.color = originalColor;
                    DealLogger.Log(LogCategory.UI, $"CardUGUI: Restored cardSprite color");
                }
            }
        }

        /// <summary>
        /// 重寫清除高亮效果方法
        /// </summary>
        protected override void ClearHighlightEffect()
        {
            // 清除花色選擇模式的高亮效果
            ShowSuitSelectionHighlight(false);
        }
    }
}
