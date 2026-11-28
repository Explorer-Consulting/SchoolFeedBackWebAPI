using FeedBackApp.Core.Model.Enum;

namespace FeedBackApp.Core.Model
{
    public static class DropDownAnswerHelper
    {
        /// <summary>
        /// A válasz a lista egyik elemének ID-ja.
        /// </summary>
        public static bool IsKnownItem(QuestionTemplate template, string? answer) =>
            template.DropDownItems.Any(item =>
                string.Equals(item.Id, answer, StringComparison.Ordinal));

        /// <summary>
        /// A válasz egy "Egyéb" opcióként beírt szabad szöveg:
        /// a kérdés engedi, dropdown típusú, a válasz nem üres, és nem egyezik egyik elemmel sem.
        /// </summary>
        public static bool IsOtherAnswer(QuestionTemplate template, string? answer) =>
            template.AllowOther
            && (template.Type is QuestionType.DropDown or QuestionType.FilteredDropDown)
            && !string.IsNullOrWhiteSpace(answer)
            && !IsKnownItem(template, answer);
    }
}