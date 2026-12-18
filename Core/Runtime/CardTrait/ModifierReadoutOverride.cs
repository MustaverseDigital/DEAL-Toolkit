using System;
using UnityEngine;

namespace Mustaverse.DEAL.CardTrait
{
    /// <summary>
    /// 修飾特性的「讀數」呈現覆寫:UI 把特性自動摘要成 橫幅 + 兩個槽 時,
    /// 設計者可逐欄改寫。框架只存資料 —— 槽的「種類」是字串,由遊戲層解讀
    /// (例如 Atk / Mult / HP / Buff / None 這類由遊戲自訂的名稱;空 = 自動)。
    /// 文字裡的 {auto} 由遊戲層代入自動摘要的值。
    /// </summary>
    [Serializable]
    public class ModifierReadoutOverride
    {
        [Serializable]
        public class Slot
        {
            [Tooltip("面板種類(遊戲層定義的名稱)。空 = 自動。")]
            public string kind = "";
            [Tooltip("槽內文字。空 = 自動;可用 {auto} 代入自動值。")]
            public LocalizedString text;
            [Tooltip("「有害」標記:空 = 自動(遊戲層規則判定);\"harmful\" = 一律當有害;\"normal\" = 一律不當有害。")]
            public string textColor = "";
            public bool IsEmpty => string.IsNullOrEmpty(kind) && text.IsEmpty && string.IsNullOrEmpty(textColor);
        }

        [Tooltip("橫幅(觸發條件那一列)。空 = 自動;可用 {auto} 代入自動文字。")]
        public LocalizedString banner;
        public Slot left = new Slot();
        public Slot right = new Slot();

        public bool IsEmpty => banner.IsEmpty && (left == null || left.IsEmpty) && (right == null || right.IsEmpty);
    }
}
