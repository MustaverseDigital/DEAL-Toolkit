using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Mustaverse.DEAL
{
    public class CardDropZoneUGUI : CardDropZone, IDropHandler, IPointerExitHandler
    {
        // private void OnMouseUp()
        // {
        //     Debug.Log("OnMouseUp");
        //     if (BindDeck != null && BaseCard.CurrentDraggedCard != null)
        //     {
        //         DropInZone(BaseCard.CurrentDraggedCard);
        //     }
        // }
        //
        // private void OnMouseExit()
        // {
        //     Debug.Log("OnMouseExit");
        //     if (BindDeck != null && BaseCard.CurrentDraggedCard != null)
        //     {
        //         DragExitZone(BaseCard.CurrentDraggedCard);
        //     }
        // }

        public void OnDrop(PointerEventData eventData)
        {
            DealLogger.Log(LogCategory.Input, $"OnDrop {this.gameObject.name}");
            if (BindDeck != null)
            {
                var card = eventData.pointerDrag.GetComponent<CardUGUI>();
                DropInZone(card);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (eventData.dragging)
            {
                var draggedCard = eventData.pointerDrag.GetComponent<CardUGUI>();
                DragExitZone(draggedCard);
            }
        }
    }
}