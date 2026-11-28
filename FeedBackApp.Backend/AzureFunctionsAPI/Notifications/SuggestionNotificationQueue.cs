using System.Text.Json;
using Application.Services.Interfaces;
using Azure.Storage.Queues;

namespace ApplicationEventWorkers.Notifications;

public sealed class SuggestionNotificationQueue(QueueClient client) : ISuggestionNotificationQueue
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public Task EnqueueAsync(SuggestionNotification notification) =>
        client.SendMessageAsync(JsonSerializer.Serialize(notification, JsonOptions));
}
