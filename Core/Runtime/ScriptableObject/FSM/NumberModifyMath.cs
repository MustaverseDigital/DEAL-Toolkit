namespace Mustaverse.DEAL.FSM
{
    /// <summary>
    /// <see cref="NumberModifyType"/> 的唯一算式。CommandProcessor、預覽與效果的浮字都用它,
    /// 結算、預覽、重放才不會各算各的。
    /// </summary>
    public static class NumberModifyMath
    {
        public const int PermilleOne = 1000;

        public static int Apply(int current, NumberModifyType op, int value)
        {
            switch (op)
            {
                case NumberModifyType.Add: return current + value;
                case NumberModifyType.Minus: return current - value;
                case NumberModifyType.Multiply: return current * value;
                case NumberModifyType.Divide: return value != 0 ? current / value : current;
                case NumberModifyType.Set: return value;
                case NumberModifyType.ScalePermille: return ScalePermille(current, value);
                default: return current;
            }
        }

        /// <summary>current × permille / 1000,四捨五入(遠離零)。只用整數,不碰浮點。</summary>
        public static int ScalePermille(int current, int permille)
        {
            long product = (long)current * permille;
            long rounded = product >= 0 ? (product + PermilleOne / 2) / PermilleOne
                                        : (product - PermilleOne / 2) / PermilleOne;
            if (rounded > int.MaxValue) return int.MaxValue;
            if (rounded < int.MinValue) return int.MinValue;
            return (int)rounded;
        }

        /// <summary>1500 → "1.5"、1100 → "1.1"、2000 → "2"(給 ×N 的顯示用)。</summary>
        public static string FormatPermille(int permille)
        {
            int whole = permille / PermilleOne;
            int frac = System.Math.Abs(permille % PermilleOne);
            if (frac == 0) return whole.ToString();
            string f = frac.ToString("000").TrimEnd('0');
            return (permille < 0 && whole == 0 ? "-" : "") + whole + "." + f;
        }
    }
}
