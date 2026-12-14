using System;
using System.Globalization;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AutoEcole.Desktop
{
    /// <summary>
    /// Binds French/Arabic text into views: <c>{Binding L[board.title]}</c>. When the language changes the
    /// shell calls <see cref="Refresh"/> and every indexer binding re-reads its text.
    /// </summary>
    public sealed class Localizer : ObservableObject
    {
        private readonly TextCatalog _catalog;

        public Localizer(TextCatalog catalog)
        {
            _catalog = catalog;
        }

        public string this[string key]
        {
            get
            {
                try
                {
                    return _catalog.Get(key);
                }
                catch (InvalidOperationException)
                {
                    return key;
                }
            }
        }

        public string Language => _catalog.Language;

        public string Format(string key, params object[] values)
        {
            return string.Format(CultureInfo.InvariantCulture, this[key], values);
        }

        public void Refresh()
        {
            OnPropertyChanged("Item[]");
            OnPropertyChanged(nameof(Language));
        }
    }
}
