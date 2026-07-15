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