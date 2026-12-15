using FeedBackApp.Core.Localization;
using FeedBackApp.Core.Model.Enum;
using System.Globalization;

namespace FeedBackApp.Core.ReportCompilerUtils.Localization
{
    /// <summary>
    /// Static (non user-provided) texts of the generated PDF and Excel reports in one language.
    /// <para>
    /// Every property is <c>required</c>, so a language that misses a text does not compile.
    /// User-provided values (question texts, answer options, questionnaire titles, institution name)
    /// are never translated: they are inserted into the format strings below unchanged.
    /// </para>
    /// <para>
    /// The language instances live in the <c>ReportTexts.&lt;Language&gt;.cs</c> files.
    /// </para>
    /// </summary>
    public sealed partial class ReportTexts
    {
        /// <summary>Language code of this text set (see <see cref="SupportedLanguages"/>).</summary>
        public required string LanguageCode { get; init; }

        // ---------- Document headers ----------

        /// <summary>Administrator PDF title. <c>{0}</c> = institution name.</summary>
        public required string AdminReportTitleFormat { get; init; }
        /// <summary>Administrator PDF subtitle.</summary>
        public required string AdminReportSubtitle { get; init; }
        /// <summary>Teacher PDF header line. <c>{0}</c> = teacher e-mail address.</summary>
        public required string TeacherEmailFormat { get; init; }
        /// <summary>Teacher PDF header line. <c>{0}</c> = subject name.</summary>
        public required string SubjectFormat { get; init; }

        // ---------- Shared labels ----------

        /// <summary>Label of the number of responses.</summary>
        public required string ResponseCount { get; init; }
        /// <summary>Empty-state message when a question has no usable answer.</summary>
        public required string NoValidAnswers { get; init; }
        /// <summary>Column header of the distribution (bar chart) column.</summary>
        public required string Distribution { get; init; }
        /// <summary>Column header of a value column.</summary>
        public required string Value { get; init; }

        // ---------- Statistics ----------

        public required string Mean { get; init; }
        public required string Median { get; init; }
        public required string Mode { get; init; }
        public required string StandardDeviation { get; init; }
        public required string Minimum { get; init; }
        public required string Maximum { get; init; }
        public required string SatisfactionIndex { get; init; }
        public required string AgreementIndex { get; init; }

        // ---------- Choice questions ----------

        /// <summary>Column header for a single option.</summary>
        public required string Option { get; init; }
        /// <summary>Column header for options (multiple choice).</summary>
        public required string Options { get; init; }
        /// <summary>Empty-state message when a single choice question has no predefined options.</summary>
        public required string NoPredefinedOptions { get; init; }
        /// <summary>Label of the number of numeric answers of a single choice + "Other" question.</summary>
        public required string NumericEvaluationCount { get; init; }
        /// <summary>Heading of the free-text ("Other") answers.</summary>
        public required string TextAnswers { get; init; }
        /// <summary>Heading of the most frequent option pairs of a multiple choice question.</summary>
        public required string TopCooccurrences { get; init; }

        // ---------- Open-ended questions ----------

        /// <summary>Note shown below the open-ended answers.</summary>
        public required string AnonymityNote { get; init; }

        // ---------- Date questions ----------

        public required string EarliestDate { get; init; }
        public required string LatestDate { get; init; }
        /// <summary>.NET date format used for dates in the PDF reports.</summary>
        public required string DateFormat { get; init; }
        /// <summary>Number of answers given for a date. <c>{0}</c> = count.</summary>
        public required string DateCountFormat { get; init; }

        // ---------- Drop-down questions ----------

        /// <summary>Label of the number of answers matching a list item.</summary>
        public required string ValidResponseCount { get; init; }
        /// <summary>Label of the number of answers referring to an unknown list item.</summary>
        public required string UnknownOptionResponseCount { get; init; }
        /// <summary>Column header of the list item column.</summary>
        public required string DropDownItem { get; init; }
        /// <summary>Column header of the absolute count column.</summary>
        public required string Count { get; init; }
        /// <summary>Column header of the relative frequency column.</summary>
        public required string Share { get; init; }

        // ---------- Excel report ----------

        public required string ExcelQuestion { get; init; }
        /// <summary>Label in front of the option list of a question.</summary>
        public required string ExcelOptionsLabel { get; init; }
        /// <summary>Header of the respondent sequence number column.</summary>
        public required string ExcelRowNumber { get; init; }
        /// <summary>Header of the respondent number / option matrix of multiple choice questions.</summary>
        public required string ExcelRowNumberPerOption { get; init; }
        public required string ExcelSelectedOptions { get; init; }
        public required string ExcelText { get; init; }
        /// <summary>Name of the extra "Other" option of single choice + "Other" questions.</summary>
        public required string ExcelOtherOption { get; init; }
        public required string ExcelDate { get; init; }
        /// <summary>Label of the list items of a drop-down question.</summary>
        public required string ExcelListItems { get; init; }
        public required string ExcelIdentifier { get; init; }
        public required string ExcelLabel { get; init; }
        public required string ExcelSelectedIdentifier { get; init; }
        public required string ExcelSelectedItem { get; init; }
        /// <summary>Shown instead of a label when an answer refers to an unknown list item.</summary>
        public required string ExcelUnknownItem { get; init; }
        /// <summary>Name of the worksheet created when there is no data.</summary>
        public required string ExcelEmptySheetName { get; init; }
        /// <summary>Text of the worksheet created when there is no data.</summary>
        public required string ExcelNoData { get; init; }

        // ---------- Question type names ----------

        public required string QuestionTypeLikertScale { get; init; }
        public required string QuestionTypeSingleChoice { get; init; }
        public required string QuestionTypeSingleChoiceOther { get; init; }
        public required string QuestionTypeMultipleChoice { get; init; }
        public required string QuestionTypeOpenEnded { get; init; }
        public required string QuestionTypeNumber { get; init; }
        public required string QuestionTypeDate { get; init; }
        public required string QuestionTypeDropDown { get; init; }
        public required string QuestionTypeFilteredDropDown { get; init; }
        public required string QuestionTypeUnknown { get; init; }

        // ---------- Helpers ----------

        public string AdminReportTitle(string institutionName) => Format(AdminReportTitleFormat, institutionName);

        public string TeacherEmail(string emailAddress) => Format(TeacherEmailFormat, emailAddress);

        public string Subject(string subjectName) => Format(SubjectFormat, subjectName);

        public string DateCount(int count) => Format(DateCountFormat, count.ToString(CultureInfo.InvariantCulture));

        public string FormatDate(DateOnly date) => date.ToString(DateFormat, CultureInfo.InvariantCulture);

        /// <summary>Returns the display name of a question type in this language.</summary>
        public string QuestionTypeName(QuestionType type) => type switch
        {
            QuestionType.LikertScaleOneToFive => QuestionTypeLikertScale,
            QuestionType.MultinomialSingleChoice => QuestionTypeSingleChoice,
            QuestionType.MultiNomialSingleChoiceOther => QuestionTypeSingleChoiceOther,
            QuestionType.MultipleChoice => QuestionTypeMultipleChoice,
            QuestionType.OpenEnded => QuestionTypeOpenEnded,
            QuestionType.Number => QuestionTypeNumber,
            QuestionType.Date => QuestionTypeDate,
            QuestionType.DropDown => QuestionTypeDropDown,
            QuestionType.FilteredDropDown => QuestionTypeFilteredDropDown,
            _ => QuestionTypeUnknown
        };

        private static string Format(string format, string value) =>
            string.Format(CultureInfo.InvariantCulture, format, value);

        // ---------- Language lookup ----------

        /// <summary>All available text sets.</summary>
        public static IReadOnlyList<ReportTexts> All => [Hungarian, English, Romanian, German];

        /// <summary>
        /// Returns the text set of <paramref name="language"/>, or the default language
        /// (<see cref="SupportedLanguages.Default"/>) when it is missing or not supported.
        /// </summary>
        public static ReportTexts For(string? language) => SupportedLanguages.NormalizeOrDefault(language) switch
        {
            SupportedLanguages.English => English,
            SupportedLanguages.Romanian => Romanian,
            SupportedLanguages.German => German,
            _ => Hungarian
        };
    }
}
