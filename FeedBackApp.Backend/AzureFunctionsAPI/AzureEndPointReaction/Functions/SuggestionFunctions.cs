using System.Net;
using System.Web;
using Application.DTOs.Suggestions;
using Application.Services.Interfaces;
using AzureFunctionsAPI.AzureEndPointReaction.Utils;
using FeedBackApp.Backend.Infrastructure.Middleware.Utils;
using FeedBackApp.Core.Model.Enum;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Attributes;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi.Models;
using Newtonsoft.Json;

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

        [RequireAdmin]
        [Function("ApproveSurveySuggestion")]
        [OpenApiOperation(
            operationId: "ApproveSurveySuggestion",
            tags: ["Suggestions"],
            Summary = "Approve a grouped dropdown suggestion",
            Description = "Creates a new DropDownItem on the survey question template, rewrites affected questionnaire answers to the new item ID, and marks pending suggestions in the group as Approved. Admin only.")]
        [OpenApiParameter(
            name: "surveyId",
            In = ParameterLocation.Path,
            Required = true,
            Type = typeof(string),
            Summary = "Survey GUID identifier.")]
        [OpenApiRequestBody(
            contentType: "application/json",
            bodyType: typeof(ApproveSuggestionRequestDTO),
            Required = true)]
        [OpenApiResponseWithBody(HttpStatusCode.OK, "application/json", typeof(SuggestionModerationResultDTO))]
        [OpenApiResponseWithBody(HttpStatusCode.BadRequest, "application/json", typeof(object))]
        [OpenApiResponseWithoutBody(HttpStatusCode.Forbidden, Summary = "Admin privileges required.")]
        [OpenApiResponseWithBody(HttpStatusCode.NotFound, "application/json", typeof(object))]
        [OpenApiResponseWithBody(HttpStatusCode.InternalServerError, "application/json", typeof(object))]
        public Task<HttpResponseData> ApproveSurveySuggestion(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "surveys/{surveyId}/suggestions/approve")]
            HttpRequestData request,
            string surveyId)
            => HandleModerationAsync<ApproveSuggestionRequestDTO>(
                request,
                surveyId,
                "ApproveSurveySuggestion",
                (canonicalSurveyId, dto) => _suggestionService.ApproveSuggestionGroupAsync(canonicalSurveyId, dto));

        [RequireAdmin]
        [Function("MapSurveySuggestion")]
        [OpenApiOperation(
            operationId: "MapSurveySuggestion",
            tags: ["Suggestions"],
            Summary = "Map a grouped dropdown suggestion to an existing item",
            Description = "Rewrites affected questionnaire answers to an existing DropDownItem ID and marks pending suggestions in the group as Mapped. Admin only.")]
        [OpenApiParameter(
            name: "surveyId",
            In = ParameterLocation.Path,
            Required = true,
            Type = typeof(string),
            Summary = "Survey GUID identifier.")]
        [OpenApiRequestBody(
            contentType: "application/json",
            bodyType: typeof(MapSuggestionRequestDTO),
            Required = true)]
        [OpenApiResponseWithBody(HttpStatusCode.OK, "application/json", typeof(SuggestionModerationResultDTO))]
        [OpenApiResponseWithBody(HttpStatusCode.BadRequest, "application/json", typeof(object))]
        [OpenApiResponseWithoutBody(HttpStatusCode.Forbidden, Summary = "Admin privileges required.")]
        [OpenApiResponseWithBody(HttpStatusCode.NotFound, "application/json", typeof(object))]
        [OpenApiResponseWithBody(HttpStatusCode.InternalServerError, "application/json", typeof(object))]
        public Task<HttpResponseData> MapSurveySuggestion(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "surveys/{surveyId}/suggestions/map")]
            HttpRequestData request,
            string surveyId)
            => HandleModerationAsync<MapSuggestionRequestDTO>(
                request,
                surveyId,
                "MapSurveySuggestion",
                (canonicalSurveyId, dto) => _suggestionService.MapSuggestionGroupAsync(canonicalSurveyId, dto));

        [RequireAdmin]
        [Function("RejectSurveySuggestion")]
        [OpenApiOperation(
            operationId: "RejectSurveySuggestion",
            tags: ["Suggestions"],
            Summary = "Reject a grouped dropdown suggestion",
            Description = "Marks pending suggestions in the group as Rejected while keeping existing questionnaire answers untouched (counted as unknown in reports). Admin only.")]
        [OpenApiParameter(
            name: "surveyId",
            In = ParameterLocation.Path,
            Required = true,
            Type = typeof(string),
            Summary = "Survey GUID identifier.")]
        [OpenApiRequestBody(
            contentType: "application/json",
            bodyType: typeof(RejectSuggestionRequestDTO),
            Required = true)]
        [OpenApiResponseWithBody(HttpStatusCode.OK, "application/json", typeof(SuggestionModerationResultDTO))]
        [OpenApiResponseWithBody(HttpStatusCode.BadRequest, "application/json", typeof(object))]
        [OpenApiResponseWithoutBody(HttpStatusCode.Forbidden, Summary = "Admin privileges required.")]
        [OpenApiResponseWithBody(HttpStatusCode.NotFound, "application/json", typeof(object))]
        [OpenApiResponseWithBody(HttpStatusCode.InternalServerError, "application/json", typeof(object))]
        public Task<HttpResponseData> RejectSurveySuggestion(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "surveys/{surveyId}/suggestions/reject")]
            HttpRequestData request,
            string surveyId)
            => HandleModerationAsync<RejectSuggestionRequestDTO>(
                request,
                surveyId,
                "RejectSurveySuggestion",
                (canonicalSurveyId, dto) => _suggestionService.RejectSuggestionGroupAsync(canonicalSurveyId, dto));

        private async Task<HttpResponseData> HandleModerationAsync<TRequest>(
            HttpRequestData request,
            string surveyId,
            string operationName,
            Func<string, TRequest, Task<SuggestionModerationResultDTO>> action)
            where TRequest : class
        {
            if (string.IsNullOrWhiteSpace(surveyId) || !Guid.TryParse(surveyId, out var surveyGuid))
            {
                _logger.LogWarning("Invalid surveyId received in {Operation}: {SurveyId}", operationName, surveyId);
                var bad = request.CreateResponse(HttpStatusCode.BadRequest);
                await bad.WriteAsJsonAsync(new { error = "Invalid surveyId. Must be a valid GUID." });
                return bad;
            }

            TRequest? dto;
            try
            {
                dto = await JsonUtil.ReadFromJsonAsync<TRequest>(request);
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Malformed JSON body in {Operation}", operationName);
                var bad = request.CreateResponse(HttpStatusCode.BadRequest);
                await bad.WriteAsJsonAsync(new { error = "Malformed JSON body." });
                return bad;
            }

            if (dto is null)
            {
                var bad = request.CreateResponse(HttpStatusCode.BadRequest);
                await bad.WriteAsJsonAsync(new { error = "Request body is required." });
                return bad;
            }

            try
            {
                var result = await action(surveyGuid.ToString(), dto);
                var statusCode = result.Success
                    ? HttpStatusCode.OK
                    : result.ErrorKind switch
                    {
                        SuggestionModerationErrorKind.NotFound => HttpStatusCode.NotFound,
                        _ => HttpStatusCode.BadRequest,
                    };

                var response = request.CreateResponse(statusCode);
                await response.WriteAsJsonAsync(result);
                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed executing {Operation} for survey {SurveyId}", operationName, surveyGuid);
                var error = request.CreateResponse(HttpStatusCode.InternalServerError);
                await error.WriteAsJsonAsync(new { error = "Failed to process suggestion moderation." });
                return error;
            }
        }
    }
}
