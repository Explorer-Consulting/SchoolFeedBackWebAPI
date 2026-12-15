using FeedBackApp.Core.Model.Enum;
using FeedBackApp.Core.ReportCompilerUtils.Localization;

namespace FeedBackApp.Core.ReportCompilerUtils.DocumentFormats.ExcelDocumentFormatUtils
{
    /// <summary>
    /// Extension methods for QuestionType enum.
    /// </summary>
    internal static class QuestionTypeExtensions
    {
        /// <summary>
        /// Gets the display name for a given question type in the language of <paramref name="texts"/>.
        /// </summary>
        public static string GetDisplayName(this QuestionType type, ReportTexts texts) => texts.QuestionTypeName(type);

        /// <summary>
        /// Determines whether a question type has numeric answer columns.
        /// </summary>
        public static bool HasNumericAnswers(this QuestionType type) => type switch
        {
            QuestionType.LikertScaleOneToFive => true,
            QuestionType.MultinomialSingleChoice => true,
            QuestionType.MultiNomialSingleChoiceOther => true,
            QuestionType.MultipleChoice => true,
            QuestionType.OpenEnded => false,
            QuestionType.Number => true,
            QuestionType.Date => false,
            QuestionType.DropDown => false,
            QuestionType.FilteredDropDown => false,                    
            _ => false
        };
    }
}
