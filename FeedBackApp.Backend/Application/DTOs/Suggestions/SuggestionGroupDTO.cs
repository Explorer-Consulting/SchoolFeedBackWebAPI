using FeedBackApp.Core.Model;

namespace Application.DTOs.Suggestions
{
    public sealed class SuggestionGroupDTO
    {
        public string SurveyId { get; init; } = string.Empty;
        public string QuestionId { get; init; } = string.Empty;
        public string QuestionText { get; init; } = string.Empty;
        public string? ParentItemId { get; init; }
        public string NormalizedKey { get; init; } = string.Empty;
        public string DisplayText { get; init; } = string.Empty;
        public int Count { get; init; }
        public string Status { get; init; } = string.Empty;
        public DateTimeOffset FirstCreatedAt { get; init; }
        public DateTimeOffset LastCreatedAt { get; init; }
        public IReadOnlyList<string> Aliases { get; init; } = [];
        public IReadOnlyList<string> SuggestionIds { get; init; } = [];

        public static SuggestionGroupDTO FromModel(DropDownSuggestionGroup group) => new()
        {
            SurveyId = group.SurveyId,
            QuestionId = group.QuestionId,
            QuestionText = group.QuestionText,
            ParentItemId = group.ParentItemId,
            NormalizedKey = group.NormalizedKey,
            DisplayText = group.DisplayText,
            Count = group.Count,
            Status = group.Status.ToString(),
            FirstCreatedAt = group.FirstCreatedAt,
            LastCreatedAt = group.LastCreatedAt,
            Aliases = group.RawVariants,
            SuggestionIds = group.SuggestionIds,
        };
    }
}
