using System;
using System.Collections.Generic;
using System.Linq;
using AutoEcole.Application;
using Xunit;

namespace AutoEcole.Application.Tests;

public class CodeLearningTests
{
    [Fact]
    public void Every_theme_and_readiness_has_French_and_Arabic_texts()
    {
        var keys = CodeThemes.All.Select(theme => "code.theme." + theme)
            .Concat(new[] { "none", "progress", "review", "ready" }.Select(state => "code.ready." + state))
            .Concat(new[] { "code.open", "code.mock", "code.counter", "code.quit.confirm" });
        foreach (var language in new[] { "fr", "ar" })
        {
            var catalog = TextCatalog.Load(language);
            foreach (var key in keys)
            {
                Assert.False(string.IsNullOrWhiteSpace(catalog.Get(key)), language + " " + key);
            }
        }
    }

    [Fact]
    public void Every_sign_says_what_to_do_and_what_its_shape_means_in_both_languages()
    {
        var bank = CodeBank.Load();
        Assert.All(bank.Signs, sign =>
        {
            Assert.False(string.IsNullOrWhiteSpace(sign.DoFrench), sign.Slug);
            Assert.False(string.IsNullOrWhiteSpace(sign.DoArabic), sign.Slug);
            Assert.False(string.IsNullOrWhiteSpace(sign.ShapeFrench), sign.Slug);
            Assert.False(string.IsNullOrWhiteSpace(sign.ShapeArabic), sign.Slug);
        });
        // No text pasted on two signs by mistake (services all end the same way, but name the service).
        Assert.Equal(bank.Signs.Count, bank.Signs.Select(sign => sign.DoFrench).Distinct().Count());
        Assert.Equal(bank.Signs.Count, bank.Signs.Select(sign => sign.DoArabic).Distinct().Count());
    }

    [Fact]
    public void A_sign_question_explains_the_shape_then_what_to_do()
    {
        var bank = CodeBank.Load();
        var stop = bank.Signs.Single(sign => sign.Slug == "stop");
        var question = bank.Questions.Single(item => item.Id == "sign.stop");

        Assert.StartsWith(stop.ShapeFrench, question.WhyFrench, StringComparison.Ordinal);
        Assert.EndsWith(stop.DoFrench, question.WhyFrench, StringComparison.Ordinal);
        Assert.EndsWith(stop.DoArabic, question.WhyArabic, StringComparison.Ordinal);
    }

    [Fact]
    public void The_written_questions_about_a_sign_leave_out_its_own_question()
    {
        var bank = CodeBank.Load();

        var yield = bank.WrittenAbout("cedez");

        Assert.Contains(yield, question => question.Id == "q.yield");
        Assert.DoesNotContain(yield, question => question.Id == "sign.cedez");
        Assert.Empty(bank.WrittenAbout("camping"));
    }

    [Fact]
    public void A_catalogue_without_texts_still_reads()
    {
        var bank = CodeBank.Read(
            """{"version":"t","signs":[{"slug":"a","family":"danger","fr":"A","ar":"أ"},{"slug":"b","family":"danger","fr":"B","ar":"ب"},{"slug":"c","family":"danger","fr":"C","ar":"ج","doFr":"Faire C","doAr":"افعل ج"}]}""",
            """{"questions":[]}""");

        Assert.Equal("", bank.Signs[0].DoFrench);
        Assert.Equal("Faire C", bank.Signs[2].DoFrench);
        Assert.Equal("افعل ج", bank.Signs[2].DoArabic);
        Assert.NotEmpty(bank.Signs[0].ShapeFrench);
    }

    [Fact]
    public void A_sign_with_its_own_shape_text_uses_it_in_place_of_its_family_text()
    {
        var bank = CodeBank.Read(
            """{"version":"t","signs":[{"slug":"a","family":"interdiction","fr":"A","ar":"أ"},{"slug":"b","family":"interdiction","fr":"B","ar":"ب","shapeFr":"Disque barré","shapeAr":"قرص مشطوب"}]}""",
            """{"questions":[]}""");

        Assert.NotEqual("Disque barré", bank.Signs[0].ShapeFrench);
        Assert.Equal("Disque barré", bank.Signs[1].ShapeFrench);
        Assert.Equal("قرص مشطوب", bank.Signs[1].ShapeArabic);
    }

    [Fact]
    public void End_of_signs_and_level_crossing_crosses_do_not_borrow_their_family_shape()
    {
        var bank = CodeBank.Load();
        foreach (var slug in new[] { "fin-interdictions", "fin-limitation", "fin-vitesse-minimale", "croix-saint-andre" })
        {
            var sign = bank.Signs.Single(item => item.Slug == slug);
            var family = bank.Signs.First(item => item.Family == sign.Family && !item.Slug.StartsWith("fin-", StringComparison.Ordinal)
                                                   && !item.Slug.StartsWith("croix-", StringComparison.Ordinal));
            Assert.NotEqual(family.ShapeFrench, sign.ShapeFrench);
            Assert.NotEqual(family.ShapeArabic, sign.ShapeArabic);
        }
    }

    [Fact]
    public void A_sign_question_names_a_sign_a_sub_plate_or_a_road_marking()
    {
        var bank = CodeBank.Load();

        Assert.Equal("Que signifie ce panneau ?", bank.Questions.Single(item => item.Id == "sign.stop").French);
        Assert.Equal("Que signifie ce panonceau ?", bank.Questions.Single(item => item.Id == "sign.distance-150").French);
        Assert.Equal("Que signifie ce marquage au sol ?", bank.Questions.Single(item => item.Id == "sign.ligne-continue").French);
        Assert.Equal("ماذا تعني هذه العلامة الأرضية؟", bank.Questions.Single(item => item.Id == "sign.ligne-continue").Arabic);
        Assert.Equal("Que signifie ce signal ?", bank.Questions.Single(item => item.Id == "sign.feu-rouge").French);
    }

    [Fact]
    public void Every_junction_situation_is_asked_in_the_priorities_and_is_not_a_sign()
    {
        var bank = CodeBank.Load();
        var signs = bank.Signs.Select(sign => sign.Slug).ToHashSet();

        Assert.True(bank.Situations.Count >= 8);
        Assert.All(bank.Situations, situation =>
        {
            Assert.DoesNotContain(situation.Slug, signs);
            Assert.NotEmpty(situation.Arabic);
            Assert.Contains(bank.Questions, question => question.Sign == situation.Slug && question.Theme == CodeThemes.Priorities);
        });
    }

    [Fact]
    public void Lights_and_police_gestures_are_asked_with_the_priorities()
    {
        var bank = CodeBank.Load();

        Assert.Equal(CodeThemes.Priorities, bank.Questions.Single(item => item.Id == "sign.feu-rouge").Theme);
        Assert.Equal(CodeThemes.Priorities, bank.Questions.Single(item => item.Id == "sign.agent-bras-leve").Theme);
        Assert.Equal(CodeThemes.Priorities, bank.Questions.Single(item => item.Id == "sign.stop").Theme);
        Assert.Equal(CodeThemes.Signs, bank.Questions.Single(item => item.Id == "sign.ligne-continue").Theme);
    }

    [Fact]
    public void Every_family_of_the_catalogue_has_its_labels()
    {
        var families = CodeBank.Load().Signs.Select(sign => sign.Family).Distinct().ToList();
        foreach (var language in new[] { "fr", "ar" })
        {
            var catalog = TextCatalog.Load(language);
            foreach (var family in families)
            {
                Assert.False(string.IsNullOrWhiteSpace(catalog.Get("code.family." + family)), language + " " + family);
                Assert.False(string.IsNullOrWhiteSpace(catalog.Get("code.familyShort." + family)), language + " " + family);
            }
        }
    }

    [Fact]
    public void Every_theme_has_enough_questions_for_a_series()
    {
        var bank = CodeBank.Load();
        Assert.All(CodeThemes.All, theme => Assert.True(bank.OfTheme(theme).Count >= 8, theme));
    }

    [Fact]
    public void The_code_screen_opens_for_whoever_reads_candidates()
    {
        Assert.Equal(new[] { Permissions.CandidatesRead }, Screens.Requires(Screens.Code));
        Assert.True(Screens.CanOpen(permission => permission == Permissions.CandidatesRead, Screens.Code));
        Assert.False(Screens.CanOpen(permission => permission == Permissions.FinanceRead, Screens.Code));
    }

    [Fact]
    public void The_built_in_bank_asks_every_sign_and_names_it_right()
    {
        var bank = CodeBank.Load();

        Assert.False(string.IsNullOrEmpty(bank.Version));
        Assert.True(bank.Signs.Count >= 66);
        foreach (var sign in bank.Signs)
        {
            var question = Assert.Single(bank.Questions, item => item.Id == "sign." + sign.Slug);
            Assert.Equal(sign.Slug, question.Sign);
            Assert.Equal(3, question.Answers.Count);
            Assert.Equal(sign.French, question.Answers[question.Correct].French);
            Assert.Equal(sign.Arabic, question.Answers[question.Correct].Arabic);
            // No answer twice: the wrong ones are other signs' names.
            Assert.Equal(3, question.Answers.Select(answer => answer.French).Distinct().Count());
            Assert.False(string.IsNullOrEmpty(sign.Arabic));
        }
    }

    [Fact]
    public void Written_questions_point_at_signs_that_exist_and_have_an_explanation()
    {
        var bank = CodeBank.Load();
        var slugs = bank.Signs.Select(sign => sign.Slug).Concat(bank.Situations.Select(situation => situation.Slug)).ToHashSet();
        var written = bank.Questions.Where(question => !question.Id.StartsWith("sign.", StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(written);
        Assert.All(written, question =>
        {
            Assert.Contains(question.Theme, CodeThemes.All);
            Assert.True(!question.HasSign || slugs.Contains(question.Sign), question.Id);
            Assert.NotEmpty(question.WhyFrench);
            Assert.NotEmpty(question.WhyArabic);
            Assert.All(question.Answers, answer => Assert.NotEmpty(answer.Arabic));
        });
        Assert.Equal(bank.Questions.Count, bank.Questions.Select(question => question.Id).Distinct().Count());
    }

    [Fact]
    public void The_bank_is_the_same_on_every_computer()
    {
        var first = CodeBank.Load();
        var second = CodeBank.Load();

        Assert.Equal(first.Questions.Select(question => question.Id + question.Correct + question.Answers[0].French),
            second.Questions.Select(question => question.Id + question.Correct + question.Answers[0].French));
    }

    [Fact]
    public void A_series_shuffles_the_answers_but_keeps_the_right_one_right()
    {
        var bank = CodeBank.Load();
        var series = CodeRules.Series(bank.Questions, 20, new Random(7));

        Assert.Equal(20, series.Count);
        Assert.Equal(20, series.Select(question => question.Id).Distinct().Count());
        foreach (var question in series)
        {
            var original = bank.Questions.Single(item => item.Id == question.Id);
            Assert.Equal(original.Answers[original.Correct].French, question.Answers[question.Correct].French);
        }
    }

    [Fact]
    public void A_theme_with_few_questions_gives_a_short_series()
    {
        var bank = CodeBank.Load();
        var driver = bank.OfTheme(CodeThemes.Driver);

        Assert.Equal(driver.Count, CodeRules.Series(driver, 20, new Random(1)).Count);
    }

    [Theory]
    [InlineData(16, 20, 16, true)]
    [InlineData(15, 20, 16, false)]
    [InlineData(8, 10, 16, true)]
    [InlineData(7, 10, 16, false)]
    [InlineData(0, 0, 16, false)]
    public void The_pass_mark_is_out_of_20_whatever_the_length(int score, int total, int passMark, bool passed)
    {
        Assert.Equal(passed, CodeRules.Passed(score, total, passMark));
    }

    [Fact]
    public void Ready_after_two_mock_exams_in_a_row_at_the_pass_mark()
    {
        var settings = new CodeSettings();

        Assert.Equal(CodeReadiness.NotStarted, CodeRules.Readiness(Array.Empty<CodeResult>(), settings));
        Assert.Equal(CodeReadiness.InProgress, CodeRules.Readiness(new[] { Theme("01", 9, 10) }, settings));
        Assert.Equal(CodeReadiness.InProgress, CodeRules.Readiness(new[] { Mock("01", 17) }, settings));
        Assert.Equal(CodeReadiness.Ready, CodeRules.Readiness(new[] { Mock("01", 17), Mock("02", 18) }, settings));
        Assert.Equal(CodeReadiness.Review, CodeRules.Readiness(new[] { Mock("01", 17), Mock("02", 18), Mock("03", 14) }, settings));
        // A theme series after the mock exams changes nothing.
        Assert.Equal(CodeReadiness.Ready, CodeRules.Readiness(new[] { Mock("01", 17), Mock("02", 18), Theme("03", 2, 10) }, settings));
        Assert.Equal(CodeReadiness.InProgress, CodeRules.Readiness(new[] { Mock("01", 12), Mock("02", 18) }, settings));
    }

    [Fact]
    public void The_weakest_theme_is_where_most_answers_were_wrong_lately()
    {
        var bank = CodeBank.Load();
        var results = new[]
        {
            new CodeResult { TakenAt = "2026-12-01T10:00:00", Mistakes = new[] { "q.seatbelt", "q.phone" } },
            new CodeResult { TakenAt = "2026-12-02T10:00:00", Mistakes = new[] { "q.stop", "q.pedestrian" } }
        };

        Assert.Equal(CodeThemes.Driver, CodeRules.WeakestTheme(results, bank.ThemeOf));
        Assert.Equal("", CodeRules.WeakestTheme(Array.Empty<CodeResult>(), bank.ThemeOf));
    }

    [Fact]
    public void Recording_counts_the_right_answers_and_keeps_the_wrong_questions()
    {
        var store = new MemoryStore();
        var desk = new CodeDesk(store, CodeBank.Load());
        var series = desk.Series("", new Random(3));
        var answers = series.Select((question, index) => index < 3 ? (question.Correct + 1) % question.Answers.Count : question.Correct).ToList();

        var result = desk.Record("e1", "", series, answers, "u1", new DateTime(2026, 12, 22, 10, 30, 0));

        Assert.Equal(CodeResultKinds.Mock, result.Kind);
        Assert.Equal(17, result.Score);
        Assert.Equal(20, result.Total);
        Assert.Equal(series.Take(3).Select(question => question.Id), result.Mistakes);
        Assert.Equal("2026-12-22T10:30:00", result.TakenAt);
        Assert.Same(result, Assert.Single(store.Saved));

        var driver = desk.Series(CodeThemes.Driver, new Random(1));
        var theme = desk.Record("e1", CodeThemes.Driver, driver, driver.Select(_ => 0).ToList(), null, DateTime.Now);
        Assert.Equal(CodeResultKinds.Theme, theme.Kind);
        Assert.Equal(CodeThemes.Driver, theme.Theme);
    }

    [Fact]
    public void Learners_carry_their_last_two_mock_exams_and_readiness()
    {
        var store = new MemoryStore();
        store.People.Add(new CodeLearner { EnrolmentId = "e1", GivenName = "Amina", FamilyName = "Kaci" });
        store.People.Add(new CodeLearner { EnrolmentId = "e2", GivenName = "Rania", FamilyName = "Boudiaf" });
        store.Saved.Add(Mock("01", 15, "e1"));
        store.Saved.Add(Mock("02", 17, "e1"));
        store.Saved.Add(Mock("03", 18, "e1"));

        var learners = new CodeDesk(store, CodeBank.Load()).Learners();

        var amina = learners.Single(learner => learner.Learner.EnrolmentId == "e1");
        Assert.Equal(3, amina.SeriesCount);
        Assert.Equal(new[] { 18, 17 }, amina.LastMocks.Select(result => result.Score));
        Assert.Equal(CodeReadiness.Ready, amina.Readiness);
        Assert.Equal("Amina Kaci", amina.Learner.FullName);
        Assert.Equal(CodeReadiness.NotStarted, learners.Single(learner => learner.Learner.EnrolmentId == "e2").Readiness);
    }

    private static CodeResult Mock(string day, int score, string enrolmentId = "e1")
    {
        return new CodeResult { EnrolmentId = enrolmentId, TakenAt = "2026-12-" + day + "T10:00:00", Kind = CodeResultKinds.Mock, Score = score, Total = 20 };
    }

    private static CodeResult Theme(string day, int score, int total)
    {
        return new CodeResult { EnrolmentId = "e1", TakenAt = "2026-12-" + day + "T11:00:00", Kind = CodeResultKinds.Theme, Theme = CodeThemes.Signs, Score = score, Total = total };
    }

    private sealed class MemoryStore : ICodeStore
    {
        public List<CodeLearner> People { get; } = new List<CodeLearner>();

        public List<CodeResult> Saved { get; } = new List<CodeResult>();

        public IReadOnlyList<CodeLearner> Learners() => People;

        public IReadOnlyList<CodeResult> Results(IReadOnlyCollection<string> enrolmentIds) => Saved.Where(result => enrolmentIds.Contains(result.EnrolmentId)).ToList();

        public void Save(CodeResult result, string? recordedBy, string savedAt) => Saved.Add(result);

        public CodeSettings Settings() => new CodeSettings();
    }
}
