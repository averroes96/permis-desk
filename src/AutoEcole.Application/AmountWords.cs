using System;
using System.Collections.Generic;
using System.Globalization;

namespace AutoEcole.Application
{
    /// <summary>
    /// Writes a dinar amount in words for receipts ("Arrêté à la somme de …", "المبلغ بالحروف …").
    /// Amounts are centimes, as everywhere in the ledger. Up to 999 999 999 dinars.
    /// </summary>
    public static class AmountWords
    {
        private static readonly string[] FrenchUnits =
        {
            "zéro", "un", "deux", "trois", "quatre", "cinq", "six", "sept", "huit", "neuf", "dix",
            "onze", "douze", "treize", "quatorze", "quinze", "seize", "dix-sept", "dix-huit", "dix-neuf"
        };

        private static readonly string[] FrenchTens = { "", "dix", "vingt", "trente", "quarante", "cinquante", "soixante", "soixante", "quatre-vingt", "quatre-vingt" };

        private static readonly string[] ArabicUnits =
        {
            "", "واحد", "اثنان", "ثلاثة", "أربعة", "خمسة", "ستة", "سبعة", "ثمانية", "تسعة", "عشرة",
            "أحد عشر", "اثنا عشر", "ثلاثة عشر", "أربعة عشر", "خمسة عشر", "ستة عشر", "سبعة عشر", "ثمانية عشر", "تسعة عشر"
        };

        private static readonly string[] ArabicTens = { "", "", "عشرون", "ثلاثون", "أربعون", "خمسون", "ستون", "سبعون", "ثمانون", "تسعون" };

        private static readonly string[] ArabicHundreds = { "", "مائة", "مائتان", "ثلاثمائة", "أربعمائة", "خمسمائة", "ستمائة", "سبعمائة", "ثمانمائة", "تسعمائة" };

        public static string For(long minor, string language)
        {
            return language == "ar" ? Arabic(minor) : French(minor);
        }

        /// <summary>"dix mille dinars algériens", "un million de dinars algériens", "… et cinquante centimes".</summary>
        public static string French(long minor)
        {
            var dinars = Check(minor) / 100;
            var centimes = minor % 100;
            string text;
            if (dinars == 0)
            {
                text = "zéro dinar algérien";
            }
            else if (dinars == 1)
            {
                text = "un dinar algérien";
            }
            else
            {
                text = FrenchNumber(dinars) + (dinars % 1000000 == 0 ? " de dinars algériens" : " dinars algériens");
            }

            if (centimes > 0)
            {
                text += " et " + FrenchNumber(centimes) + (centimes == 1 ? " centime" : " centimes");
            }

            return text;
        }

        /// <summary>"عشرة آلاف دينار جزائري", "… و خمسون سنتيم".</summary>
        public static string Arabic(long minor)
        {
            var dinars = Check(minor) / 100;
            var centimes = minor % 100;
            string text;
            if (dinars == 1)
            {
                text = "دينار جزائري واحد";
            }
            else if (dinars == 2)
            {
                text = "ديناران جزائريان";
            }
            else
            {
                text = (dinars == 0 ? "صفر" : ArabicNumber(dinars)) + " دينار جزائري";
            }

            if (centimes > 0)
            {
                text += " و" + ArabicNumber(centimes) + " سنتيم";
            }

            return text;
        }

        public static string FrenchNumber(long number)
        {
            if (number == 0)
            {
                return FrenchUnits[0];
            }

            var parts = new List<string>();
            var millions = number / 1000000;
            var thousands = number / 1000 % 1000;
            var rest = number % 1000;
            if (millions > 0)
            {
                parts.Add(FrenchHundreds((int)millions) + (millions > 1 ? " millions" : " million"));
            }

            if (thousands > 0)
            {
                // "mille" is invariable and makes "cents" / "quatre-vingts" lose their s: "deux cent mille".
                parts.Add(thousands == 1 ? "mille" : DropPluralS(FrenchHundreds((int)thousands)) + " mille");
            }

            if (rest > 0)
            {
                parts.Add(FrenchHundreds((int)rest));
            }

            return string.Join(" ", parts);
        }

        public static string ArabicNumber(long number)
        {
            if (number == 0)
            {
                return "صفر";
            }

            var parts = new List<string>();
            var millions = number / 1000000;
            var thousands = number / 1000 % 1000;
            var rest = number % 1000;
            if (millions > 0)
            {
                parts.Add(ArabicScale((int)millions, "مليون", "مليونان", "ملايين"));
            }

            if (thousands > 0)
            {
                parts.Add(ArabicScale((int)thousands, "ألف", "ألفان", "آلاف"));
            }

            if (rest > 0)
            {
                parts.Add(ArabicHundredsPart((int)rest));
            }

            return string.Join(" و", parts);
        }

        private static long Check(long minor)
        {
            if (minor < 0 || minor >= 100000000000L)
            {
                throw new ArgumentOutOfRangeException(nameof(minor), minor.ToString(CultureInfo.InvariantCulture));
            }

            return minor;
        }

        private static string FrenchHundreds(int number)
        {
            var hundreds = number / 100;
            var rest = number % 100;
            if (hundreds == 0)
            {
                return FrenchTensPart(rest);
            }

            var head = hundreds == 1 ? "cent" : FrenchUnits[hundreds] + " cent" + (rest == 0 ? "s" : "");
            return rest == 0 ? head : head + " " + FrenchTensPart(rest);
        }

        private static string FrenchTensPart(int number)
        {
            if (number < 20)
            {
                return FrenchUnits[number];
            }

            var tens = number / 10;
            var units = number % 10;
            if (tens == 7 || tens == 9)
            {
                // soixante-dix … soixante-dix-neuf, quatre-vingt-dix … quatre-vingt-dix-neuf; "soixante et onze".
                var tail = FrenchUnits[10 + units];
                return tens == 7 && units == 1 ? "soixante et onze" : FrenchTens[tens] + "-" + tail;
            }

            if (units == 0)
            {
                return tens == 8 ? "quatre-vingts" : FrenchTens[tens];
            }

            if (units == 1 && tens != 8)
            {
                return FrenchTens[tens] + " et un";
            }

            return FrenchTens[tens] + "-" + FrenchUnits[units];
        }

        private static string DropPluralS(string words)
        {
            return words.EndsWith("cents", StringComparison.Ordinal) || words.EndsWith("vingts", StringComparison.Ordinal)
                ? words.Substring(0, words.Length - 1)
                : words;
        }

        /// <summary>1 → "ألف", 2 → "ألفان", ending in 3–10 → "ثلاثة آلاف", otherwise "أحد عشر ألف", "مائة ألف".</summary>
        private static string ArabicScale(int count, string single, string dual, string plural)
        {
            if (count == 1)
            {
                return single;
            }

            if (count == 2)
            {
                return dual;
            }

            // The counted word agrees with the last part of the number: "مائة وثلاثة آلاف", "ثلاثة عشر ألف".
            var last = count % 100;
            return ArabicHundredsPart(count) + " " + (last >= 3 && last <= 10 ? plural : single);
        }

        private static string ArabicHundredsPart(int number)
        {
            var hundreds = number / 100;
            var rest = number % 100;
            var parts = new List<string>();
            if (hundreds > 0)
            {
                parts.Add(ArabicHundreds[hundreds]);
            }

            if (rest > 0)
            {
                parts.Add(ArabicTensPart(rest));
            }

            return string.Join(" و", parts);
        }

        private static string ArabicTensPart(int number)
        {
            if (number < 20)
            {
                return ArabicUnits[number];
            }

            var tens = number / 10;
            var units = number % 10;
            return units == 0 ? ArabicTens[tens] : ArabicUnits[units] + " و" + ArabicTens[tens];
        }
    }
}
