using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AutoEcole.Application
{
    /// <summary>One answer of a code question, in both languages.</summary>
    public sealed class CodeAnswer
    {
        public CodeAnswer(string french, string arabic)
        {
            French = french;
            Arabic = arabic;
        }

        public string French { get; }

        public string Arabic { get; }
    }

    /// <summary>
    /// A question of the code de la route: an optional road sign (drawn by the app from its slug), the question and its
    /// answers in French and Arabic, the right answer, and why.
    /// </summary>
    public sealed class CodeQuestion
    {
        public CodeQuestion(string id, string theme, string sign, string french, string arabic, IReadOnlyList<CodeAnswer> answers,
            int correct, string whyFrench, string whyArabic)
        {
            if (answers.Count < 2 || correct < 0 || correct >= answers.Count)
            {
                throw new ArgumentException("A question needs two answers or more, and one of them right: " + id);
            }

            Id = id;
            Theme = theme;
            Sign = sign;
            French = french;
            Arabic = arabic;
            Answers = answers;
            Correct = correct;
            WhyFrench = whyFrench;
            WhyArabic = whyArabic;
        }

        public string Id { get; }

        /// <summary>One of <see cref="CodeThemes"/>.</summary>
        public string Theme { get; }

        /// <summary>The road sign's slug (Sign.&lt;slug&gt; in the app's resources), or empty.</summary>
        public string Sign { get; }

        public bool HasSign => Sign.Length > 0;

        public string French { get; }

        public string Arabic { get; }

        public IReadOnlyList<CodeAnswer> Answers { get; }

        public int Correct { get; }

        public string WhyFrench { get; }

        public string WhyArabic { get; }

        /// <summary>The same question with its answers in another order, so a series never teaches "it's always B".</summary>
        public CodeQuestion Shuffled(Random random)
        {
            var order = Enumerable.Range(0, Answers.Count).OrderBy(_ => random.Next()).ToList();
            return new CodeQuestion(Id, Theme, Sign, French, Arabic, order.Select(index => Answers[index]).ToList(),
                order.IndexOf(Correct), WhyFrench, WhyArabic);
        }
    }

    /// <summary>The themes series are made of, in the order the screen lists them.</summary>
    public static class CodeThemes
    {
        public const string Signs = "signalisation";
        public const string Priorities = "priorites";
        public const string Crossing = "croisement";
        public const string Parking = "stationnement";
        public const string Driver = "conducteur";
        public const string Vehicle = "vehicule";

        public static readonly IReadOnlyList<string> All = new[] { Signs, Priorities, Crossing, Parking, Driver, Vehicle };

        /// <summary>The series that asks a sign's own question: priority signs, lights and police gestures go to Priorities.</summary>
        public static string OfSignFamily(string family) => family == "priorite" || family == "signal" ? Priorities : Signs;
    }

    /// <summary>
    /// A road situation drawn from above (who goes first at this junction?). It is drawn like the signs
    /// (tools/road-signs/situations.py) but is not a sign: the sign catalogue does not list it. Its junction says who
    /// is where and does what, so <see cref="JunctionRules"/> can work out the order; its author's order is kept too, and
    /// the tests check that both agree.
    /// </summary>
    public sealed class CodeSituation
    {
        public CodeSituation(string slug, string french, string arabic, Junction? junction = null, string order = "")
        {
            Slug = slug;
            French = french;
            Arabic = arabic;
            Junction = junction;
            Order = order;
        }

        public string Slug { get; }

        public string French { get; }

        public string Arabic { get; }

        public Junction? Junction { get; }

        /// <summary>The passing order the author gives, as <see cref="JunctionRules.Format"/> writes it ("C&gt;B&gt;A").</summary>
        public string Order { get; }
    }

    /// <summary>A road sign of the catalogue (tools/road-signs builds it with the drawings).</summary>
    public sealed class RoadSign
    {
        public string Slug { get; set; } = "";

        /// <summary>danger, priorite, interdiction, obligation or indication.</summary>
        public string Family { get; set; } = "";

        public string French { get; set; } = "";

        public string Arabic { get; set; } = "";

        /// <summary>What the sign asks of the driver ("Ce qu'il faut faire"), from tools/road-signs/descriptions.py.</summary>
        public string DoFrench { get; set; } = "";

        public string DoArabic { get; set; } = "";

        /// <summary>What the sign's shape and colours say, the same for its whole family.</summary>
        public string ShapeFrench { get; set; } = "";

        public string ShapeArabic { get; set; } = "";
    }

    /// <summary>
    /// The questions the application ships: one "what does this sign mean?" per road sign of the catalogue, its wrong
    /// answers taken among signs of the same family, plus the questions written by hand (Code\code-questions.json).
    /// </summary>
    public sealed class CodeBank
    {
        private static readonly Dictionary<string, string[]> FamilyWhy = new Dictionary<string, string[]>
        {
            ["danger"] = new[] { "Triangle à bord rouge : il annonce un danger. Je ralentis et je redouble d’attention.", "مثلث بحافة حمراء: يعلن عن خطر. أخفف السرعة وأزيد من الانتباه." },
            ["priorite"] = new[] { "Panneau de priorité : il dit qui passe en premier.", "إشارة أولوية: تبين من يمر أولًا." },
            ["interdiction"] = new[] { "Disque à bord rouge : une interdiction, valable à partir du panneau.", "قرص بحافة حمراء: منع يسري ابتداءً من الإشارة." },
            ["obligation"] = new[] { "Disque bleu : une obligation.", "قرص أزرق: إجبار." },
            ["indication"] = new[] { "Panneau carré ou rectangulaire : une indication.", "إشارة مربعة أو مستطيلة: إرشاد." },
            ["panonceau"] = new[] { "Panonceau : il précède ou complète le panneau placé au-dessus.", "لوحة إضافية: توضح أو تكمل الإشارة الموضوعة فوقها." },
            ["marquage"] = new[] { "Marquage au sol : peint sur la chaussée, il se respecte comme un panneau.", "علامة أرضية: مرسومة على الطريق، وتحترم مثل الإشارة." },
            ["signal"] = new[] { "Feu ou geste d’agent : il règle le passage ; les gestes d’un agent passent avant les feux et les panneaux.", "ضوء أو إشارة شرطي: ينظم المرور؛ وإشارات الشرطي مقدمة على الأضواء والإشارات." },
        };

        public CodeBank(string version, IReadOnlyList<RoadSign> signs, IReadOnlyList<CodeQuestion> questions,
            IReadOnlyList<CodeSituation>? situations = null)
        {
            Version = version;
            Signs = signs;
            Questions = questions;
            Situations = situations ?? Array.Empty<CodeSituation>();
        }

        /// <summary>The catalogue's version, shown on the screen ("version 2027.1").</summary>
        public string Version { get; }

        public IReadOnlyList<RoadSign> Signs { get; }

        public IReadOnlyList<CodeQuestion> Questions { get; }

        /// <summary>The junction drawings that written questions show.</summary>
        public IReadOnlyList<CodeSituation> Situations { get; }

        /// <summary>The questions written by hand that show this sign (not its own "what does this sign mean?").</summary>
        public IReadOnlyList<CodeQuestion> WrittenAbout(string slug)
        {
            return Questions.Where(question => question.Sign == slug && question.Id != "sign." + slug).ToList();
        }

        public IReadOnlyList<CodeQuestion> OfTheme(string theme)
        {
            return Questions.Where(question => question.Theme == theme).ToList();
        }

        public string ThemeOf(string questionId)
        {
            return Questions.FirstOrDefault(question => question.Id == questionId)?.Theme ?? "";
        }

        /// <summary>The bank built into the application.</summary>
        public static CodeBank Load()
        {
            var assembly = typeof(CodeBank).Assembly;
            using (var signs = assembly.GetManifestResourceStream("AutoEcole.Application.Code.road-signs.json"))
            using (var questions = assembly.GetManifestResourceStream("AutoEcole.Application.Code.code-questions.json"))
            {
                if (signs == null || questions == null)
                {
                    throw new InvalidOperationException("The code question bank is missing from the application.");
                }

                return Read(new StreamReader(signs).ReadToEnd(), new StreamReader(questions).ReadToEnd());
            }
        }

        public static CodeBank Read(string signsJson, string questionsJson)
        {
            var catalogue = JsonSerializer.Deserialize<SignCatalogue>(signsJson, Json) ?? new SignCatalogue();
            var written = JsonSerializer.Deserialize<WrittenQuestions>(questionsJson, Json) ?? new WrittenQuestions();
            var signs = catalogue.Signs.Select(sign =>
            {
                var shape = FamilyWhy.TryGetValue(sign.Family, out var text) ? text : new[] { "", "" };
                return new RoadSign
                {
                    Slug = sign.Slug, Family = sign.Family, French = sign.Fr, Arabic = sign.Ar,
                    DoFrench = sign.DoFr ?? "", DoArabic = sign.DoAr ?? "",
                    ShapeFrench = string.IsNullOrWhiteSpace(sign.ShapeFr) ? shape[0] : sign.ShapeFr!,
                    ShapeArabic = string.IsNullOrWhiteSpace(sign.ShapeAr) ? shape[1] : sign.ShapeAr!
                };
            }).ToList();
            var questions = signs.Select(sign => SignQuestion(sign, signs)).ToList();
            questions.AddRange(written.Questions.Select(question => new CodeQuestion(
                question.Id, question.Theme, question.Sign ?? "", question.Fr, question.Ar,
                question.Answers.Select(answer => new CodeAnswer(answer.Fr, answer.Ar)).ToList(),
                question.Correct, question.WhyFr ?? "", question.WhyAr ?? "")));
            var situations = catalogue.Situations.Select(ReadSituation).ToList();
            questions.AddRange(catalogue.Situations.Where(entry => entry.Question != null)
                .Select(entry => SituationQuestion(entry, situations.Single(situation => situation.Slug == entry.Slug))));
            var ids = questions.GroupBy(question => question.Id).Where(group => group.Count() > 1).Select(group => group.Key).ToList();
            if (ids.Count > 0)
            {
                throw new InvalidOperationException("The same question id twice: " + string.Join(", ", ids));
            }

            return new CodeBank(catalogue.Version, signs, questions, situations);
        }

        private static CodeSituation ReadSituation(SituationEntry entry)
        {
            if (entry.Users.Count == 0)
            {
                return new CodeSituation(entry.Slug, entry.Fr, entry.Ar);
            }

            var arms = entry.Arms.Count == 0 ? new[] { Arm.North, Arm.East, Arm.South, Arm.West } : entry.Arms.Select(ParseArm).ToArray();
            var controls = entry.Controls.ToDictionary(pair => ParseArm(pair.Key), pair => ParseControl(pair.Value));
            var users = entry.Users.Select(user => new RoadUser(user.Id, ParseKind(user.Kind), ParseArm(user.From), ParseManoeuvre(user.Move))).ToList();
            return new CodeSituation(entry.Slug, entry.Fr, entry.Ar, new Junction(entry.Junction == "roundabout", arms, controls, users), entry.Order ?? "");
        }

        /// <summary>
        /// A situation's "who goes first?": the right answer is the one whose order is the order the rules give, so a
        /// question can never mark a wrong order as right. Exactly one answer must match, or the bank does not load.
        /// </summary>
        private static CodeQuestion SituationQuestion(SituationEntry entry, CodeSituation situation)
        {
            var question = entry.Question!;
            var order = situation.Junction == null ? "" : JunctionRules.Format(JunctionRules.PassingOrder(situation.Junction));
            var matching = question.Answers.Select((answer, index) => (answer, index)).Where(pair => pair.answer.Order == order).ToList();
            if (order.Length == 0 || matching.Count != 1)
            {
                throw new InvalidOperationException($"Situation {entry.Slug}: the rules give \"{order}\", which {matching.Count} answers give.");
            }

            return new CodeQuestion(question.Id, CodeThemes.Priorities, entry.Slug, question.Fr, question.Ar,
                question.Answers.Select(answer => new CodeAnswer(answer.Fr, answer.Ar)).ToList(), matching[0].index,
                question.WhyFr ?? "", question.WhyAr ?? "");
        }

        private static Arm ParseArm(string name) => name switch
        {
            "north" => Arm.North,
            "east" => Arm.East,
            "south" => Arm.South,
            "west" => Arm.West,
            _ => throw new InvalidOperationException("Unknown arm: " + name),
        };

        private static ArmControl ParseControl(string name) => name switch
        {
            "stop" => ArmControl.Stop,
            "cedez" => ArmControl.GiveWay,
            "prioritaire" => ArmControl.Priority,
            "feu-vert" => ArmControl.GreenLight,
            "feu-rouge" => ArmControl.RedLight,
            _ => throw new InvalidOperationException("Unknown control: " + name),
        };

        private static RoadUserKind ParseKind(string name) => name switch
        {
            "car" => RoadUserKind.Car,
            "emergency" => RoadUserKind.Emergency,
            "pedestrian" => RoadUserKind.Pedestrian,
            _ => throw new InvalidOperationException("Unknown road user: " + name),
        };

        private static Manoeuvre ParseManoeuvre(string name) => name switch
        {
            "straight" => Manoeuvre.Straight,
            "left" => Manoeuvre.Left,
            "right" => Manoeuvre.Right,
            "cross" => Manoeuvre.Cross,
            "enter" => Manoeuvre.Enter,
            "ring" => Manoeuvre.Ring,
            _ => throw new InvalidOperationException("Unknown manoeuvre: " + name),
        };

        /// <summary>
        /// "What does this sign mean?": the sign's name and two names of the same family, in an order fixed by the slug so the
        /// bank is the same on every computer (each series shuffles them again).
        /// </summary>
        private static CodeQuestion SignQuestion(RoadSign sign, IReadOnlyList<RoadSign> all)
        {
            var random = new Random(StableSeed(sign.Slug));
            var others = all.Where(other => other.Family == sign.Family && other.Slug != sign.Slug && other.French != sign.French)
                .OrderBy(other => StableSeed(sign.Slug + "/" + other.Slug)).Take(2).ToList();
            if (others.Count < 2)
            {
                others = all.Where(other => other.Slug != sign.Slug && other.French != sign.French && !others.Contains(other))
                    .OrderBy(other => StableSeed(sign.Slug + "/" + other.Slug)).Take(2 - others.Count).Concat(others).ToList();
            }

            var answers = others.Select(other => new CodeAnswer(other.French, other.Arabic)).ToList();
            var correct = random.Next(answers.Count + 1);
            answers.Insert(correct, new CodeAnswer(sign.French, sign.Arabic));
            // Why: what the shape says, then what this sign asks of the driver.
            return new CodeQuestion("sign." + sign.Slug, CodeThemes.OfSignFamily(sign.Family), sign.Slug,
                Asked(sign.Family)[0], Asked(sign.Family)[1], answers, correct,
                (sign.ShapeFrench + " " + sign.DoFrench).Trim(), (sign.ShapeArabic + " " + sign.DoArabic).Trim());
        }

        /// <summary>The question asked of a sign, a sub-plate, a road marking, or a light or police gesture.</summary>
        private static string[] Asked(string family) => family switch
        {
            "panonceau" => new[] { "Que signifie ce panonceau ?", "ماذا تعني هذه اللوحة الإضافية؟" },
            "marquage" => new[] { "Que signifie ce marquage au sol ?", "ماذا تعني هذه العلامة الأرضية؟" },
            "signal" => new[] { "Que signifie ce signal ?", "ماذا يعني هذا الضوء أو هذه الإشارة؟" },
            _ => new[] { "Que signifie ce panneau ?", "ماذا تعني هذه الإشارة؟" },
        };

        /// <summary>FNV-1a: the same number for the same text everywhere (string.GetHashCode changes between runs).</summary>
        private static int StableSeed(string text)
        {
            unchecked
            {
                var hash = 2166136261;
                foreach (var character in text)
                {
                    hash = (hash ^ character) * 16777619;
                }

                return (int)(hash & 0x7FFFFFFF);
            }
        }

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        private sealed class SignCatalogue
        {
            public string Version { get; set; } = "";

            public List<SignEntry> Signs { get; set; } = new List<SignEntry>();

            public List<SituationEntry> Situations { get; set; } = new List<SituationEntry>();
        }

        private sealed class SituationEntry
        {
            public string Slug { get; set; } = "";

            public string Fr { get; set; } = "";

            public string Ar { get; set; } = "";

            /// <summary>crossroads (also a T-junction, with three arms) or roundabout.</summary>
            public string Junction { get; set; } = "crossroads";

            public List<string> Arms { get; set; } = new List<string>();

            public Dictionary<string, string> Controls { get; set; } = new Dictionary<string, string>();

            public List<UserEntry> Users { get; set; } = new List<UserEntry>();

            public string? Order { get; set; }

            public SituationQuestionEntry? Question { get; set; }
        }

        private sealed class UserEntry
        {
            public string Id { get; set; } = "";

            public string Kind { get; set; } = "car";

            public string From { get; set; } = "";

            public string Move { get; set; } = "";
        }

        private sealed class SituationQuestionEntry
        {
            public string Id { get; set; } = "";

            public string Fr { get; set; } = "";

            public string Ar { get; set; } = "";

            public List<OrderedAnswer> Answers { get; set; } = new List<OrderedAnswer>();

            public string? WhyFr { get; set; }

            public string? WhyAr { get; set; }
        }

        /// <summary>An answer of a situation's question, with the passing order it stands for (none for a wrong idea such as "the first to honk").</summary>
        private sealed class OrderedAnswer
        {
            public string Fr { get; set; } = "";

            public string Ar { get; set; } = "";

            public string? Order { get; set; }
        }

        private sealed class SignEntry
        {
            public string Slug { get; set; } = "";

            public string Family { get; set; } = "";

            public string Fr { get; set; } = "";

            public string Ar { get; set; } = "";

            public string? DoFr { get; set; }

            public string? DoAr { get; set; }

            /// <summary>What this sign's shape means, when its family's usual shape does not fit it (an "end of" sign, a level-crossing cross).</summary>
            public string? ShapeFr { get; set; }

            public string? ShapeAr { get; set; }
        }

        private sealed class WrittenQuestions
        {
            public List<WrittenQuestion> Questions { get; set; } = new List<WrittenQuestion>();
        }

        private sealed class WrittenQuestion
        {
            public string Id { get; set; } = "";

            public string Theme { get; set; } = "";

            public string? Sign { get; set; }

            public string Fr { get; set; } = "";

            public string Ar { get; set; } = "";

            public List<WrittenAnswer> Answers { get; set; } = new List<WrittenAnswer>();

            public int Correct { get; set; }

            public string? WhyFr { get; set; }

            public string? WhyAr { get; set; }
        }

        private sealed class WrittenAnswer
        {
            public string Fr { get; set; } = "";

            public string Ar { get; set; } = "";
        }
    }

    /// <summary>A series or mock exam a candidate took on the school's computer.</summary>
    public sealed class CodeResult
    {
        public string Id { get; set; } = "";

        public string EnrolmentId { get; set; } = "";

        /// <summary>yyyy-MM-ddTHH:mm:ss</summary>
        public string TakenAt { get; set; } = "";

        /// <summary><see cref="CodeResultKinds"/>.</summary>
        public string Kind { get; set; } = CodeResultKinds.Mock;

        /// <summary>The theme of a theme series; empty for a mock exam.</summary>
        public string Theme { get; set; } = "";

        public int Score { get; set; }

        public int Total { get; set; }

        /// <summary>The ids of the questions answered wrong.</summary>
        public IReadOnlyList<string> Mistakes { get; set; } = Array.Empty<string>();
    }

    public static class CodeResultKinds
    {
        /// <summary>An examen blanc: questions drawn from every theme.</summary>
        public const string Mock = "mock";

        /// <summary>A series on one theme.</summary>
        public const string Theme = "theme";
    }

    /// <summary>How far a candidate in the Code phase is.</summary>
    public enum CodeReadiness
    {
        NotStarted,
        InProgress,
        Review,
        Ready
    }

    public sealed class CodeSettings
    {
        public const int DefaultPassMark = 16;
        public const int DefaultSeriesLength = 20;

        /// <summary>The score out of 20 a mock exam must reach.</summary>
        public int PassMark { get; set; } = DefaultPassMark;

        /// <summary>How many questions a mock exam has.</summary>
        public int SeriesLength { get; set; } = DefaultSeriesLength;

        /// <summary>How many mock exams in a row must pass before the candidate is "ready".</summary>
        public int ReadyStreak { get; set; } = 2;
    }

    /// <summary>The rules of the screen: passing, readiness, the weakest theme.</summary>
    public static class CodeRules
    {
        /// <summary>A score reaches the pass mark (out of 20), whatever the number of questions.</summary>
        public static bool Passed(int score, int total, int passMark)
        {
            return total > 0 && score * 20 >= passMark * total;
        }

        /// <summary>
        /// Ready: the last <see cref="CodeSettings.ReadyStreak"/> mock exams all passed. Review: the last mock exam failed.
        /// In progress: series taken, but not yet enough mock exams passed. Not started: nothing taken.
        /// </summary>
        public static CodeReadiness Readiness(IEnumerable<CodeResult> results, CodeSettings settings)
        {
            var all = results.ToList();
            if (all.Count == 0)
            {
                return CodeReadiness.NotStarted;
            }

            var mocks = all.Where(result => result.Kind == CodeResultKinds.Mock).OrderByDescending(result => result.TakenAt, StringComparer.Ordinal).ToList();
            if (mocks.Count > 0 && !Passed(mocks[0].Score, mocks[0].Total, settings.PassMark))
            {
                return CodeReadiness.Review;
            }

            var streak = Math.Max(1, settings.ReadyStreak);
            return mocks.Count >= streak && mocks.Take(streak).All(result => Passed(result.Score, result.Total, settings.PassMark))
                ? CodeReadiness.Ready
                : CodeReadiness.InProgress;
        }

        /// <summary>The theme with the most wrong answers over the last results (up to five), or empty.</summary>
        public static string WeakestTheme(IEnumerable<CodeResult> results, Func<string, string> themeOf)
        {
            return results.OrderByDescending(result => result.TakenAt, StringComparer.Ordinal).Take(5)
                .SelectMany(result => result.Mistakes)
                .Select(themeOf)
                .Where(theme => theme.Length > 0)
                .GroupBy(theme => theme)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => CodeThemes.All.ToList().IndexOf(group.Key))
                .Select(group => group.Key)
                .FirstOrDefault() ?? "";
        }

        /// <summary>A series: <paramref name="count"/> questions of the pool in a random order, their answers shuffled.</summary>
        public static IReadOnlyList<CodeQuestion> Series(IReadOnlyList<CodeQuestion> pool, int count, Random random)
        {
            return pool.OrderBy(_ => random.Next()).Take(Math.Max(1, count)).Select(question => question.Shuffled(random)).ToList();
        }
    }

    /// <summary>A candidate in the Code phase, as the store gives it.</summary>
    public sealed class CodeLearner
    {
        public string EnrolmentId { get; set; } = "";

        public string CandidateId { get; set; } = "";

        public string PublicCode { get; set; } = "";

        public string FamilyName { get; set; } = "";

        public string GivenName { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        public string FullName => (GivenName + " " + FamilyName).Trim();
    }

    /// <summary>A line of "Candidats en phase Code".</summary>
    public sealed class CodeLearnerSummary
    {
        public CodeLearner Learner { get; set; } = new CodeLearner();

        public int SeriesCount { get; set; }

        /// <summary>The scores of the last mock exams, newest first, out of their totals.</summary>
        public IReadOnlyList<CodeResult> LastMocks { get; set; } = Array.Empty<CodeResult>();

        public string WeakestTheme { get; set; } = "";

        public CodeReadiness Readiness { get; set; }
    }

    public interface ICodeStore
    {
        /// <summary>Open enrolments in the Code phase.</summary>
        IReadOnlyList<CodeLearner> Learners();

        /// <summary>Every result of these enrolments.</summary>
        IReadOnlyList<CodeResult> Results(IReadOnlyCollection<string> enrolmentIds);

        void Save(CodeResult result, string? recordedBy, string savedAt);

        CodeSettings Settings();
    }

    /// <summary>The Code screen's work: who is learning, the series to play, and recording what a candidate scored.</summary>
    public sealed class CodeDesk
    {
        private readonly ICodeStore _store;

        public CodeDesk(ICodeStore store, CodeBank bank)
        {
            _store = store;
            Bank = bank;
        }

        public CodeBank Bank { get; }

        public CodeSettings Settings()
        {
            return _store.Settings();
        }

        public IReadOnlyList<CodeLearnerSummary> Learners()
        {
            var settings = _store.Settings();
            var learners = _store.Learners();
            var results = _store.Results(learners.Select(learner => learner.EnrolmentId).ToList()).ToLookup(result => result.EnrolmentId);
            return learners.Select(learner =>
            {
                var own = results[learner.EnrolmentId].ToList();
                return new CodeLearnerSummary
                {
                    Learner = learner,
                    SeriesCount = own.Count,
                    LastMocks = own.Where(result => result.Kind == CodeResultKinds.Mock)
                        .OrderByDescending(result => result.TakenAt, StringComparer.Ordinal).Take(2).ToList(),
                    WeakestTheme = CodeRules.WeakestTheme(own, Bank.ThemeOf),
                    Readiness = CodeRules.Readiness(own, settings)
                };
            }).ToList();
        }

        /// <summary>A theme series (every question of the theme, up to the series length), or a mock exam when theme is empty.</summary>
        public IReadOnlyList<CodeQuestion> Series(string theme, Random random)
        {
            var settings = _store.Settings();
            var pool = string.IsNullOrEmpty(theme) ? Bank.Questions : Bank.OfTheme(theme);
            return CodeRules.Series(pool, settings.SeriesLength, random);
        }

        /// <summary>Saves what a candidate answered: the score, and which questions were wrong.</summary>
        public CodeResult Record(string enrolmentId, string theme, IReadOnlyList<CodeQuestion> questions, IReadOnlyList<int> answers,
            string? recordedBy, DateTime now)
        {
            if (questions.Count == 0 || answers.Count != questions.Count)
            {
                throw new ArgumentException("Every question needs its answer.");
            }

            var mistakes = questions.Where((question, index) => answers[index] != question.Correct).Select(question => question.Id).ToList();
            var result = new CodeResult
            {
                Id = Guid.NewGuid().ToString(),
                EnrolmentId = enrolmentId,
                TakenAt = now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
                Kind = string.IsNullOrEmpty(theme) ? CodeResultKinds.Mock : CodeResultKinds.Theme,
                Theme = theme ?? "",
                Score = questions.Count - mistakes.Count,
                Total = questions.Count,
                Mistakes = mistakes
            };
            _store.Save(result, recordedBy, result.TakenAt);
            return result;
        }
    }
}
