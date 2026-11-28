using Application.Services.Interfaces;
using FeedBackApp.Core.Email.Constants;
using FeedBackApp.Core.Email.Models;
using Microsoft.Azure.Functions.Worker;
using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using FeedBackApp.Core.Email;

namespace ApplicationEventWorkers.AzureEndPointReaction.Functions
{
    public sealed class SuggestionNotificationWorker(IEmailSender sender)
    {
        [Function("SuggestionNotificationWorker")]
        public async Task Run([QueueTrigger("suggestion-notifications")] SuggestionNotification n)
        {
                var link = $"{EmailConstants.FrontendUrl}/dashboard/admin/suggestions" +
                       $"?surveyId={Uri.EscapeDataString(n.SurveyId)}";

            var rows = string.Join("", n.Items.Select(i =>
                $"<li><b>{WebUtility.HtmlEncode(i.QuestionText)}</b>: " +
                $"„{WebUtility.HtmlEncode(i.SuggestedText)}”</li>"));

            var body = $"""
            <p>Új javaslat érkezett a(z) <b>{WebUtility.HtmlEncode(n.SurveyTitle)}</b> kérdőívhez:</p>
            <ul>{rows}</ul>
            <p><a href="{link}">Javaslatok elbírálása</a></p>
            """;

            var ok = await sender.SendEmailAsync(new EmailMessage
            {
                To = n.To,
                Subject = $"Új javaslat: {n.SurveyTitle}",
                Body = body,
                IsHtml = true
            });

            if (!ok)
                throw new InvalidOperationException($"Suggestion e-mail to {n.To} failed.");   // → queue retry
        }
    }
}
