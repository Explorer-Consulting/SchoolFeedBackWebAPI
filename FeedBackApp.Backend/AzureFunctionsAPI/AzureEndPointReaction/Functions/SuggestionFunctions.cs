using System.Net;
using System.Web;
using Application.DTOs.Suggestions;
using Application.Services.Interfaces;
using FeedBackApp.Backend.Infrastructure.Middleware.Utils;
using FeedBackApp.Core.Model.Enum;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Attributes;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi.Models;

namespace AzureFunctionsAPI.AzureEndPointReaction.Functions
{
    public sealed class SuggestionFunctions(
        ISuggestionService suggestionService,
        ILogger<SuggestionFunctions> logger)
    {
        private readonly ISuggestionService _suggestionService = suggestionService;
        private readonly ILogger<SuggestionFunctions> _logger = logger;

        [RequireAdmin]
        [Function("GetSurveySuggestions")]
        [OpenApiOperation(
            operationId: "GetSurveySuggestions",
            tags: ["Suggestions"],
            Summary = "Get grouped dropdown suggestions for a survey",
            Description = "Returns case-insensitively grouped dropdown suggestions with counts and typed aliases sorted from most typed to least typed. Admin only.")]
        [OpenApiParameter(
            name: "surveyId",
            In = ParameterLocation.Path,
            Required = true,
            Type = typeof(string),
            Summary = "Survey GUID identifier.")]
        [OpenApiParameter(
            name: "status",
            In = ParameterLocation.Query,
            Required = false,
            Type = typeof(string),
            Summary = "Optional status filter (Pending, Approved, Mapped, Rejected, or All). Defaults to Pending.")]
        [OpenApiResponseWithBody(
            statusCode: HttpStatusCode.OK,
            contentType: "application/json",
            bodyType: typeof(List<SuggestionGroupDTO>),
            Summary = "Grouped suggestions retrieved successfully.")]
        [OpenApiResponseWithBody(
            statusCode: HttpStatusCode.BadRequest,
            contentType: "application/json",
            bodyType: typeof(object),
            Summary = "Invalid surveyId or status parameter.")]
        [OpenApiResponseWithoutBody(HttpStatusCode.Forbidden, Summary = "Admin privileges required.")]
        [OpenApiResponseWithBody(
            statusCode: HttpStatusCode.InternalServerError,
            contentType: "application/json",
            bodyType: typeof(object),
            Summary = "Unexpected server error.")]
        public async Task<HttpResponseData> GetSurveySuggestions(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "surveys/{surveyId}/suggestions")]
            HttpRequestData request,
            string surveyId)
        {
            if (string.IsNullOrWhiteSpace(surveyId) || !Guid.TryParse(surveyId, out var surveyGuid))
            {
                _logger.LogWarning("Invalid surveyId received in GetSurveySuggestions: {SurveyId}", surveyId);
                var bad = request.CreateResponse(HttpStatusCode.BadRequest);
                await bad.WriteAsJsonAsync(new { error = "Invalid surveyId. Must be a valid GUID." });
                return bad;
            }

            var qs = HttpUtility.ParseQueryString(request.Url.Query);
            var rawStatus = qs["status"];
            if (!TryParseStatusFilter(rawStatus, out var statusFilter))
            {
                _logger.LogWarning("Invalid status filter received in GetSurveySuggestions: {Status}", rawStatus);
                var bad = request.CreateResponse(HttpStatusCode.BadRequest);
                await bad.WriteAsJsonAsync(new
                {
                    error = $"Invalid status '{rawStatus}'. Allowed values: Pending, Approved, Mapped, Rejected, All."
                });
                return bad;
            }

            try
            {
                var groups = await _suggestionService.GetGroupedSuggestionsAsync(surveyGuid.ToString(), statusFilter);
                var result = groups.Select(SuggestionGroupDTO.FromModel).ToList();

                var ok = request.CreateResponse(HttpStatusCode.OK);
                await ok.WriteAsJsonAsync(result);
                return ok;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to retrieve suggestions for survey {SurveyId}", surveyGuid);
                var error = request.CreateResponse(HttpStatusCode.InternalServerError);
                await error.WriteAsJsonAsync(new { error = "Failed to retrieve suggestions." });
                return error;
            }
        }

        internal static bool TryParseStatusFilter(string? rawStatus, out SuggestionStatus? status)
        {
            if (string.IsNullOrWhiteSpace(rawStatus))
            {
                status = SuggestionStatus.Pending;
                return true;
            }

            var trimmed = rawStatus.Trim();
            if (string.Equals(trimmed, "All", StringComparison.OrdinalIgnoreCase))
            {
                status = null;
                return true;
            }

            if (!int.TryParse(trimmed, out _)
                && Enum.TryParse<SuggestionStatus>(trimmed, ignoreCase: true, out var parsed)
                && Enum.IsDefined(parsed))
            {
                status = parsed;
                return true;
            }

            status = null;
            return false;
        }
    }
}
