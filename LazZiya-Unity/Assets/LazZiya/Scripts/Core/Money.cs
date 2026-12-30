namespace LazZiya
{
    /// <summary>Turkish number format without depending on the cultures installed on the device.</summary>
    public static class Money
    {
        public static string Format(int amount)
        {
            string digits = amount.ToString(System.Globalization.CultureInfo.InvariantCulture);
            for (int i = digits.Length - 3; i > (amount < 0 ? 1 : 0); i -= 3) digits = digits.Insert(i, ".");
            return digits;
        }
    }
}
