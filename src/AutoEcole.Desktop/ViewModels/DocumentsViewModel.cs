using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>
    /// The Documents screen, as on its mockup: the documents grouped by what they are for, then numbered steps that
    /// depend on the document (a candidate and a payment, a day, or nothing), the document's own language, and a small
    /// preview of the page. Printing and the PDF number a receipt the first time; the preview never does.
    /// </summary>
    public sealed class DocumentsViewModel : ObservableObject
    {
        private const string CandidateGroup = "candidate";
        private const string DayGroup = "day";
        private const string ExamGroup = "exams";

        private static readonly (string Group, string[] Kinds)[] Catalogue =
        {
            (CandidateGroup, new[] { DocumentKinds.Receipt, DocumentKinds.Statement, DocumentKinds.Registration, DocumentKinds.Information, DocumentKinds.Progress }),
            (DayGroup, new[] { DocumentKinds.Attendance, DocumentKinds.InstructorSchedule, DocumentKinds.VehicleSchedule }),
            (ExamGroup, new[] { DocumentKinds.ExamPreparation })
        };

        private readonly Dictionary<string, TextCatalog> _catalogs = new Dictionary<string, TextCatalog>();
        private readonly LedgerEditor _ledger;
        private readonly OfficeEditor _office;
        private readonly Func<Guid?> _currentUser;
        private readonly Func<string> _userName;
        private IReadOnlyList<EnrolmentOption> _enrolments = Array.Empty<EnrolmentOption>();
        private Dictionary<string, long> _balances = new Dictionary<string, long>();
        private IReadOnlyList<LedgerRow> _payments = Array.Empty<LedgerRow>();
        private SchoolHeading _school = new SchoolHeading();
        private string _kind = DocumentKinds.Receipt;
        private string _search = "";
        private string _enrolmentId = "";
        private string _paymentId = "";
        private string _date = "";
        private string _language = "fr";
        private string _error = "";

        public DocumentsViewModel(Localizer localizer, LedgerEditor ledger, OfficeEditor office, Func<Guid?> currentUser, Func<string> userName)
        {
            L = localizer;
            _ledger = ledger;
            _office = office;
            _currentUser = currentUser;
            _userName = userName;
            const string allowed = Permissions.DocumentsWrite + "|" + Permissions.FinanceRead;
            PrintCommand = Gate.Command(allowed, () => Produce(DocumentAction.Print));
            PdfCommand = Gate.Command(allowed, () => Produce(DocumentAction.Pdf));
            PreviewCommand = Gate.Command(allowed, () => Produce(DocumentAction.Preview));
            FrenchCommand = new RelayCommand(() => SetLanguage("fr"));
            ArabicCommand = new RelayCommand(() => SetLanguage("ar"));
            OpenExamsCommand = new RelayCommand(() => OpenExamsRequested?.Invoke(this, EventArgs.Empty));
        }

        /// <summary>A document to print, save as PDF or preview.</summary>
        public event EventHandler<DocumentRequest>? DocumentReady;

        public event EventHandler? OpenExamsRequested;

        public Localizer L { get; }

        public RelayCommand PrintCommand { get; }

        public RelayCommand PdfCommand { get; }

        public RelayCommand PreviewCommand { get; }

        public RelayCommand FrenchCommand { get; }

        public RelayCommand ArabicCommand { get; }

        public RelayCommand OpenExamsCommand { get; }

        public ObservableCollection<DocumentGroupViewModel> Groups { get; } = new ObservableCollection<DocumentGroupViewModel>();

        public ObservableCollection<PersonChoiceViewModel> People { get; } = new ObservableCollection<PersonChoiceViewModel>();

        public ObservableCollection<PaymentChoiceViewModel> Payments { get; } = new ObservableCollection<PaymentChoiceViewModel>();

        public string GroupCaption => Upper(L["docs.group." + GroupOf(_kind)]);

        public string KindName => Upper(L["docs.kind." + _kind]);

        public bool ForCandidate => GroupOf(_kind) == CandidateGroup;

        public bool ForDay => GroupOf(_kind) == DayGroup;

        public bool ForExams => GroupOf(_kind) == ExamGroup;

        public bool IsReceipt => _kind == DocumentKinds.Receipt;

        public bool HasNoPeople => ForCandidate && People.Count == 0;

        public bool HasNoPayments => IsReceipt && _enrolmentId.Length > 0 && Payments.Count == 0;

        public string CandidateStep => L.Format("docs.step", 1, Upper(L["docs.candidate"]));

        public string PaymentStep => L.Format("docs.step", 2, Upper(L["docs.payment"]));

        public string DayStep => L.Format("docs.step", 1, Upper(L["docs.day"]));

        public string LanguageStep => L.Format("docs.step", ForCandidate ? (IsReceipt ? 3 : 2) : ForDay ? 2 : 1, Upper(L["docs.language"]));

        public string DayNote => ForDay ? L["docs.dayNote." + _kind] : "";

        public string Search
        {
            get => _search;
            set
            {
                if (SetProperty(ref _search, value ?? ""))
                {
                    BuildPeople();
                }
            }
        }

        public string Date
        {
            get => _date;
            set
            {
                if (SetProperty(ref _date, value ?? ""))
                {
                    RaisePreview();
                }
            }
        }

        public bool IsFrench => _language != "ar";

        public bool IsArabic => _language == "ar";

        public string Error
        {
            get => _error;
            private set
            {
                if (SetProperty(ref _error, value ?? ""))
                {
                    OnPropertyChanged(nameof(HasError));
                }
            }
        }

        public bool HasError => _error.Length > 0;

        // ---- The small preview of the page ----

        public FlowDirection PageDirection => IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        public string SchoolName => _school.Name;

        public string SchoolLine => string.Join(" · ", new[] { _school.ApprovalNumber.Length > 0 ? Text("pdf.approval") + " " + _school.ApprovalNumber : "", _school.Commune }
            .Where(part => part.Length > 0));

        public string DocTitle => IsArabic ? Text("doc." + _kind) : Text("doc." + _kind).ToUpper(CultureInfo.GetCultureInfo("fr-FR"));

        public string DocSub
        {
            get
            {
                if (IsReceipt)
                {
                    var payment = Payment();
                    return payment == null ? "" : payment.ReceiptNumber.Length > 0 ? Text("doc.number") + " " + payment.ReceiptNumber : Text("docs.page.unnumbered");
                }

                if (ForCandidate)
                {
                    var person = Person();
                    return person == null ? "" : Name(person, IsArabic) + " · " + person.PublicCode;
                }

                if (ForDay)
                {
                    return _date;
                }

                return DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            }
        }

        public bool ShowsReceiptPage => IsReceipt && Payment() != null;

        public bool ShowsTablePage => !IsReceipt;

        public string LabelCandidate => Text("doc.candidate");

        public string LabelEnrolment => Text("doc.enrolment");

        public string LabelMethod => Text("doc.method");

        public string LabelSigned => Text("docs.page.signature");

        public string PersonName
        {
            get
            {
                var person = Person();
                return person == null ? "" : Name(person, IsArabic);
            }
        }

        public string PersonEnrolment
        {
            get
            {
                var person = Person();
                return person == null ? "" : person.PublicCode + " · " + person.CategoryCode;
            }
        }

        public string MethodText
        {
            get
            {
                var payment = Payment();
                return payment == null ? "" : IsArabic ? payment.MethodLabelAr : payment.MethodLabelFr;
            }
        }

        public string ReceiptAmount
        {
            get
            {
                var payment = Payment();
                return payment == null ? "" : LedgerRules.FormatDinars(payment.AmountMinor) + (IsArabic ? " دج" : " DA");
            }
        }

        public string AmountWordsText
        {
            get
            {
                var payment = Payment();
                return payment == null ? "" : AmountWords.For(payment.AmountMinor, _language);
            }
        }

        /// <summary>What printing does to this document: a receipt's number, where the PDF goes.</summary>
        public string PrintNote
        {
            get
            {
                if (IsReceipt)
                {
                    var payment = Payment();
                    if (payment == null)
                    {
                        return L["docs.note.pickPayment"];
                    }

                    return payment.ReceiptNumber.Length > 0
                        ? L.Format("docs.note.reprint", payment.ReceiptNumber)
                        : L["docs.note.firstReceipt"];
                }

                return L["docs.note.pdf"];
            }
        }

        /// <summary>Opens on the receipt, in the language of the interface.</summary>
        public void Show()
        {
            _school = _office.School();
            _enrolments = _ledger.OpenEnrolments();
            _balances = _ledger.OpenBalances().GroupBy(balance => balance.EnrolmentId).ToDictionary(group => group.Key, group => group.Sum(balance => balance.BalanceMinor));
            _language = L.Language == "ar" ? "ar" : "fr";
            _date = DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            _search = "";
            Error = "";
            if (!Allowed(_kind))
            {
                _kind = Catalogue.SelectMany(entry => entry.Kinds).FirstOrDefault(Allowed) ?? DocumentKinds.Registration;
            }

            if (_enrolments.All(option => option.Id != _enrolmentId))
            {
                _enrolmentId = _enrolments.Count > 0 ? _enrolments[0].Id : "";
            }

            BuildGroups();
            BuildPeople();
            LoadPayments();
            OnPropertyChanged(nameof(Search));
            OnPropertyChanged(nameof(Date));
            RaiseAll();
        }

        /// <summary>Opens on one document of one enrolment (from elsewhere in the app).</summary>
        public void ShowFor(string kind, string enrolmentId)
        {
            Show();
            if (_enrolments.Any(option => option.Id == enrolmentId))
            {
                _enrolmentId = enrolmentId;
            }

            SetKind(kind);
        }

        public void Relabel()
        {
            BuildGroups();
            BuildPeople();
            BuildPayments();
            RaiseAll();
        }

        private void SetKind(string kind)
        {
            _kind = kind;
            Error = "";
            BuildGroups();
            BuildPeople();
            LoadPayments();
            RaiseAll();
        }

        private void SetLanguage(string language)
        {
            _language = language;
            RaiseAll();
        }

        private void BuildGroups()
        {
            Groups.Clear();
            foreach (var (group, kinds) in Catalogue)
            {
                var items = new List<DocumentKindViewModel>();
                foreach (var kind in kinds.Where(Allowed))
                {
                    var choice = kind;
                    items.Add(new DocumentKindViewModel(L["docs.kind." + kind], L["docs.hint." + kind], kind == _kind, new RelayCommand(() => SetKind(choice))));
                }

                if (items.Count > 0)
                {
                    Groups.Add(new DocumentGroupViewModel(Upper(L["docs.group." + group]), items));
                }
            }
        }

        /// <summary>A receipt and a statement show money: they are for the roles that see the cash.</summary>
        private static bool Allowed(string kind)
        {
            return kind == DocumentKinds.Receipt || kind == DocumentKinds.Statement
                ? Gate.Allows(Permissions.FinanceRead)
                : Gate.Allows(Permissions.CandidatesRead);
        }

        private void BuildPeople()
        {
            People.Clear();
            var search = _search.Trim();
            var arabic = L.Language == "ar";
            var matches = _enrolments.Where(option => search.Length == 0
                || new[] { option.FamilyName + " " + option.GivenName, option.GivenName + " " + option.FamilyName, option.ArabicFamilyName + " " + option.ArabicGivenName, option.PublicCode }
                    .Any(value => value.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0))
                .ToList();

            // The chosen one stays in the list while it matches; the list shows a handful.
            var shown = matches.Where(option => option.Id == _enrolmentId).Concat(matches.Where(option => option.Id != _enrolmentId)).Take(6).ToList();
            if (search.Length > 0 && matches.Count > 0 && matches.All(option => option.Id != _enrolmentId))
            {
                PickPerson(matches[0].Id, false);
            }

            foreach (var option in shown.OrderBy(option => option.FamilyName).ThenBy(option => option.GivenName))
            {
                var id = option.Id;
                _balances.TryGetValue(id, out var balance);
                People.Add(new PersonChoiceViewModel(
                    Name(option, arabic),
                    option.PublicCode + " · " + (arabic ? option.CategoryNameAr : option.CategoryNameFr),
                    balance > 0 ? L.Format("docs.owes", Money(balance)) : "",
                    id == _enrolmentId,
                    new RelayCommand(() => PickPerson(id, true))));
            }

            OnPropertyChanged(nameof(HasNoPeople));
        }

        private void PickPerson(string enrolmentId, bool rebuild)
        {
            _enrolmentId = enrolmentId;
            Error = "";
            if (rebuild)
            {
                BuildPeople();
            }

            LoadPayments();
            RaisePreview();
        }

        private void LoadPayments()
        {
            _payments = IsReceipt && _enrolmentId.Length > 0
                ? _ledger.Entries(_enrolmentId)
                    .Where(row => row.Kind == LedgerKinds.Payment || row.Kind == LedgerKinds.Refund)
                    .OrderByDescending(row => row.OccurredOn, StringComparer.Ordinal).ThenByDescending(row => row.CreatedAt, StringComparer.Ordinal)
                    .ToList()
                : (IReadOnlyList<LedgerRow>)Array.Empty<LedgerRow>();
            if (_payments.All(row => row.Id != _paymentId))
            {
                _paymentId = _payments.Count > 0 ? _payments[0].Id : "";
            }

            BuildPayments();
        }

        private void BuildPayments()
        {
            Payments.Clear();
            foreach (var row in _payments)
            {
                var id = row.Id;
                var detail = string.Join(" · ", new[]
                {
                    FleetRules.ToDisplayDate(row.OccurredOn),
                    L.Language == "ar" ? row.MethodLabelAr : row.MethodLabelFr,
                    row.PublicCode,
                    row.Kind == LedgerKinds.Refund ? L["ledger.kind.refund"] : "",
                    row.Reversed ? L["ledger.reversed"] : ""
                }.Where(part => part.Length > 0));
                Payments.Add(new PaymentChoiceViewModel(
                    Money(row.AmountMinor),
                    detail,
                    row.ReceiptNumber.Length > 0 ? row.ReceiptNumber : L["docs.noReceipt"],
                    row.ReceiptNumber.Length > 0,
                    id == _paymentId,
                    new RelayCommand(() =>
                    {
                        _paymentId = id;
                        BuildPayments();
                        RaisePreview();
                    })));
            }

            OnPropertyChanged(nameof(HasNoPayments));
        }

        private void Produce(DocumentAction action)
        {
            var document = Build(action != DocumentAction.Preview);
            if (document == null)
            {
                return;
            }

            DocumentReady?.Invoke(this, new DocumentRequest(document, action));
            if (IsReceipt && action != DocumentAction.Preview)
            {
                // The receipt has its number now.
                LoadPayments();
                RaisePreview();
            }
        }

        private PrintableDocument? Build(bool issue)
        {
            var user = _currentUser();
            if (user == null)
            {
                return null;
            }

            var now = DateTime.Now;
            var printedAt = now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
            var today = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            try
            {
                if (ForCandidate && _enrolmentId.Length == 0)
                {
                    Error = L["ledger.required"];
                    return null;
                }

                PrintableDocument document;
                switch (_kind)
                {
                    case DocumentKinds.Receipt:
                        if (_paymentId.Length == 0)
                        {
                            Error = L["docs.note.pickPayment"];
                            return null;
                        }

                        document = issue
                            ? _office.IssueReceipt(_paymentId, _language, user.Value, now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture))
                            : _office.PreviewReceipt(_paymentId, _language);
                        break;
                    case DocumentKinds.Statement:
                        document = _office.Statement(_enrolmentId, _language, _userName(), printedAt);
                        break;
                    case DocumentKinds.Registration:
                        document = _office.Registration(_enrolmentId, _language);
                        break;
                    case DocumentKinds.Information:
                        document = _office.Information(_enrolmentId, _language);
                        break;
                    case DocumentKinds.Progress:
                        document = _office.Progress(_enrolmentId, _language, today, printedAt);
                        break;
                    case DocumentKinds.ExamPreparation:
                        document = _office.ExamPreparation(today, _language);
                        break;
                    default:
                        if (!DateTime.TryParseExact(_date.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                        {
                            Error = L["lesson.date"];
                            return null;
                        }

                        var day = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                        document = _kind == DocumentKinds.Attendance ? _office.Attendance(day, _language)
                            : _kind == DocumentKinds.InstructorSchedule ? _office.InstructorSchedule(day, _language)
                            : _office.VehicleSchedule(day, _language);
                        break;
                }

                Error = "";
                return document;
            }
            catch (InvalidOperationException exception) when (exception.Message.StartsWith("doc.", StringComparison.Ordinal))
            {
                Error = L[exception.Message];
                return null;
            }
        }

        // ---- Helpers ----

        private EnrolmentOption? Person()
        {
            return _enrolments.FirstOrDefault(option => option.Id == _enrolmentId);
        }

        private LedgerRow? Payment()
        {
            return _payments.FirstOrDefault(row => row.Id == _paymentId);
        }

        private static string GroupOf(string kind)
        {
            return Catalogue.First(entry => entry.Kinds.Contains(kind)).Group;
        }

        private static string Name(EnrolmentOption option, bool arabic)
        {
            return arabic && option.ArabicFamilyName.Length > 0
                ? option.ArabicFamilyName + " " + option.ArabicGivenName
                : option.FamilyName.ToUpperInvariant() + " " + option.GivenName;
        }

        /// <summary>A caption in the document's language (the preview shows the page as it will print).</summary>
        private string Text(string key)
        {
            if (!_catalogs.TryGetValue(_language, out var catalog))
            {
                catalog = TextCatalog.Load(_language);
                _catalogs[_language] = catalog;
            }

            return catalog.Get(key);
        }

        private string Money(long minor)
        {
            var text = LedgerRules.FormatDinars(minor);
            return (text.EndsWith(",00", StringComparison.Ordinal) ? text.Substring(0, text.Length - 3) : text) + " " + L["ledger.currency"];
        }

        private string Upper(string text)
        {
            return L.Language == "ar" ? text : text.ToUpper(CultureInfo.GetCultureInfo("fr-FR"));
        }

        private void RaisePreview()
        {
            foreach (var name in new[]
            {
                nameof(DocSub), nameof(ShowsReceiptPage), nameof(PersonName), nameof(PersonEnrolment), nameof(MethodText), nameof(ReceiptAmount),
                nameof(AmountWordsText), nameof(PrintNote), nameof(HasNoPayments)
            })
            {
                OnPropertyChanged(name);
            }
        }

        private void RaiseAll()
        {
            foreach (var name in new[]
            {
                nameof(GroupCaption), nameof(KindName), nameof(ForCandidate), nameof(ForDay), nameof(ForExams), nameof(IsReceipt), nameof(HasNoPeople),
                nameof(CandidateStep), nameof(PaymentStep), nameof(DayStep), nameof(LanguageStep), nameof(DayNote), nameof(IsFrench), nameof(IsArabic),
                nameof(PageDirection), nameof(SchoolName), nameof(SchoolLine), nameof(DocTitle), nameof(ShowsTablePage),
                nameof(LabelCandidate), nameof(LabelEnrolment), nameof(LabelMethod), nameof(LabelSigned)
            })
            {
                OnPropertyChanged(name);
            }

            RaisePreview();
        }
    }

    public enum DocumentAction
    {
        Print,
        Pdf,
        Preview
    }

    public sealed class DocumentRequest
    {
        public DocumentRequest(PrintableDocument document, DocumentAction action)
        {
            Document = document;
            Action = action;
        }

        public PrintableDocument Document { get; }

        public DocumentAction Action { get; }
    }

    public sealed class DocumentGroupViewModel
    {
        public DocumentGroupViewModel(string label, IReadOnlyList<DocumentKindViewModel> items)
        {
            Label = label;
            Items = items;
        }

        public string Label { get; }

        public IReadOnlyList<DocumentKindViewModel> Items { get; }
    }

    public sealed class DocumentKindViewModel
    {
        public DocumentKindViewModel(string name, string hint, bool isSelected, RelayCommand command)
        {
            Name = name;
            Hint = hint;
            IsSelected = isSelected;
            Command = command;
        }

        public string Name { get; }

        public string Hint { get; }

        public bool IsSelected { get; }

        public RelayCommand Command { get; }
    }

    public sealed class PersonChoiceViewModel
    {
        public PersonChoiceViewModel(string name, string code, string balance, bool isSelected, RelayCommand command)
        {
            Name = name;
            Code = code;
            Balance = balance;
            IsSelected = isSelected;
            Command = command;
        }

        public string Name { get; }

        public string Code { get; }

        public string Balance { get; }

        public bool IsSelected { get; }

        public RelayCommand Command { get; }
    }

    public sealed class PaymentChoiceViewModel
    {
        public PaymentChoiceViewModel(string amount, string detail, string tag, bool hasReceipt, bool isSelected, RelayCommand command)
        {
            Amount = amount;
            Detail = detail;
            Tag = tag;
            HasReceipt = hasReceipt;
            IsSelected = isSelected;
            Command = command;
        }

        public string Amount { get; }

        public string Detail { get; }

        /// <summary>REC-418, or "Sans reçu".</summary>
        public string Tag { get; }

        public bool HasReceipt { get; }

        public bool IsSelected { get; }

        public RelayCommand Command { get; }
    }
}
