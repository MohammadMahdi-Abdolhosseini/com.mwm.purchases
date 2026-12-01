using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Mwm.Purchases
{
    /// <summary>Parses whole store prices into Iranian rials and formats rial or toman amounts.</summary>
    public static class RialPrice
    {
        private const int RialsPerToman = 10;
        private const string Unit = "IRR|rials?|ریال|﷼|tomans?|تومان|تومن";
        private static readonly Regex PricePattern = new(
            @"\A\s*(?:(?<prefix>" + Unit + @")\s*)?(?<amount>[0-9]+(?:[,٬\s][0-9]{3})*)\s*(?<suffix>" + Unit + @")?\s*\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Prices without an explicit unit are interpreted as rials.</summary>
        public static bool TryParse(string displayPrice, out long rials)
        {
            rials = 0;
            if (string.IsNullOrWhiteSpace(displayPrice))
                return false;

            var normalized = new StringBuilder(displayPrice.Length);
            foreach (char character in displayPrice)
            {
                if (character >= '\u06F0' && character <= '\u06F9')
                    normalized.Append((char)('0' + character - '\u06F0'));
                else if (character >= '\u0660' && character <= '\u0669')
                    normalized.Append((char)('0' + character - '\u0660'));
                else if (character != '\u200E' && character != '\u200F' && character != '\u061C')
                    normalized.Append(character);
            }

            Match match = PricePattern.Match(normalized.ToString());
            Group prefix = match.Groups["prefix"];
            Group suffix = match.Groups["suffix"];
            if (!match.Success || (prefix.Success && suffix.Success))
                return false;

            var digits = new StringBuilder();
            foreach (char character in match.Groups["amount"].Value)
                if (character >= '0' && character <= '9')
                    digits.Append(character);

            if (!long.TryParse(digits.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out long amount))
                return false;

            string unit = prefix.Success ? prefix.Value : suffix.Value;
            bool inToman = unit == "تومان" || unit == "تومن" ||
                unit.StartsWith("toman", StringComparison.OrdinalIgnoreCase);
            if (inToman && amount > long.MaxValue / RialsPerToman)
                return false;
            rials = inToman ? amount * RialsPerToman : amount;
            return true;
        }

        public static string FormatRial(long rials, string separator = ",", string currency = " ریال") =>
            Format(rials, separator, currency);

        /// <summary>Displays whole tomans, truncating any remainder in rials.</summary>
        public static string FormatToman(long rials, string separator = ",", string currency = " تومان") =>
            Format(rials / RialsPerToman, separator, currency);

        private static string Format(long amount, string separator, string currency) =>
            amount.ToString("N0", CultureInfo.InvariantCulture).Replace(",", separator ?? "") + currency;
    }
}
