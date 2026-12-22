using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AutoEcole.Application
{
    /// <summary>One page of Model 01: a numbered list (one "vehicle") of a session.</summary>
    public sealed class ExamListPage
    {
        /// <summary>"المركبة الأولى", "المركبة الثانية"…</summary>
        public string SideLabel { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        /// <summary>Always <see cref="ExamListForm.SlotsPerPage"/> rows; unused slots keep only their number.</summary>
        public List<ExamListRow> Rows { get; set; } = new List<ExamListRow>();

        /// <summary>Code, manoeuvres, circulation, then the total.</summary>
        public List<ExamListTallyRow> Tally { get; set; } = new List<ExamListTallyRow>();
    }

    public sealed class ExamListRow
    {
        public string Number { get; set; } = "";

        public string FileNumber { get; set; } = "";

        public string Name { get; set; } = "";

        public string BirthDate { get; set; } = "";

        public string Exam { get; set; } = "";

        public string LastExam { get; set; } = "";

        public string Result { get; set; } = "";
    }

    public sealed class ExamListTallyRow
    {
        public string Label { get; set; } = "";

        public bool IsTotal { get; set; }

        public string ExaminedMen { get; set; } = "";

        public string ExaminedWomen { get; set; } = "";

        /// <summary>Empty until results are recorded: the inspector fills them on the day.</summary>
        public string PassedMen { get; set; } = "";

        public string PassedWomen { get; set; } = "";
    }

    /// <summary>Model 01: list of candidates for the driving licence exam, as deposited at the delegation.</summary>
    public sealed class ExamListForm
    {
        public string Wilaya { get; set; } = "";

        public string Centre { get; set; } = "";

        public string DepositDate { get; set; } = "";

        public string ExamDate { get; set; } = "";

        public string Inspector { get; set; } = "";

        public int SlotsPerPage { get; set; }

        public List<ExamListPage> Pages { get; set; } = new List<ExamListPage>();
    }

    public sealed class TrainingCardRow
    {
        public string Date { get; set; } = "";

        public string Session { get; set; } = "";

        public string Remark { get; set; } = "";
    }

    /// <summary>Annex 04: training card (remarks) of a candidate for the driving licence.</summary>
    public sealed class TrainingCardForm
    {
        public const int MinimumRows = 16;

        public string School { get; set; } = "";

        public string Name { get; set; } = "";

        public string BirthDate { get; set; } = "";

        public string Address { get; set; } = "";

        public string RegisteredOn { get; set; } = "";

        public string DelegationFiledOn { get; set; } = "";

        public string DelegationNumber { get; set; } = "";

        /// <summary>At least <see cref="MinimumRows"/> rows, blank ones last for handwriting.</summary>
        public List<TrainingCardRow> Rows { get; set; } = new List<TrainingCardRow>();

        public string Instructor { get; set; } = "";
    }

    /// <summary>
    /// Fills the official forms from the app's records. The forms are Arabic whatever the interface language:
    /// labels, exam names and results use the official wording, dates are written yyyy/MM/dd as on the forms.
    /// </summary>
    public static class OfficialForms
    {
        public const string FirstAttempt = "م.ج";

        private static readonly string[] Ordinals = { "الأولى", "الثانية", "الثالثة", "الرابعة", "الخامسة", "السادسة", "السابعة", "الثامنة", "التاسعة", "العاشرة" };

        public static ExamListForm ExamList(ExamSessionRecord session, SchoolHeading school)
        {
            var slots = Math.Max(1, session.MaxPerList);
            var form = new ExamListForm
            {
                Wilaya = Wilayas.Arabic(school.Wilaya),
                Centre = session.CentreName,
                DepositDate = FormDate(session.DepositOn),
                ExamDate = FormDate(session.ExamOn),
                Inspector = session.InspectorName,
                SlotsPerPage = slots
            };
            var lists = session.Lists.Count > 0 ? session.Lists : new List<ExamSessionList> { new ExamSessionList { ListNumber = 1 } };
            foreach (var list in lists.OrderBy(item => item.ListNumber))
            {
                var page = new ExamListPage
                {
                    SideLabel = "المركبة " + (list.ListNumber >= 1 && list.ListNumber <= Ordinals.Length ? Ordinals[list.ListNumber - 1] : list.ListNumber.ToString(CultureInfo.InvariantCulture)),
                    CategoryCode = session.CategoryCode
                };
                var entries = list.Entries.OrderBy(entry => entry.Position).ToList();
                for (var slot = 0; slot < Math.Max(slots, entries.Count); slot++)
                {
                    var row = new ExamListRow { Number = (slot + 1).ToString("00", CultureInfo.InvariantCulture) };
                    if (slot < entries.Count)
                    {
                        var entry = entries[slot];
                        row.FileNumber = entry.DelegationFileNumber;
                        row.Name = PersonName(entry.ArabicFamilyName, entry.ArabicGivenName, entry.FamilyName, entry.GivenName);
                        row.BirthDate = FormDate(entry.BirthDate);
                        row.Exam = ExamName(entry.ExamType);
                        row.LastExam = entry.LastExamOn.Length == 0 ? FirstAttempt : FormDate(entry.LastExamOn);
                        row.Result = ResultName(entry.Result);
                    }

                    page.Rows.Add(row);
                }

                var hasResults = entries.Any(entry => entry.Result != ExamResults.Pending);
                var single = new ExamSessionRecord { Lists = new List<ExamSessionList> { list } };
                foreach (var tally in ExamSessionRules.Tally(single))
                {
                    var total = tally.ExamType == "total";
                    page.Tally.Add(new ExamListTallyRow
                    {
                        Label = total ? "مجموع" : TallyName(tally.ExamType),
                        IsTotal = total,
                        ExaminedMen = Count(tally.ExaminedMen),
                        ExaminedWomen = Count(tally.ExaminedWomen),
                        PassedMen = hasResults ? Count(tally.PassedMen) : "",
                        PassedWomen = hasResults ? Count(tally.PassedWomen) : ""
                    });
                }

                form.Pages.Add(page);
            }

            return form;
        }

        /// <summary>
        /// Practical lessons and practical exams in date order. Lessons before the manoeuvres exam was passed
        /// are manoeuvres lessons, later ones circulation lessons; each kind is numbered on its own.
        /// With <paramref name="fillHistory"/> off (the school writes the card by hand) the table and the
        /// instructor line stay empty, and the lessons and exams are not even looked at.
        /// </summary>
        public static TrainingCardForm TrainingCard(SchoolHeading school, CandidateFile file, EnrolmentRecord enrolment,
            IReadOnlyList<LessonRecord> lessons, IReadOnlyList<ExamRecord> exams, bool fillHistory = true)
        {
            var wilaya = Wilayas.Arabic(school.Wilaya);
            var form = new TrainingCardForm
            {
                School = wilaya.Length > 0 ? school.Name + " — ولاية " + wilaya : school.Name,
                Name = PersonName(file.ArabicFamilyName, file.ArabicGivenName, file.FamilyName, file.GivenName),
                BirthDate = BirthLine(file.BirthDate, file.BirthPlace),
                Address = string.Join("، ", new[] { file.AddressLine, file.Commune }.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part.Trim())),
                RegisteredOn = FormDate(SchoolRegisteredOn(file, enrolment)),
                DelegationFiledOn = FormDate(enrolment.DelegationFiledOn),
                DelegationNumber = enrolment.DelegationFileNumber
            };

            if (fillHistory)
            {
                FillHistory(form, enrolment, lessons, exams);
            }

            while (form.Rows.Count < TrainingCardForm.MinimumRows)
            {
                form.Rows.Add(new TrainingCardRow());
            }

            return form;
        }

        /// <summary>The lessons and exams of the enrolment as card rows, and the instructor who taught most of them.</summary>
        private static void FillHistory(TrainingCardForm form, EnrolmentRecord enrolment, IReadOnlyList<LessonRecord> lessons, IReadOnlyList<ExamRecord> exams)
        {
            var manoeuvresPassed = exams
                .Where(exam => exam.ExamType == ExamTypes.Manoeuvres && exam.Result == ExamResults.Passed)
                .Select(exam => exam.ExamOn)
                .OrderBy(day => day, StringComparer.Ordinal)
                .FirstOrDefault() ?? "";
            var taught = lessons
                .Where(lesson => lesson.EnrolmentId == enrolment.Id && lesson.LessonType == LessonTypes.Practical && lesson.Status == LessonStatuses.Completed)
                .OrderBy(lesson => lesson.StartsAt, StringComparer.Ordinal)
                .ToList();
            var lines = new List<KeyValuePair<string, TrainingCardRow>>();
            var counts = new Dictionary<string, int> { { ExamTypes.Manoeuvres, 0 }, { ExamTypes.Circulation, 0 } };
            foreach (var lesson in taught)
            {
                var day = Day(lesson.StartsAt);
                var kind = manoeuvresPassed.Length == 0 || string.CompareOrdinal(day, manoeuvresPassed) < 0 ? ExamTypes.Manoeuvres : ExamTypes.Circulation;
                counts[kind]++;
                lines.Add(new KeyValuePair<string, TrainingCardRow>(day + "T1", new TrainingCardRow
                {
                    Date = FormDate(day),
                    Session = TallyName(kind) + " — حصة " + counts[kind].ToString(CultureInfo.InvariantCulture) + " (" + Duration(lesson.DurationMinutes) + ")"
                }));
            }

            foreach (var exam in exams.Where(exam => exam.ExamType != ExamTypes.Code && exam.Result != ExamResults.Cancelled))
            {
                lines.Add(new KeyValuePair<string, TrainingCardRow>(Day(exam.ExamOn) + "T2", new TrainingCardRow
                {
                    Date = FormDate(exam.ExamOn),
                    Session = "امتحان " + ExamName(exam.ExamType),
                    Remark = ResultName(exam.Result)
                }));
            }

            form.Rows = lines.OrderBy(line => line.Key, StringComparer.Ordinal).Select(line => line.Value).ToList();
            form.Instructor = taught
                .GroupBy(lesson => (lesson.InstructorFamilyName + " " + lesson.InstructorGivenName).Trim())
                .Where(group => group.Key.Length > 0)
                .OrderByDescending(group => group.Count())
                .Select(group => group.Key)
                .FirstOrDefault() ?? "";
        }

        /// <summary>
        /// The "registered at the school" date: the one the manager typed, else the day the candidate's file
        /// was created, else (a file without that date) the day the enrolment was opened.
        /// </summary>
        public static string SchoolRegisteredOn(CandidateFile file, EnrolmentRecord enrolment)
        {
            if (!string.IsNullOrWhiteSpace(enrolment.SchoolRegisteredOn))
            {
                return enrolment.SchoolRegisteredOn;
            }

            return !string.IsNullOrWhiteSpace(file.CreatedOn) ? file.CreatedOn : enrolment.RegisteredOn;
        }

        /// <summary>yyyy-MM-dd (or a timestamp) → yyyy/MM/dd, as written on the official forms.</summary>
        public static string FormDate(string iso)
        {
            var day = Day(iso);
            return DateTime.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? date.ToString("yyyy'/'MM'/'dd", CultureInfo.InvariantCulture)
                : day;
        }

        /// <summary>"2004/02/02 بالشلف": the place in Arabic when it is a wilaya, with "ب" before an Arabic name.</summary>
        public static string BirthLine(string birthDate, string birthPlace)
        {
            var date = FormDate(birthDate);
            var place = Wilayas.Arabic(birthPlace);
            if (place.Length == 0)
            {
                return date;
            }

            var arabic = place.Any(character => character >= '\u0600' && character <= '\u06FF');
            return (date + (arabic ? " ب" + place : " — " + place)).Trim();
        }

        public static string ExamName(string examType)
        {
            switch (examType)
            {
                case ExamTypes.Code:
                    return "قانون المرور";
                case ExamTypes.Manoeuvres:
                    return "المناورات";
                case ExamTypes.Circulation:
                    return "السياقة";
                default:
                    return examType;
            }
        }

        /// <summary>Results as the inspector writes them; nothing while pending.</summary>
        public static string ResultName(string result)
        {
            switch (result)
            {
                case ExamResults.Passed:
                    return "ناجح";
                case ExamResults.Failed:
                    return "راسب";
                case ExamResults.Absent:
                    return "غائب";
                default:
                    return "";
            }
        }

        private static string TallyName(string examType)
        {
            switch (examType)
            {
                case ExamTypes.Code:
                    return "قانون المرور";
                case ExamTypes.Manoeuvres:
                    return "مناورات";
                case ExamTypes.Circulation:
                    return "سياقة";
                default:
                    return examType;
            }
        }

        /// <summary>Family name first, as on the forms (اللقب والإسم); the Arabic name when the file has one.</summary>
        private static string PersonName(string arabicFamily, string arabicGiven, string family, string given)
        {
            var arabic = ((arabicFamily ?? "") + " " + (arabicGiven ?? "")).Trim();
            return arabic.Length > 0 ? arabic : ((family ?? "") + " " + (given ?? "")).Trim();
        }

        private static string Duration(int minutes)
        {
            if (minutes > 0 && minutes % 60 == 0)
            {
                var hours = minutes / 60;
                return hours == 1 ? "ساعة" : hours == 2 ? "ساعتان" : hours.ToString(CultureInfo.InvariantCulture) + " ساعات";
            }

            return minutes.ToString(CultureInfo.InvariantCulture) + " دقيقة";
        }

        private static string Count(int value)
        {
            return value.ToString("00", CultureInfo.InvariantCulture);
        }

        private static string Day(string value)
        {
            var text = value ?? "";
            return text.Length >= 10 ? text.Substring(0, 10) : text;
        }
    }

    /// <summary>Arabic names of the wilayas, so a wilaya typed in French ("Chlef", "02") prints in Arabic on the forms.</summary>
    public static class Wilayas
    {
        private static readonly string[][] Names =
        {
            new[] { "Adrar", "أدرار" }, new[] { "Chlef", "الشلف" }, new[] { "Laghouat", "الأغواط" }, new[] { "Oum El Bouaghi", "أم البواقي" },
            new[] { "Batna", "باتنة" }, new[] { "Bejaia", "بجاية" }, new[] { "Biskra", "بسكرة" }, new[] { "Bechar", "بشار" },
            new[] { "Blida", "البليدة" }, new[] { "Bouira", "البويرة" }, new[] { "Tamanrasset", "تمنراست" }, new[] { "Tebessa", "تبسة" },
            new[] { "Tlemcen", "تلمسان" }, new[] { "Tiaret", "تيارت" }, new[] { "Tizi Ouzou", "تيزي وزو" }, new[] { "Alger", "الجزائر" },
            new[] { "Djelfa", "الجلفة" }, new[] { "Jijel", "جيجل" }, new[] { "Setif", "سطيف" }, new[] { "Saida", "سعيدة" },
            new[] { "Skikda", "سكيكدة" }, new[] { "Sidi Bel Abbes", "سيدي بلعباس" }, new[] { "Annaba", "عنابة" }, new[] { "Guelma", "قالمة" },
            new[] { "Constantine", "قسنطينة" }, new[] { "Medea", "المدية" }, new[] { "Mostaganem", "مستغانم" }, new[] { "M'Sila", "المسيلة" },
            new[] { "Mascara", "معسكر" }, new[] { "Ouargla", "ورقلة" }, new[] { "Oran", "وهران" }, new[] { "El Bayadh", "البيض" },
            new[] { "Illizi", "إليزي" }, new[] { "Bordj Bou Arreridj", "برج بوعريريج" }, new[] { "Boumerdes", "بومرداس" }, new[] { "El Tarf", "الطارف" },
            new[] { "Tindouf", "تندوف" }, new[] { "Tissemsilt", "تيسمسيلت" }, new[] { "El Oued", "الوادي" }, new[] { "Khenchela", "خنشلة" },
            new[] { "Souk Ahras", "سوق أهراس" }, new[] { "Tipaza", "تيبازة" }, new[] { "Mila", "ميلة" }, new[] { "Ain Defla", "عين الدفلى" },
            new[] { "Naama", "النعامة" }, new[] { "Ain Temouchent", "عين تموشنت" }, new[] { "Ghardaia", "غرداية" }, new[] { "Relizane", "غليزان" },
            new[] { "Timimoun", "تيميمون" }, new[] { "Bordj Badji Mokhtar", "برج باجي مختار" }, new[] { "Ouled Djellal", "أولاد جلال" }, new[] { "Beni Abbes", "بني عباس" },
            new[] { "In Salah", "عين صالح" }, new[] { "In Guezzam", "عين قزام" }, new[] { "Touggourt", "تقرت" }, new[] { "Djanet", "جانت" },
            new[] { "El M'Ghair", "المغير" }, new[] { "El Meniaa", "المنيعة" }
        };

        /// <summary>The Arabic name for a French name or a wilaya number (1–58); anything else is returned as typed.</summary>
        public static string Arabic(string wilaya)
        {
            var typed = (wilaya ?? "").Trim();
            if (typed.Length == 0)
            {
                return "";
            }

            if (int.TryParse(typed, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= 1 && number <= Names.Length)
            {
                return Names[number - 1][1];
            }

            var key = Key(typed);
            foreach (var name in Names)
            {
                if (Key(name[0]) == key)
                {
                    return name[1];
                }
            }

            return typed;
        }

        /// <summary>Lower case, no accents, no spaces, dashes or apostrophes: "Aïn-Témouchent" = "ain temouchent".</summary>
        private static string Key(string value)
        {
            var builder = new StringBuilder();
            foreach (var character in value.Normalize(NormalizationForm.FormD))
            {
                if (char.IsLetterOrDigit(character) && CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(char.ToLowerInvariant(character));
                }
            }

            var key = builder.ToString();
            return key == "algiers" ? "alger" : key;
        }
    }
}
