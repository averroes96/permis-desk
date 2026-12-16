using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Threading;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>
    /// The Caisse, as on its mockup: the money of the day or the week (in total and by method), what all candidates still
    /// owe, the journal of every line with its filters, the oldest unpaid balances, a dialog to post a payment, a charge, a
    /// discount or a refund, and a confirmation, with its reason, to reverse a line. Nothing is ever deleted.
    /// </summary>
    public sealed class CaisseViewModel : ObservableObject
    {
        public const string Today = "today";
        public const string Week = "week";

        private const string All = "all";
        private const string PaymentsFilter = "payments";
        private const string ChargesFilter = "charges";
        private const string ReversalsFilter = "reversals";

        private readonly LedgerEditor _ledger;
        private readonly Func<Guid?> _currentUser;
        private readonly DispatcherTimer _toastTimer;
        private IReadOnlyList<LedgerRow> _journal = Array.Empty<LedgerRow>();
        private IReadOnlyList<OpenBalance> _balances = Array.Empty<OpenBalance>();
        private bool _loaded;
        private IReadOnlyList<EnrolmentOption> _enrolments = Array.Empty<EnrolmentOption>();
        private IReadOnlyList<PaymentMethodOption> _methods = Array.Empty<PaymentMethodOption>();
        private string _period = Today;
        private string _filter = All;
        private string _search = "";
        private string _toast = "";

        // The dialog
        private bool _payOpen;
        private string _kind = LedgerKinds.Payment;
        private string _enrolmentId = "";
        private string _amount = "";
        private string _date = "";
        private string _methodId = "";
        private string _reference = "";
        private string _chargeCode = ChargeCodes.TheoryTraining;
        private ProgrammePrices _prices = new ProgrammePrices();
        private string _notes = "";
        private bool _printReceipt = true;
        private string _error = "";
        private AccountTotals _totals = new AccountTotals();

        // The reversal
        private LedgerRow? _reversing;
        private string _reason = "";
        private string _reverseError = "";

        public CaisseViewModel(Localizer localizer, LedgerEditor ledger, Func<Guid?> currentUser)
        {
            L = localizer;
            _ledger = ledger;
            _currentUser = currentUser;
            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _toastTimer.Tick += (sender, args) =>
            {
                _toastTimer.Stop();
                Toast = "";
            };
            TodayCommand = new RelayCommand(() => SetPeriod(Today));
            WeekCommand = new RelayCommand(() => SetPeriod(Week));
            PrintJournalCommand = Gate.Command(Permissions.FinanceRead, () => JournalPrintRequested?.Invoke(this, new JournalRequest(From, To)));
            PayCommand = Gate.Command(Permissions.FinanceWrite, () => OpenPay(""));
            SaveCommand = Gate.Command(Permissions.FinanceWrite, Save);
            CancelCommand = new RelayCommand(() => IsPayOpen = false);
            ConfirmReverseCommand = Gate.Command(Permissions.FinanceReverse, ConfirmReverse);
            CancelReverseCommand = new RelayCommand(() => SetReversing(null));
        }

        /// <summary>A receipt to issue or reprint; carries the transaction id.</summary>
        public event EventHandler<string>? ReceiptRequested;

        public event EventHandler<JournalRequest>? JournalPrintRequested;

        /// <summary>Carries the candidate id.</summary>
        public event EventHandler<string>? OpenCandidateRequested;

        public Localizer L { get; }

        public RelayCommand TodayCommand { get; }

        public RelayCommand WeekCommand { get; }

        public RelayCommand PrintJournalCommand { get; }

        public RelayCommand PayCommand { get; }

        public RelayCommand SaveCommand { get; }

        public RelayCommand CancelCommand { get; }

        public RelayCommand ConfirmReverseCommand { get; }

        public RelayCommand CancelReverseCommand { get; }

        public DateTime From => _period == Week ? WeekStart(DateTime.Today) : DateTime.Today;

        public DateTime To => _period == Week ? WeekStart(DateTime.Today).AddDays(6) : DateTime.Today;

        public bool IsToday => _period == Today;

        public bool IsWeek => _period == Week;

        /// <summary>"MERCREDI 16 DÉCEMBRE 2026", or "SEMAINE DU 14 AU 20 DÉCEMBRE 2026".</summary>
        public string Caption { get; private set; } = "";

        public string TakenCaption { get; private set; } = "";

        public string TakenText { get; private set; } = "";

        public string TakenDetail { get; private set; } = "";

        public ObservableCollection<MethodTotalViewModel> MethodTotals { get; } = new ObservableCollection<MethodTotalViewModel>();

        public bool HasNoCash => MethodTotals.Count == 0;

        public string OwedText { get; private set; } = "";

        public string OwedDetail { get; private set; } = "";

        public string LateText { get; private set; } = "";

        public bool HasLate => Late.Count > 0;

        public ObservableCollection<FilterViewModel> Filters { get; } = new ObservableCollection<FilterViewModel>();

        public ObservableCollection<CaisseRowViewModel> Rows { get; } = new ObservableCollection<CaisseRowViewModel>();

        public bool HasNoRows => Rows.Count == 0;

        public string RowCountText { get; private set; } = "";

        public string TotalText { get; private set; } = "";

        public ObservableCollection<LateBalanceViewModel> Late { get; } = new ObservableCollection<LateBalanceViewModel>();

        public string AllBalancesText { get; private set; } = "";

        /// <summary>Name, EN-…, TR-… or REC-…: filters the journal as it is typed.</summary>
        public string Search
        {
            get => _search;
            set
            {
                if (SetProperty(ref _search, value ?? ""))
                {
                    BuildRows();
                }
            }
        }

        public string Toast
        {
            get => _toast;
            private set
            {
                if (SetProperty(ref _toast, value ?? ""))
                {
                    OnPropertyChanged(nameof(HasToast));
                }
            }
        }

        public bool HasToast => _toast.Length > 0;

        /// <summary>Opens on today.</summary>
        public void Show()
        {
            _period = Today;
            _filter = All;
            _search = "";
            OnPropertyChanged(nameof(Search));
            IsPayOpen = false;
            SetReversing(null);
            Refresh();
        }

        /// <summary>The language changed: the same lines, relabelled, without reading the database again.</summary>
        public void Relabel()
        {
            if (_loaded)
            {
                Build();
            }
        }

        public void Refresh()
        {
            _journal = _ledger.Journal(From, To);
            _balances = _ledger.OpenBalances();
            _loaded = true;
            Build();
        }

        private void Build()
        {
            var culture = Culture();
            Caption = Upper(_period == Week
                ? L.Format("caisse.week", From.Day, To.ToString("d MMMM yyyy", culture))
                : DateTime.Today.ToString("dddd d MMMM yyyy", culture));

            var arabic = L.Language == "ar";
            var summary = LedgerRules.Summarize(_journal, arabic);
            TakenCaption = Upper(_period == Week ? L["caisse.takenWeek"] : L["caisse.takenToday"]);
            TakenText = Money(summary.TakenMinor);
            var parts = new List<string> { L.Format(summary.Payments == 1 ? "caisse.paymentOne" : "caisse.payments", summary.Payments) };
            if (summary.Refunds > 0)
            {
                parts.Add(L.Format(summary.Refunds == 1 ? "caisse.refundOne" : "caisse.refunds", summary.Refunds));
            }

            if (summary.Reversed > 0)
            {
                parts.Add(L.Format("caisse.reversedCount", summary.Reversed));
            }

            TakenDetail = string.Join(" · ", parts);
            MethodTotals.Clear();
            foreach (var method in summary.ByMethod)
            {
                MethodTotals.Add(new MethodTotalViewModel(method.Key, Money(method.Value)));
            }

            var balances = _balances;
            OwedText = Money(balances.Sum(balance => balance.BalanceMinor));
            OwedDetail = L.Format(balances.Count == 1 ? "caisse.owedOne" : "caisse.owed", balances.Count);
            var today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var late = TodayRules.Overdue(balances, today);
            LateText = L.Format(late.Count == 1 ? "caisse.lateOne" : "caisse.late", late.Count);
            Late.Clear();
            foreach (var balance in late.Take(5))
            {
                var enrolmentId = balance.EnrolmentId;
                var candidateId = balance.CandidateId;
                Late.Add(new LateBalanceViewModel(
                    balance.FamilyName.ToUpperInvariant() + " " + balance.GivenName,
                    balance.EnrolmentCode + " · " + balance.CategoryCode,
                    L.Format("caisse.lateLine", Money(balance.BalanceMinor), TodayRules.DaysBetween(balance.OwedSince, today)),
                    Gate.Command(Permissions.FinanceWrite, () => OpenPay(enrolmentId)),
                    new RelayCommand(() => OpenCandidateRequested?.Invoke(this, candidateId))));
            }

            AllBalancesText = L.Format("caisse.allBalances", balances.Count);
            BuildRows();
            foreach (var name in new[]
            {
                nameof(IsToday), nameof(IsWeek), nameof(Caption), nameof(TakenCaption), nameof(TakenText), nameof(TakenDetail), nameof(HasNoCash),
                nameof(OwedText), nameof(OwedDetail), nameof(LateText), nameof(HasLate), nameof(AllBalancesText)
            })
            {
                OnPropertyChanged(name);
            }
        }

        private void SetPeriod(string period)
        {
            _period = period;
            Refresh();
        }

        private void SetFilter(string filter)
        {
            _filter = filter;
            BuildRows();
        }

        private void BuildRows()
        {
            Filters.Clear();
            foreach (var key in new[] { All, PaymentsFilter, ChargesFilter, ReversalsFilter })
            {
                var filter = key;
                Filters.Add(new FilterViewModel(key, L["caisse.filter." + key], key == _filter, new RelayCommand(() => SetFilter(filter))));
            }

            var arabic = L.Language == "ar";
            var search = _search.Trim();
            var shown = _journal.Where(Matches).Where(row => search.Length == 0 || Contains(row, search)).ToList();
            Rows.Clear();
            foreach (var row in shown)
            {
                var id = row.Id;
                var candidateId = row.CandidateId;
                var cash = LedgerRules.CashIn(row);
                var detail = row.Kind == LedgerKinds.Charge && ChargeCodes.Known(row.ChargeCode) ? L["ledger.charge." + row.ChargeCode]
                    : row.Kind == LedgerKinds.Reversal ? L.Format("caisse.reverses", row.ReversesCode)
                    : row.Reversed ? L.Format("caisse.reversedBy", row.ReversedByCode)
                    : row.Notes;
                var name = arabic && row.ArabicFamilyName.Length > 0 ? row.ArabicFamilyName + " " + row.ArabicGivenName : row.FamilyName.ToUpperInvariant() + " " + row.GivenName;
                Rows.Add(new CaisseRowViewModel
                {
                    Code = row.PublicCode,
                    Date = DateTime.TryParseExact(row.OccurredOn, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on) ? on.ToString("dd/MM", CultureInfo.InvariantCulture) : row.OccurredOn,
                    Name = name,
                    Enrolment = row.EnrolmentCode + " · " + row.CategoryCode,
                    Kind = row.Kind,
                    KindText = Upper(L["ledger.kind." + row.Kind]),
                    Detail = detail,
                    Method = cash.HasValue ? LedgerRules.MethodOf(row, arabic) : "—",
                    Reference = row.ExternalReference,
                    Amount = cash.HasValue ? (cash.Value < 0 ? "− " : "+ ") + Money(Math.Abs(cash.Value)) : Money(row.AmountMinor),
                    AmountNote = cash.HasValue ? "" : row.Kind == LedgerKinds.Discount ? L["caisse.lessOwed"] : L["caisse.moreOwed"],
                    Tone = row.Reversed ? "reversed" : !cash.HasValue ? "owed" : cash.Value < 0 ? "out" : "in",
                    IsReversed = row.Reversed,
                    HasReceipt = row.Kind == LedgerKinds.Payment || row.Kind == LedgerKinds.Refund,
                    ReceiptTip = row.ReceiptNumber.Length > 0 ? L.Format("caisse.reprint", row.ReceiptNumber) : L["caisse.issueReceipt"],
                    CanReverse = !row.Reversed && row.Kind != LedgerKinds.Reversal,
                    ReverseTip = L.Format("caisse.reverseLine", row.PublicCode),
                    ReceiptCommand = Gate.Command(Permissions.FinanceRead, () => ReceiptRequested?.Invoke(this, id)),
                    ReverseCommand = Gate.Command(Permissions.FinanceReverse, () => SetReversing(row)),
                    OpenCommand = new RelayCommand(() => OpenCandidateRequested?.Invoke(this, candidateId))
                });
            }

            // A reversed payment and its reversal stay in the journal and cancel out in the total.
            var total = shown.Select(LedgerRules.CashIn).Where(value => value.HasValue).Sum(value => value!.Value);
            TotalText = (total < 0 ? "− " : "") + Money(Math.Abs(total));
            RowCountText = L.Format(shown.Count == 1 ? "caisse.lineOne" : "caisse.lines", shown.Count);
            foreach (var name in new[] { nameof(HasNoRows), nameof(TotalText), nameof(RowCountText) })
            {
                OnPropertyChanged(name);
            }
        }

        private bool Matches(LedgerRow row)
        {
            switch (_filter)
            {
                case PaymentsFilter:
                    return row.Kind == LedgerKinds.Payment || row.Kind == LedgerKinds.Refund;
                case ChargesFilter:
                    return row.Kind == LedgerKinds.Charge || row.Kind == LedgerKinds.Discount;
                case ReversalsFilter:
                    return row.Kind == LedgerKinds.Reversal || row.Reversed;
                default:
                    return true;
            }
        }

        private static bool Contains(LedgerRow row, string search)
        {
            return new[]
            {
                row.FamilyName + " " + row.GivenName, row.GivenName + " " + row.FamilyName, row.ArabicFamilyName + " " + row.ArabicGivenName,
                row.PublicCode, row.ReceiptNumber, row.EnrolmentCode, row.ExternalReference
            }.Any(value => value.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0);
        }

        // ---- The dialog ----

        public bool IsPayOpen
        {
            get => _payOpen;
            private set => SetProperty(ref _payOpen, value);
        }

        public string DialogTitle => Upper(L["caisse.dialog." + _kind]);

        public ObservableCollection<FilterViewModel> Kinds { get; } = new ObservableCollection<FilterViewModel>();

        public ObservableCollection<OptionViewModel> EnrolmentChoices { get; } = new ObservableCollection<OptionViewModel>();

        public ObservableCollection<FilterViewModel> MethodChoices { get; } = new ObservableCollection<FilterViewModel>();

        public ObservableCollection<OptionViewModel> ChargeChoices { get; } = new ObservableCollection<OptionViewModel>();

        /// <summary>A ComboBox writes null while its list is rebuilt: that is not a choice, so it is ignored.</summary>
        public string EnrolmentId
        {
            get => _enrolmentId;
            set
            {
                if (value != null && SetProperty(ref _enrolmentId, value))
                {
                    LoadTotals();
                }
            }
        }

        public bool HasEnrolment => _enrolmentId.Length > 0;

        public string DueText => Money(_totals.DueMinor);

        public string PaidText => Money(_totals.PaidMinor);

        public string BalanceText => Money(_totals.BalanceMinor);

        public string Amount
        {
            get => _amount;
            set
            {
                if (SetProperty(ref _amount, value ?? ""))
                {
                    OnPropertyChanged(nameof(AfterText));
                    OnPropertyChanged(nameof(HasAfter));
                }
            }
        }

        public string Date
        {
            get => _date;
            set => SetProperty(ref _date, value ?? "");
        }

        public string Reference
        {
            get => _reference;
            set => SetProperty(ref _reference, value ?? "");
        }

        public string ChargeCode
        {
            get => _chargeCode;
            set
            {
                if (value != null && SetProperty(ref _chargeCode, value))
                {
                    SuggestPrice();
                }
            }
        }

        public string Notes
        {
            get => _notes;
            set => SetProperty(ref _notes, value ?? "");
        }

        public bool PrintReceipt
        {
            get => _printReceipt;
            set => SetProperty(ref _printReceipt, value);
        }

        public bool NeedsMethod => _kind == LedgerKinds.Payment || _kind == LedgerKinds.Refund;

        /// <summary>"Programme : théorie 25 000 DA, pratique 35 000 DA", once the school has set its prices.</summary>
        public string ProgrammePriceText => _prices.TheoryMinor + _prices.PracticalMinor > 0
            ? L.Format("ledger.programmePrices", Money(_prices.TheoryMinor), Money(_prices.PracticalMinor))
            : "";

        public bool HasProgrammePrice => NeedsCharge && ProgrammePriceText.Length > 0;

        /// <summary>A charge for a part of the programme starts at the programme's price for it.</summary>
        private void SuggestPrice()
        {
            if (_kind != LedgerKinds.Charge)
            {
                return;
            }

            var price = _prices.For(_chargeCode);
            if (price > 0)
            {
                Amount = Plain(price);
            }
        }

        public bool NeedsCharge => _kind == LedgerKinds.Charge;

        /// <summary>A transfer carries its bank reference.</summary>
        public bool NeedsReference => NeedsMethod && _methods.Any(method => method.Id == _methodId && method.Code != "cash");

        /// <summary>"Après ce paiement, il restera 12 000 DA à payer."</summary>
        public string AfterText
        {
            get
            {
                var amount = LedgerRules.ParseDinars(_amount);
                if (amount == null || !HasEnrolment)
                {
                    return "";
                }

                var after = _kind == LedgerKinds.Payment || _kind == LedgerKinds.Discount ? _totals.BalanceMinor - amount.Value : _totals.BalanceMinor + amount.Value;
                return after < 0
                    ? L.Format("caisse.after.credit", Money(-after))
                    : L.Format("caisse.after." + _kind, Money(after));
            }
        }

        public bool HasAfter => AfterText.Length > 0;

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

        private void OpenPay(string enrolmentId)
        {
            _enrolments = _ledger.OpenEnrolments();
            _methods = _ledger.Methods();
            var arabic = L.Language == "ar";
            EnrolmentChoices.Clear();
            foreach (var option in _enrolments)
            {
                var name = arabic && option.ArabicFamilyName.Length > 0 ? option.ArabicFamilyName + " " + option.ArabicGivenName : option.FamilyName.ToUpperInvariant() + " " + option.GivenName;
                EnrolmentChoices.Add(new OptionViewModel(option.Id, name + " — " + option.PublicCode + " · " + option.CategoryCode));
            }

            ChargeChoices.Clear();
            foreach (var code in ChargeCodes.All)
            {
                ChargeChoices.Add(new OptionViewModel(code, L["ledger.charge." + code]));
            }

            _enrolmentId = enrolmentId;
            _methodId = _methods.FirstOrDefault(method => method.Code == "cash")?.Id ?? _methods.FirstOrDefault()?.Id ?? "";
            _chargeCode = ChargeCodes.TheoryTraining;
            _date = DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            _reference = "";
            _notes = "";
            _printReceipt = true;
            Error = "";
            LoadTotals();
            SetKind(LedgerKinds.Payment);
            foreach (var name in new[] { nameof(EnrolmentId), nameof(Date), nameof(Reference), nameof(ChargeCode), nameof(Notes), nameof(PrintReceipt) })
            {
                OnPropertyChanged(name);
            }

            IsPayOpen = true;
        }

        private void LoadTotals()
        {
            _totals = _enrolmentId.Length == 0 ? new AccountTotals() : LedgerRules.Totals(_ledger.Entries(_enrolmentId));
            _prices = _ledger.Prices(_enrolmentId);
            if (_kind == LedgerKinds.Payment)
            {
                _amount = _totals.BalanceMinor > 0 ? Plain(_totals.BalanceMinor) : "";
            }
            else
            {
                SuggestPrice();
            }

            foreach (var name in new[] { nameof(HasEnrolment), nameof(DueText), nameof(PaidText), nameof(BalanceText), nameof(Amount), nameof(AfterText), nameof(HasAfter), nameof(ProgrammePriceText), nameof(HasProgrammePrice) })
            {
                OnPropertyChanged(name);
            }
        }

        private void SetKind(string kind)
        {
            _kind = kind;
            _amount = kind == LedgerKinds.Payment && _totals.BalanceMinor > 0 ? Plain(_totals.BalanceMinor) : "";
            if (kind == LedgerKinds.Charge && _prices.For(_chargeCode) > 0)
            {
                _amount = Plain(_prices.For(_chargeCode));
            }

            Kinds.Clear();
            foreach (var key in new[] { LedgerKinds.Payment, LedgerKinds.Charge, LedgerKinds.Discount, LedgerKinds.Refund })
            {
                var choice = key;
                Kinds.Add(new FilterViewModel(key, L["ledger.kind." + key], key == _kind, new RelayCommand(() => SetKind(choice))));
            }

            BuildMethods();
            foreach (var name in new[] { nameof(DialogTitle), nameof(NeedsMethod), nameof(NeedsCharge), nameof(NeedsReference), nameof(Amount), nameof(AfterText), nameof(HasAfter), nameof(HasProgrammePrice) })
            {
                OnPropertyChanged(name);
            }
        }

        private void BuildMethods()
        {
            MethodChoices.Clear();
            foreach (var method in _methods)
            {
                var id = method.Id;
                MethodChoices.Add(new FilterViewModel(id, L.Language == "ar" ? method.LabelAr : method.LabelFr, id == _methodId, new RelayCommand(() =>
                {
                    _methodId = id;
                    BuildMethods();
                    OnPropertyChanged(nameof(NeedsReference));
                })));
            }
        }

        private void Save()
        {
            var user = _currentUser();
            if (user == null)
            {
                return;
            }

            if (_enrolmentId.Length == 0)
            {
                Error = L["ledger.required"];
                return;
            }

            var amount = LedgerRules.ParseDinars(_amount);
            if (amount == null)
            {
                Error = L["ledger.amountInvalid"];
                return;
            }

            var kind = _kind;
            var saved = _ledger.Post(new LedgerDraft
            {
                EnrolmentId = _enrolmentId,
                Kind = kind,
                ChargeCode = NeedsCharge ? _chargeCode : "",
                AmountMinor = amount.Value,
                OccurredOn = _date.Trim(),
                PaymentMethodId = NeedsMethod ? _methodId : "",
                ExternalReference = NeedsReference ? _reference.Trim() : "",
                Notes = _notes.Trim()
            }, user.Value, DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
            if (saved.Errors.Count > 0)
            {
                Error = string.Join(" ", saved.Errors.Distinct().Select(key => L[key]));
                return;
            }

            IsPayOpen = false;
            Refresh();
            ShowToast(L.Format("file.posted", L["ledger.kind." + kind], Money(amount.Value)));
            if (_printReceipt && (kind == LedgerKinds.Payment || kind == LedgerKinds.Refund))
            {
                ReceiptRequested?.Invoke(this, saved.Id);
            }
        }

        // ---- The reversal ----

        public bool IsReverseOpen => _reversing != null;

        public string ReverseTitle => _reversing == null ? "" : L.Format("caisse.reverseTitle", _reversing.PublicCode);

        public string ReverseText
        {
            get
            {
                if (_reversing == null)
                {
                    return "";
                }

                var row = _reversing;
                var name = row.FamilyName.ToUpperInvariant() + " " + row.GivenName;
                var text = L.Format("caisse.reverseText", L["ledger.kind." + row.Kind], Money(row.AmountMinor), name, FleetRules.ToDisplayDate(row.OccurredOn));
                return row.ReceiptNumber.Length > 0 ? text + " " + L.Format("caisse.reverseReceipt", row.ReceiptNumber) : text;
            }
        }

        public string Reason
        {
            get => _reason;
            set => SetProperty(ref _reason, value ?? "");
        }

        public string ReverseError
        {
            get => _reverseError;
            private set
            {
                if (SetProperty(ref _reverseError, value ?? ""))
                {
                    OnPropertyChanged(nameof(HasReverseError));
                }
            }
        }

        public bool HasReverseError => _reverseError.Length > 0;

        private void SetReversing(LedgerRow? row)
        {
            _reversing = row;
            _reason = "";
            ReverseError = "";
            foreach (var name in new[] { nameof(IsReverseOpen), nameof(ReverseTitle), nameof(ReverseText), nameof(Reason) })
            {
                OnPropertyChanged(name);
            }
        }

        private void ConfirmReverse()
        {
            var user = _currentUser();
            if (user == null || _reversing == null)
            {
                return;
            }

            var code = _reversing.PublicCode;
            var saved = _ledger.Reverse(_reversing.Id, DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), _reason.Trim(), user.Value,
                DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
            if (saved.Errors.Count > 0)
            {
                ReverseError = string.Join(" ", saved.Errors.Distinct().Select(key => L[key]));
                return;
            }

            SetReversing(null);
            Refresh();
            ShowToast(L.Format("caisse.reversed", code));
        }

        // ---- Helpers ----

        /// <summary>"8 000 DA"; the centimes only when there are some.</summary>
        private string Money(long minor)
        {
            var text = LedgerRules.FormatDinars(minor);
            if (text.EndsWith(",00", StringComparison.Ordinal))
            {
                text = text.Substring(0, text.Length - 3);
            }

            return text + " " + L["ledger.currency"];
        }

        /// <summary>The amount as typed in the box: "12000" or "12000,50".</summary>
        private static string Plain(long minor)
        {
            return minor % 100 == 0
                ? (minor / 100).ToString(CultureInfo.InvariantCulture)
                : (minor / 100).ToString(CultureInfo.InvariantCulture) + "," + (minor % 100).ToString("00", CultureInfo.InvariantCulture);
        }

        private static DateTime WeekStart(DateTime day)
        {
            return day.Date.AddDays(-LessonRules.Weekday(day));
        }

        private CultureInfo Culture()
        {
            return CultureInfo.GetCultureInfo(L.Language == "ar" ? "ar-DZ" : "fr-FR");
        }

        private string Upper(string text)
        {
            return L.Language == "ar" ? text : text.ToUpper(Culture());
        }

        private void ShowToast(string text)
        {
            Toast = text;
            _toastTimer.Stop();
            _toastTimer.Start();
        }
    }

    public sealed class JournalRequest
    {
        public JournalRequest(DateTime from, DateTime to)
        {
            From = from;
            To = to;
        }

        public DateTime From { get; }

        public DateTime To { get; }
    }

    public sealed class MethodTotalViewModel
    {
        public MethodTotalViewModel(string label, string amount)
        {
            Label = label;
            Amount = amount;
        }

        public string Label { get; }

        public string Amount { get; }
    }

    public sealed class CaisseRowViewModel
    {
        public string Code { get; set; } = "";

        public string Date { get; set; } = "";

        public string Name { get; set; } = "";

        public string Enrolment { get; set; } = "";

        /// <summary>payment, refund, charge, discount, reversal: picks the plate's colour.</summary>
        public string Kind { get; set; } = "";

        public string KindText { get; set; } = "";

        public string Detail { get; set; } = "";

        public bool HasDetail => Detail.Length > 0;

        public string Method { get; set; } = "";

        public string Reference { get; set; } = "";

        public bool HasReference => Reference.Length > 0;

        public string Amount { get; set; } = "";

        public string AmountNote { get; set; } = "";

        public bool HasAmountNote => AmountNote.Length > 0;

        /// <summary>in (green), out (red), owed (grey, only changes what is owed), reversed (struck through).</summary>
        public string Tone { get; set; } = "";

        public bool IsReversed { get; set; }

        public bool HasReceipt { get; set; }

        public string ReceiptTip { get; set; } = "";

        public bool CanReverse { get; set; }

        public string ReverseTip { get; set; } = "";

        public RelayCommand? ReceiptCommand { get; set; }

        public RelayCommand? ReverseCommand { get; set; }

        public RelayCommand? OpenCommand { get; set; }
    }

    public sealed class LateBalanceViewModel
    {
        public LateBalanceViewModel(string name, string code, string line, RelayCommand payCommand, RelayCommand openCommand)
        {
            Name = name;
            Code = code;
            Line = line;
            PayCommand = payCommand;
            OpenCommand = openCommand;
        }

        public string Name { get; }

        public string Code { get; }

        public string Line { get; }

        public RelayCommand PayCommand { get; }

        public RelayCommand OpenCommand { get; }
    }
}
