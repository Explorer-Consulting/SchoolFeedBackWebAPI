using FeedBackApp.Core.Model.Enum;

namespace FeedBackApp.Core.Model
{
    public sealed class DropDownSuggestionGroup
    {
        public string SurveyId { get; init; } = string.Empty;
        public string QuestionId { get; init; } = string.Empty;
        public string QuestionText { get; init; } = string.Empty;
        public string? ParentItemId { get; init; }
        public string NormalizedKey { get; init; } = string.Empty;
        public string DisplayText { get; init; } = string.Empty;
        public int Count { get; init; }
        public SuggestionStatus Status { get; init; } = SuggestionStatus.Pending;
        public DateTimeOffset FirstCreatedAt { get; init; }
        public DateTimeOffset LastCreatedAt { get; init; }
        public IReadOnlyList<string> SuggestionIds { get; init; } = [];
        public IReadOnlyList<string> QuestionnaireIds { get; init; } = [];
        public IReadOnlyList<string> RawVariants { get; init; } = [];
    }
}
