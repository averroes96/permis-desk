using AutoEcole.Application;
using Xunit;

namespace AutoEcole.Application.Tests;

public class AmountWordsTests
{
    [Theory]
    [InlineData(1, "un")]
    [InlineData(17, "dix-sept")]
    [InlineData(21, "vingt et un")]
    [InlineData(70, "soixante-dix")]
    [InlineData(71, "soixante et onze")]
    [InlineData(77, "soixante-dix-sept")]
    [InlineData(80, "quatre-vingts")]
    [InlineData(81, "quatre-vingt-un")]
    [InlineData(91, "quatre-vingt-onze")]
    [InlineData(99, "quatre-vingt-dix-neuf")]
    [InlineData(100, "cent")]
    [InlineData(200, "deux cents")]
    [InlineData(201, "deux cent un")]
    [InlineData(1000, "mille")]
    [InlineData(1001, "mille un")]
    [InlineData(45000, "quarante-cinq mille")]
    [InlineData(80000, "quatre-vingt mille")]
    [InlineData(200000, "deux cent mille")]
    [InlineData(1000000, "un million")]
    [InlineData(2345678, "deux millions trois cent quarante-cinq mille six cent soixante-dix-huit")]
    public void French_numbers_follow_the_spelling_rules(long number, string words)
    {
        Assert.Equal(words, AmountWords.FrenchNumber(number));
    }

    [Theory]
    [InlineData(1000000, "dix mille dinars algériens")]
    [InlineData(100, "un dinar algérien")]
    [InlineData(100000000, "un million de dinars algériens")]
    [InlineData(1250050, "douze mille cinq cents dinars algériens et cinquante centimes")]
    public void French_amounts_name_the_currency(long minor, string words)
    {
        Assert.Equal(words, AmountWords.French(minor));
    }

    [Theory]
    [InlineData(3, "ثلاثة")]
    [InlineData(11, "أحد عشر")]
    [InlineData(25, "خمسة وعشرون")]
    [InlineData(200, "مائتان")]
    [InlineData(1000, "ألف")]
    [InlineData(1500, "ألف وخمسمائة")]
    [InlineData(2000, "ألفان")]
    [InlineData(10000, "عشرة آلاف")]
    [InlineData(45000, "خمسة وأربعون ألف")]
    [InlineData(250000, "مائتان وخمسون ألف")]
    [InlineData(103000, "مائة وثلاثة آلاف")]
    [InlineData(3000000, "ثلاثة ملايين")]
    public void Arabic_numbers_use_dual_and_plural_forms(long number, string words)
    {
        Assert.Equal(words, AmountWords.ArabicNumber(number));
    }

    [Theory]
    [InlineData(1000000, "عشرة آلاف دينار جزائري")]
    [InlineData(100, "دينار جزائري واحد")]
    [InlineData(4500050, "خمسة وأربعون ألف دينار جزائري وخمسون سنتيم")]
    public void Arabic_amounts_name_the_currency(long minor, string words)
    {
        Assert.Equal(words, AmountWords.Arabic(minor));
    }
}
