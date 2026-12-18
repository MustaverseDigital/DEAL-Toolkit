using System;

namespace Mustaverse.DEAL.FSM
{
    public enum DialogType
    {
        Confirm,
        SingleSelect,
        IntSlider,
        SingleDropdown,
        Timed,
    }

    public enum OrderType
    {
        Reverse,
        Specific
    }

    public enum CheckScale
    {
        CurrentBuffer,
        WholeDeck,
    }

    public enum NumberModifyType
    {
        Add,
        Minus,
        Multiply,
        Divide,
        Set,
        /// <summary>
        /// 小數倍率:value 是千分比(1500 = ×1.5)。整數運算、四捨五入(遠離零),
        /// 各平台結果一致,指令紀錄可重放。見 <see cref="NumberModifyMath"/>。
        /// </summary>
        ScalePermille,
    }

    [Flags]
    public enum ComparePatternType
    {
        None = 0,
        PointLarger = 1,
        PointEqual = 2,
        PointSmaller = 4,
    }
}