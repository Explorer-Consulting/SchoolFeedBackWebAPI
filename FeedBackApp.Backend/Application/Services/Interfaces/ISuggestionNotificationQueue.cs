using System;
using System.Collections.Generic;
using System.Text;

namespace Application.Services.Interfaces
{
    public sealed record SuggestionNotification(
        string To,
        string SurveyId,
        string SurveyTitle,
        IReadOnlyList<SuggestionNotificationItem> Items);

    public sealed record SuggestionNotificationItem(string QuestionText, string SuggestedText);

    public interface ISuggestionNotificationQueue
    {
        Task EnqueueAsync(SuggestionNotification notification);
    }
}
