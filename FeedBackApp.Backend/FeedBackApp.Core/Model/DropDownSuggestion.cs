using FeedBackApp.Core.Model.Enum;
using System;
using System.Collections.Generic;
using System.Text;

namespace FeedBackApp.Core.Model
{
    public class DropDownSuggestion
    {
        public string Id { get; set; } = string.Empty;              // ddsugg_{questionnaireId}_{questionId}
        public string SurveyId { get; set; } = string.Empty;
        public string QuestionId { get; set; } = string.Empty;
        public string QuestionText { get; set; } = string.Empty;    
        public string? ParentItemId { get; set; }                   
        public string QuestionnaireId { get; set; } = string.Empty; 
        public string RawText { get; set; } = string.Empty;
        public string NormalizedKey { get; set; } = string.Empty;
        public SuggestionStatus Status { get; set; } = SuggestionStatus.Pending;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    }
}
