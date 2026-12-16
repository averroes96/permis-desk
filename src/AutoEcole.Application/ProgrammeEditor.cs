using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoEcole.Application
{
    public sealed class DocumentLine
    {
        public string TypeId { get; set; } = "";

        public string Code { get; set; } = "";

        public string LabelFr { get; set; } = "";

        public string LabelAr { get; set; } = "";

        public bool Mandatory { get; set; }
    }

    public sealed class ProgrammeView
    {
        public string ProgrammeId { get; set; } = "";

        public string CategoryId { get; set; } = "";

        public string CategoryCode { get; set; } = "";

        public string CategoryNameFr { get; set; } = "";

        public string CategoryNameAr { get; set; } = "";

        public string DefaultsSource { get; set; } = "";

        public int TheoryMinutes { get; set; }

        public int PracticalMinutes { get; set; }

        public int LessonMinutes { get; set; }

        /// <summary>Price of the theory part, in centimes (0: no price set). Suggested, never charged by itself.</summary>
        public long TheoryPriceMinor { get; set; }

        /// <summary>Price of the practical part, in centimes (0: no price set).</summary>
        public long PracticalPriceMinor { get; set; }

        public List<DocumentLine> Documents { get; set; } = new List<DocumentLine>();

        public bool IsProposed => DefaultsSource == "proposed";
    }

    public sealed class ProgrammeSave
    {
        public int TheoryMinutes { get; set; }

        public int PracticalMinutes { get; set; }

        public int LessonMinutes { get; set; }

        /// <summary>Price of the theory part, in centimes (0: no price set). Suggested, never charged by itself.</summary>
        public long TheoryPriceMinor { get; set; }

        /// <summary>Price of the practical part, in centimes (0: no price set).</summary>
        public long PracticalPriceMinor { get; set; }

        public List<DocumentLine> Documents { get; set; } = new List<DocumentLine>();
    }

    public sealed class NewCategory
    {
        public string Code { get; set; } = "";

        public string NameFr { get; set; } = "";

        public string NameAr { get; set; } = "";
    }

    public interface IProgrammeStore
    {
        bool HasProposed();

        IReadOnlyList<ProgrammeView> CurrentProgrammes();

        bool CategoryCodeExists(string code);

        void SaveCurrent(string categoryId, ProgrammeSave save, Guid? userId, string savedAt);

        void AddCategory(NewCategory category, ProgrammeSave save, Guid? userId, string savedAt);
    }

    public static class ProgrammeRules
    {
        public static IReadOnlyList<string> Validate(ProgrammeSave save)
        {
            var errors = new List<string>();
            if (save.TheoryMinutes < 1 || save.PracticalMinutes < 1 || save.LessonMinutes < 1)
            {
                errors.Add("programme.hoursRequired");
            }

            if (save.TheoryPriceMinor < 0 || save.PracticalPriceMinor < 0)
            {
                errors.Add("programme.priceInvalid");
            }

            if (save.Documents.Any(document => string.IsNullOrWhiteSpace(document.LabelFr) || string.IsNullOrWhiteSpace(document.LabelAr)))
            {
                errors.Add("programme.documentLabel");
            }

            return errors;
        }
    }

    public sealed class ProgrammeEditor
    {
        private readonly IProgrammeStore _store;

        public ProgrammeEditor(IProgrammeStore store)
        {
            _store = store;
        }

        public IReadOnlyList<string> Save(string categoryId, ProgrammeSave save, Guid? userId, string savedAt)
        {
            var errors = ProgrammeRules.Validate(save);
            if (errors.Count > 0)
            {
                return errors;
            }

            _store.SaveCurrent(categoryId, save, userId, savedAt);
            return errors;
        }

        public IReadOnlyList<string> AddCategory(NewCategory category, ProgrammeSave save, Guid? userId, string savedAt)
        {
            var errors = ProgrammeRules.Validate(save).ToList();
            if (string.IsNullOrWhiteSpace(category.Code) || string.IsNullOrWhiteSpace(category.NameFr) || string.IsNullOrWhiteSpace(category.NameAr))
            {
                errors.Add("programme.categoryRequired");
            }
            else if (_store.CategoryCodeExists(category.Code.Trim()))
            {
                errors.Add("programme.categoryTaken");
            }

            if (errors.Count > 0)
            {
                return errors;
            }

            category.Code = category.Code.Trim();
            category.NameFr = category.NameFr.Trim();
            category.NameAr = category.NameAr.Trim();
            _store.AddCategory(category, save, userId, savedAt);
            return errors;
        }
    }
}
