using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop.ViewModels
{
    /// <summary>
    /// The price of the candidate's course, on the Paiements tab: the programme's price, or the one agreed with the candidate,
    /// and a window to change it. It can change as often as needed until the course is finished, but never down to what the
    /// candidate has already paid. Each change is kept, with who made it.
    /// </summary>
    public sealed partial class CandidateFileViewModel
    {
        private EnrolmentPrice _price = new EnrolmentPrice();
        private RelayCommand? _changePrice;
        private RelayCommand? _savePrice;
        private RelayCommand? _revertPrice;
        private RelayCommand? _cancelPrice;
        private bool _priceOpen;
        private string _priceInput = "";
        private string _priceNote = "";
        private string _priceError = "";

        /// <summary>The window to change the price should open.</summary>
        public event EventHandler? PriceDialogRequested;

        public RelayCommand ChangePriceCommand => _changePrice ??= Gate.Command(Permissions.FinanceWrite, OpenPrice);

        public RelayCommand SavePriceCommand => _savePrice ??= Gate.Command(Permissions.FinanceWrite, () => SavePrice(false));

        public RelayCommand RevertPriceCommand => _revertPrice ??= Gate.Command(Permissions.FinanceWrite, () => SavePrice(true));

        public RelayCommand CancelPriceCommand => _cancelPrice ??= new RelayCommand(() => IsPriceOpen = false);

        // ---- On the tab ----

        /// <summary>"34 000 DA".</summary>
        public string PriceText => Money(_price.CurrentMinor);

        /// <summary>"prix du programme", or "prix convenu · programme : 34 000 DA".</summary>
        public string PriceNoteText => _price.IsCustom ? L.Format("price.line.custom", Money(_price.ProgrammeMinor)) : L["price.line.standard"];

        public bool IsPriceCustom => _price.IsCustom;

        /// <summary>The course is not finished: the price can still be changed (by the roles that may, through the gate on the button).</summary>
        public bool CanChangePrice => _price.CanChange;

        private void RaisePrice()
        {
            foreach (var name in new[] { nameof(PriceText), nameof(PriceNoteText), nameof(IsPriceCustom), nameof(CanChangePrice) })
            {
                OnPropertyChanged(name);
            }
        }

        // ---- The window ----

        public bool IsPriceOpen
        {
            get => _priceOpen;
            set => SetProperty(ref _priceOpen, value);
        }

        public string PriceCandidateText => _file == null ? "" : _file.FamilyName.ToUpperInvariant() + " " + _file.GivenName;

        public string PriceProgrammeText => Money(_price.ProgrammeMinor);

        public string PricePaidText => Money(_price.PaidMinor);

        /// <summary>In dinars, as typed: "30000" or "30 000,50".</summary>
        public string PriceInput
        {
            get => _priceInput;
            set
            {
                if (SetProperty(ref _priceInput, value ?? ""))
                {
                    PriceError = "";
                    RaisePriceHint();
                }
            }
        }

        /// <summary>Why the price was changed (optional); kept with the change.</summary>
        public string PriceNote
        {
            get => _priceNote;
            set => SetProperty(ref _priceNote, value ?? "");
        }

        public string PriceError
        {
            get => _priceError;
            private set
            {
                if (SetProperty(ref _priceError, value ?? ""))
                {
                    OnPropertyChanged(nameof(HasPriceError));
                }
            }
        }

        public bool HasPriceError => _priceError.Length > 0;

        /// <summary>Under the box, as it is typed: what the candidate would owe, or why the price is not possible.</summary>
        public string PriceHint
        {
            get
            {
                if (_priceInput.Trim().Length == 0)
                {
                    return L.Format("price.floor", Money(_price.FloorMinor));
                }

                var typed = LedgerRules.ParseDinars(_priceInput);
                if (typed == null)
                {
                    return L["price.invalid"];
                }

                var errors = PriceRules.Validate(_price, typed.Value);
                if (errors.Count > 0)
                {
                    return PriceMessage(errors[0]);
                }

                var change = typed.Value - _price.CurrentMinor;
                return L.Format("price.after", Money(_price.BalanceAt(typed.Value)), (change > 0 ? "+" : "−") + Money(Math.Abs(change)));
            }
        }

        /// <summary>The hint is a problem (red), not an information.</summary>
        public bool PriceHintIsProblem
        {
            get
            {
                if (_priceInput.Trim().Length == 0)
                {
                    return false;
                }

                var typed = LedgerRules.ParseDinars(_priceInput);
                return typed == null || PriceRules.Validate(_price, typed.Value).Count > 0;
            }
        }

        public bool CanRevertPrice => _price.IsCustom;

        public ObservableCollection<PriceChangeViewModel> PriceHistory { get; } = new ObservableCollection<PriceChangeViewModel>();

        public bool HasPriceHistory => PriceHistory.Count > 0;

        private void RaisePriceHint()
        {
            OnPropertyChanged(nameof(PriceHint));
            OnPropertyChanged(nameof(PriceHintIsProblem));
        }

        private string PriceMessage(string key)
        {
            return key == "price.belowPaid" ? L.Format("price.belowPaid", Money(_price.FloorMinor)) : L[key];
        }

        private void OpenPrice()
        {
            if (_enrolmentId.Length == 0 || _currentUser() == null)
            {
                return;
            }

            // Read again: a payment recorded a moment ago moves the limit.
            _price = _ledger.PriceOf(_enrolmentId);
            if (!_price.CanChange)
            {
                Error = L["price.closed"];
                RaisePrice();
                return;
            }

            _priceInput = Plain(_price.CurrentMinor);
            _priceNote = "";
            PriceError = "";
            PriceHistory.Clear();
            foreach (var change in _price.Changes.AsEnumerable().Reverse())
            {
                PriceHistory.Add(new PriceChangeViewModel(
                    Display(change.At.Length >= 10 ? change.At.Substring(0, 10) : change.At),
                    change.UserName,
                    change.IsCustom
                        ? Money(change.FromMinor) + " → " + Money(change.ToMinor)
                        : Money(change.FromMinor) + " → " + L.Format("price.backToProgramme", Money(change.ToMinor)),
                    change.Note));
            }

            foreach (var name in new[]
            {
                nameof(PriceInput), nameof(PriceNote), nameof(PriceCandidateText), nameof(PriceProgrammeText), nameof(PricePaidText),
                nameof(CanRevertPrice), nameof(HasPriceHistory), nameof(PriceText), nameof(PriceNoteText)
            })
            {
                OnPropertyChanged(name);
            }

            RaisePriceHint();
            IsPriceOpen = true;
            PriceDialogRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Saves the typed price, or puts the programme's own price back.</summary>
        private void SavePrice(bool backToProgramme)
        {
            var user = _currentUser();
            if (user == null || _enrolmentId.Length == 0)
            {
                return;
            }

            long? price = null;
            if (!backToProgramme)
            {
                price = LedgerRules.ParseDinars(_priceInput);
                if (price == null)
                {
                    PriceError = L["price.invalid"];
                    return;
                }
            }

            var errors = _ledger.SetPrice(_enrolmentId, price, _priceNote, user.Value, Now());
            if (errors.Count > 0)
            {
                _price = _ledger.PriceOf(_enrolmentId);
                PriceError = string.Join(" ", errors.Distinct().Select(PriceMessage));
                RaisePriceHint();
                return;
            }

            IsPriceOpen = false;
            var set = _ledger.PriceOf(_enrolmentId);
            Done(L.Format(backToProgramme ? "price.reverted" : "price.saved", Money(set.CurrentMinor)));
        }

        /// <summary>The amount as typed in the box: "30000" or "30000,50".</summary>
        private static string Plain(long minor)
        {
            return minor % 100 == 0
                ? (minor / 100).ToString(CultureInfo.InvariantCulture)
                : (minor / 100).ToString(CultureInfo.InvariantCulture) + "," + (minor % 100).ToString("00", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>One line of the price history in the window: when, who, from what to what, and why.</summary>
    public sealed class PriceChangeViewModel
    {
        public PriceChangeViewModel(string date, string user, string change, string note)
        {
            Date = date;
            User = user;
            Change = change;
            Note = note;
        }

        public string Date { get; }

        public string User { get; }

        public string Change { get; }

        public string Note { get; }

        /// <summary>Who changed it, and why when they said.</summary>
        public string Details => Note.Length > 0 ? User + " · " + Note : User;
    }
}
