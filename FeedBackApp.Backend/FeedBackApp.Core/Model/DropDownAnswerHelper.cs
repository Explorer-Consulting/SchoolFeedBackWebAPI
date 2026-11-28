using FeedBackApp.Core.Model.Enum;
using System.Text;
using System.Text.RegularExpressions;

namespace FeedBackApp.Core.Model
{
    public static partial class DropDownAnswerHelper
    {
        [GeneratedRegex(@"\s+")]
        private static partial Regex MultiWhitespaceRegex();

        /// <summary>
        /// Normalizált kulcs javaslatok tartalom alapú csoportosításához
        /// (kis- és nagybetűktől, felesleges szóközöktől és Unicode-dekompozíciótól függetlenül).
        /// </summary>
        public static string Normalize(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            return MultiWhitespaceRegex()
                .Replace(text.Trim(), " ")
                .Normalize(NormalizationForm.FormC)
                .ToLowerInvariant();
        }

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