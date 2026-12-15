using System.Net;
using Application.Exceptions;
using Application.Services.Interfaces;
using FeedBackApp.Core.Localization;
using FeedBackApp.Backend.Infrastructure.Middleware.Utils;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Azure.WebJobs.Extensions.OpenApi.Core.Attributes;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi.Models;

namespace AzureFunctionsAPI.AzureEndPointReaction.Functions
{
    /// <summary>
    /// Report-related HTTP endpoints for compiling, storing, and delivering evaluation reports
    /// in the School Feedback application (Azure Functions – .NET isolated worker).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Purpose</b><br/>
    /// Provides administrative operations for generating reports from questionnaire/survey data and
    /// initiating their delivery to recipients. Business logic is delegated to <see cref="IReportService"/>
    /// and notification dispatch to <see cref="IEmailService"/>.
    /// </para>
    ///
    /// <para>
    /// <b>Security model</b><br/>
    /// Endpoints are protected by the custom <c>[RequireAdmin]</c> attribute, which requires an authenticated
    /// administrative identity to access them. Identity resolution and authorization are performed by upstream middleware.
    /// </para>
    ///
    /// <para>
    /// <b>Reliability &amp; observability</b><br/>
    /// Operations emit structured logs for start, validation failures, domain failures, and unexpected exceptions.
    /// Service-specific exceptions (e.g., <see cref="ReportCompilationException"/>) are mapped to stable HTTP statuses.
    /// </para>
    ///
    /// <para>
    /// <b>OpenAPI</b><br/>
    /// Attributes describe operation ids, tags, parameters, request/response contracts, and status codes to enable
    /// automatic Swagger generation through the Azure Functions OpenAPI extension.
    /// </para>
    /// </remarks>
    /// <param name="reportService">Service responsible for compiling and storing reports.</param>
    /// <param name="emailService">Service responsible for composing and sending report-related emails.</param>
    /// <param name="reportLogger">Structured logger for report operations.</param>
    public sealed class ReportFunctions(IReportService reportService, IEmailService emailService, ILogger<ReportFunctions> reportLogger)
    {
        private readonly IReportService _reportService = reportService;
        private readonly IEmailService _emailService = emailService;
        private readonly ILogger<ReportFunctions> _reportLogger = reportLogger;

        /// <summary>
        /// Compiles and persists a report based on a provided template identifier.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Security</b>: Requires administrator privileges (<c>[RequireAdmin]</c>).
        /// </para>
        /// <para>
        /// <b>Behavior</b><br/>
        /// Validates that <paramref name="templateID"/> is non-empty, then invokes
        /// <see cref="IReportService.CompileAndStore(string, string)"/> to generate and store the report artifact in the configured storage backend.
        /// The optional <c>language</c> query parameter selects the language of the static report texts.
        /// On successful completion, returns <c>201 Created</c> and a minimal payload containing the report identifier and status.
        /// </para>
        /// <para>
        /// <b>Error handling</b><br/>
        /// Returns <c>400 Bad Request</c> on missing/invalid input, <c>500 Internal Server Error</c> on domain or unexpected failures.
        /// <see cref="ReportCompilationException"/> is logged and surfaced as a server error with a stable error shape.
        /// </para>
        /// </remarks>
        /// <param name="request">HTTP request (no body required for this operation).</param>
        /// <param name="templateID">Template identifier used to locate and compile the corresponding report definition.</param>
        /// <returns>
        /// A <see cref="HttpResponseData"/> with one of the following status codes:
        /// <list type="bullet">
        ///   <item><description><c>201 Created</c> – Report successfully compiled and stored.</description></item>
        ///   <item><description><c>400 Bad Request</c> – Invalid <paramref name="templateID"/>.</description></item>
        ///   <item><description><c>401 Unauthorized</c> – Authentication required.</description></item>
        ///   <item><description><c>403 Forbidden</c> – Administrator role required.</description></item>
        ///   <item><description><c>500 Internal Server Error</c> – Domain or unexpected failure.</description></item>
        /// </list>
        /// </returns>
        [RequireAdmin]
        [Function("PerformReportCompilation")]
        [OpenApiOperation(
            operationId: "PerformReportCompilation",
            tags: ["Reports"],
            Summary = "Compile and store a report",
            Description = "Triggers report compilation and stores the result in the configured storage.")]
        [OpenApiParameter(
            name: "templateID",
            In = ParameterLocation.Path,
            Required = true,
            Type = typeof(string),
            Summary = "Template identifier (string or GUID depending on business logic).")]
        [OpenApiParameter(
            name: "language",
            In = ParameterLocation.Query,
            Required = false,
            Type = typeof(string),
            Summary = "Report language (hu, en, ro, de).",
            Description = "Language of the static report texts. Defaults to hu when omitted. Unsupported values return 400.")]
        [OpenApiResponseWithBody(
            statusCode: HttpStatusCode.Created,
            contentType: "application/json",
            bodyType: typeof(object),
            Summary = "Report successfully created",
            Description = "Returns the report identifier and status.")]
        [OpenApiResponseWithBody(
            statusCode: HttpStatusCode.InternalServerError,
            contentType: "application/json",
            bodyType: typeof(object),
            Summary = "Report generation failed",
            Description = "Unexpected error during report compilation.")]
        [OpenApiResponseWithoutBody(HttpStatusCode.BadRequest, Summary = "Invalid template ID format")]
        [OpenApiResponseWithoutBody(HttpStatusCode.Unauthorized)]
        [OpenApiResponseWithoutBody(HttpStatusCode.Forbidden)]
        public async Task<HttpResponseData> PerformReportCompilation(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "reports/{templateID}")]
            HttpRequestData request,
            string templateID)
        {
            if (string.IsNullOrWhiteSpace(templateID))
            {
                _reportLogger.LogWarning("Empty templateID received.");
                var bad = request.CreateResponse(HttpStatusCode.BadRequest);
                await bad.WriteAsJsonAsync(new
                {
                    error = "Invalid templateID. The value cannot be null or whitespace."
                });
                return bad;
            }

            if (!TryGetLanguage(request, out var language))
            {
                _reportLogger.LogWarning("Unsupported report language received. templateID={TemplateId}", templateID);
                return await UnsupportedLanguageResponse(request);
            }

            _reportLogger.LogInformation("Report compilation request received. templateID={TemplateId}, language={Language}", templateID, language);

            try
            {
                await _reportService.CompileAndStore(templateID, language);

                var created = request.CreateResponse(HttpStatusCode.Created);
                await created.WriteAsJsonAsync(new
                {
                    reportId = templateID,
                    status = "Created"
                });
                return created;
            }
            catch (ReportCompilationException ex)
            {
                _reportLogger.LogError(ex, "Report compilation failed. templateID={TemplateId}", templateID);

                var error = request.CreateResponse(HttpStatusCode.InternalServerError);
                await error.WriteAsJsonAsync(new
                {
                    error = "Report generation failed."
                });
                return error;
            }
            catch (Exception ex)
            {
                _reportLogger.LogCritical(ex, "Unexpected error during report compilation. templateID={TemplateId}", templateID);

                var error = request.CreateResponse(HttpStatusCode.InternalServerError);
                await error.WriteAsJsonAsync(new
                {
                    error = "Unexpected server error."
                });
                return error;
            }
        }

        /// <summary>
        /// Initiates delivery of evaluation reports for a survey to the intended recipients.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Security</b>: Requires administrator privileges (<c>[RequireAdmin]</c>).
        /// </para>
        /// <para>
        /// <b>Behavior</b><br/>
        /// Extracts a survey identifier from <paramref name="questionTemplate"/> and calls
        /// <see cref="IEmailService.CompileReportEmailsAsync(System.Guid, string)"/> to compose and enqueue outbound report emails.
        /// The optional <c>language</c> query parameter selects the language of the emails.
        /// The operation returns <c>202 Accepted</c> to indicate that delivery has been initiated asynchronously.
        /// </para>
        /// <para>
        /// <b>Input format</b><br/>
        /// <paramref name="questionTemplate"/> is expected to contain a GUID component that can be parsed into a survey id.
        /// If the extracted identifier is empty or invalid, the request is rejected with <c>400 Bad Request</c>.
        /// </para>
        /// </remarks>
        /// <param name="request">HTTP request (no body required).</param>
        /// <param name="questionTemplate">Composite identifier containing the target survey id used to route email compilation.</param>
        /// <returns>
        /// A <see cref="HttpResponseData"/> with one of the following status codes:
        /// <list type="bullet">
        ///   <item><description><c>202 Accepted</c> – Delivery workflow initiated.</description></item>
        ///   <item><description><c>400 Bad Request</c> – Invalid or missing survey id component.</description></item>
        ///   <item><description><c>401 Unauthorized</c> – Authentication required.</description></item>
        ///   <item><description><c>403 Forbidden</c> – Administrator role required.</description></item>
        /// </list>
        /// </returns>
        [RequireAdmin]
        [Function("DeliverEvaluationReports")]
        [OpenApiOperation(
            operationId: "DeliverEvaluationReports",
            tags: ["Reports", "Email"],
            Summary = "Initiate email delivery for evaluation reports",
            Description = "Compiles and queues email notifications for teachers and administrators based on survey results.")]
        [OpenApiParameter(
            name: "questionTemplate",
            In = ParameterLocation.Path,
            Required = true,
            Type = typeof(string),
            Summary = "Question template identifier (format: prefix_surveyId)",
            Description = "The template identifier from which the survey ID will be extracted.")]
        [OpenApiParameter(
            name: "language",
            In = ParameterLocation.Query,
            Required = false,
            Type = typeof(string),
            Summary = "Email language (hu, en, ro, de).",
            Description = "Language of the report emails. Defaults to hu when omitted. Unsupported values return 400.")]
        [OpenApiResponseWithBody(
            statusCode: HttpStatusCode.Accepted,
            contentType: "application/json",
            bodyType: typeof(object),
            Summary = "Email delivery initiated",
            Description = "Email compilation and queuing has been successfully initiated.")]
        [OpenApiResponseWithBody(
            statusCode: HttpStatusCode.BadRequest,
            contentType: "application/json",
            bodyType: typeof(object),
            Summary = "Invalid template format",
            Description = "The question template format is invalid or missing the survey ID.")]
        [OpenApiResponseWithoutBody(HttpStatusCode.Unauthorized)]
        [OpenApiResponseWithoutBody(HttpStatusCode.Forbidden)]
        [OpenApiResponseWithBody(
            statusCode: HttpStatusCode.InternalServerError,
            contentType: "application/json",
            bodyType: typeof(object),
            Summary = "Email compilation failed",
            Description = "An error occurred while compiling email notifications.")]
        public async Task<HttpResponseData> DeliverEvaluationReports(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "reports/send/{questionTemplate}")] HttpRequestData request,
            string questionTemplate)
        {
            if (string.IsNullOrWhiteSpace(questionTemplate))
            {
                _reportLogger.LogWarning("Empty questionTemplate parameter received in DeliverEvaluationReports");
                var badRequest = request.CreateResponse(HttpStatusCode.BadRequest);
                await badRequest.WriteAsJsonAsync(new 
                { 
                    error = "Invalid questionTemplate. The value cannot be null or whitespace.",
                    parameter = "questionTemplate"
                });
                return badRequest;
            }

            // Extract survey ID from template format: "prefix_surveyId"
            var templateParts = questionTemplate.Split('_', StringSplitOptions.RemoveEmptyEntries);
            
            if (templateParts.Length < 2)
            {
                _reportLogger.LogWarning(
                    "Invalid questionTemplate format received: {QuestionTemplate}. Expected format: prefix_surveyId", 
                    questionTemplate);
                var badRequest = request.CreateResponse(HttpStatusCode.BadRequest);
                await badRequest.WriteAsJsonAsync(new 
                { 
                    error = "Invalid questionTemplate format. Expected format: prefix_surveyId",
                    received = questionTemplate,
                    parameter = "questionTemplate"
                });
                return badRequest;
            }

            var surveyIdString = templateParts[1];

            if (string.IsNullOrWhiteSpace(surveyIdString) || !Guid.TryParse(surveyIdString, out var surveyId))
            {
                _reportLogger.LogWarning(
                    "Invalid survey ID extracted from questionTemplate: {QuestionTemplate}. Extracted: {SurveyId}", 
                    questionTemplate, 
                    surveyIdString);
                var badRequest = request.CreateResponse(HttpStatusCode.BadRequest);
                await badRequest.WriteAsJsonAsync(new 
                { 
                    error = "Invalid survey ID format. The survey ID must be a valid GUID.",
                    extractedSurveyId = surveyIdString,
                    parameter = "questionTemplate"
                });
                return badRequest;
            }

            if (!TryGetLanguage(request, out var language))
            {
                _reportLogger.LogWarning("Unsupported email language received. surveyId={SurveyId}", surveyId);
                return await UnsupportedLanguageResponse(request);
            }

            _reportLogger.LogInformation(
                "DeliverEvaluationReports triggered. questionTemplate={QuestionTemplate}, surveyId={SurveyId}, language={Language}", 
                questionTemplate, 
                surveyId,
                language);

            try
            {
                await _emailService.CompileReportEmailsAsync(surveyId, language);

                _reportLogger.LogInformation(
                    "Successfully initiated email compilation for survey {SurveyId}", 
                    surveyId);

            var response = request.CreateResponse(HttpStatusCode.Accepted);
            await response.WriteAsJsonAsync(new
            {
                    surveyId = surveyId.ToString(),
                    status = "Email delivery initiated",
                    message = "Email notifications have been queued for delivery to teachers and administrators."
            });
            return response;
            }
            catch (Exception ex)
            {
                _reportLogger.LogError(
                    ex, 
                    "Error while compiling report emails for survey {SurveyId}. Error: {ErrorMessage}", 
                    surveyId, 
                    ex.Message);

                var errorResponse = request.CreateResponse(HttpStatusCode.InternalServerError);
                await errorResponse.WriteAsJsonAsync(new
                {
                    error = "Failed to compile email notifications.",
                    surveyId = surveyId.ToString(),
                    message = "An error occurred while processing the email delivery request."
                });
                return errorResponse;
            }
        }

        /// <summary>
        /// Reads the optional <c>language</c> query parameter.
        /// Returns <see cref="SupportedLanguages.Default"/> when it is missing, and <c>false</c> when it is not supported.
        /// </summary>
        private static bool TryGetLanguage(HttpRequestData request, out string language)
        {
            var raw = System.Web.HttpUtility.ParseQueryString(request.Url.Query).Get("language");
            if (string.IsNullOrWhiteSpace(raw))
            {
                language = SupportedLanguages.Default;
                return true;
            }

            return SupportedLanguages.TryNormalize(raw, out language);
        }

        private static async Task<HttpResponseData> UnsupportedLanguageResponse(HttpRequestData request)
        {
            var badRequest = request.CreateResponse(HttpStatusCode.BadRequest);
            await badRequest.WriteAsJsonAsync(new
            {
                error = "Unsupported language.",
                supportedLanguages = SupportedLanguages.All,
                parameter = "language"
            });
            return badRequest;
        }
    }
}
