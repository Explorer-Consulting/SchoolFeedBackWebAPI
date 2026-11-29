using System.Text.Json.Serialization;

namespace Application.DTOs.Suggestions
{
    public sealed class ApproveSuggestionRequestDTO
    {
        public string QuestionId { get; set; } = string.Empty;
        public string? ParentItemId { get; set; }
        public string NormalizedKey { get; set; } = string.Empty;
        public string? Label { get; set; }
        public string? ItemId { get; set; }
        public string? TargetParentItemId { get; set; }
    }

    public sealed class MapSuggestionRequestDTO
    {
        public string QuestionId { get; set; } = string.Empty;
        public string? ParentItemId { get; set; }
        public string NormalizedKey { get; set; } = string.Empty;
        public string TargetItemId { get; set; } = string.Empty;
    }

    public sealed class RejectSuggestionRequestDTO
    {
        public string QuestionId { get; set; } = string.Empty;
        public string? ParentItemId { get; set; }
        public string NormalizedKey { get; set; } = string.Empty;
    }

    public enum SuggestionModerationErrorKind
    {
        None,
        BadRequest,
        NotFound,
    }

    public sealed class SuggestionModerationResultDTO
    {
        public bool Success { get; init; }
        public string Message { get; init; } = string.Empty;
        public string? Status { get; init; }
        public string? ItemId { get; init; }
        public string? ItemLabel { get; init; }
        public int UpdatedSuggestions { get; init; }
        public int UpdatedQuestionnaires { get; init; }

        [JsonIgnore]
        public SuggestionModerationErrorKind ErrorKind { get; init; } = SuggestionModerationErrorKind.None;

        public static SuggestionModerationResultDTO Fail(SuggestionModerationErrorKind kind, string message) => new()
        {
            Success = false,
            Message = message,
            ErrorKind = kind,
        };
    }
}
