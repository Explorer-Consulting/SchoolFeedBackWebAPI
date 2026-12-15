using Application.DTOs.Questionnaire;
using Application.DTOs.Survey;
using Application.Services;
using Application.Services.Interfaces;
using Application.Validation.CreateValidation;
using ApplicationEventWorkers.SelfOptIn; 
using Azure.Core.Serialization;
using Azure.Storage.Blobs;
using Azure.Storage.Queues;
using AzureFunctionsAPI.AzureEndPointReaction.Functions;
using FeedBackApp.Backend.Infrastructure.Configuration;
using FeedBackApp.Backend.Infrastructure.Email;
using FeedBackApp.Backend.Infrastructure.Middleware;
using FeedBackApp.Backend.Infrastructure.Middleware.Utils;
using FeedBackApp.Backend.Infrastructure.Persistence.BlobStorageInterface;
using FeedBackApp.Backend.Infrastructure.Persistence.Context;
using FeedBackApp.Backend.Infrastructure.Persistence.Repository;
using FeedBackApp.Core.Email;
using FeedBackApp.Core.Repositories;
using FluentValidation;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QuestPDF.Infrastructure;
using System.Text.Json;
using ApplicationEventWorkers.Notifications;

QuestPDF.Settings.License = LicenseType.Community;

// add Sentry before any particular job
SentrySdk.Init(options =>
{
    // A Sentry Data Source Name (DSN) is required.
    // See https://docs.sentry.io/product/sentry-basics/dsn-explainer/
    // You can set it in the SENTRY_DSN environment variable, or you can set it in code here.
    options.Dsn = Environment.GetEnvironmentVariable("SENTRY_DSN");

    // When debug is enabled, the Sentry client will emit detailed debugging information to the console.
    // This might be helpful, or might interfere with the normal operation of your application.
    // We enable it here for demonstration purposes when first trying Sentry.
    // You shouldn't do this in your applications unless you're troubleshooting issues with Sentry.
    options.Debug = true;

    // This option is recommended. It enables Sentry's "Release Health" feature.
    options.AutoSessionTracking = true;
});

SentrySdk.CaptureMessage("Hello Sentry");


// ──────────────────────────────────────────────────---
// 1) Modern isolated builder
// ─────────────────────────────────────────────────────
var builder = FunctionsApplication.CreateBuilder(args);

builder.Configuration.AddEnvironmentVariables();

builder.Configuration.AddJsonFile(
    Path.Combine(AppContext.BaseDirectory, "tenants.json"),
    optional: false,
    reloadOnChange: false
);


// Resolve the active tenant from environment variables (e.g. Azure App Settings).
// During local development, fall back to the frontend .env file if TENANT is not set.
// Load the corresponding tenant configuration from tenants.json.
// If no tenant is resolved, preserve the existing application settings.

var tenant = builder.Configuration["TENANT"]?
    .Trim()
    .ToUpperInvariant();

if (builder.Environment.IsDevelopment() &&
    string.IsNullOrWhiteSpace(tenant))
{
    // Locate the backend project directory regardless of
    // the working directory used by Azure Functions.
    DirectoryInfo? projectDir =
        new(builder.Environment.ContentRootPath);

    while (projectDir != null &&
        !File.Exists(Path.Combine(
            projectDir.FullName,
            "ApplicationEventWorkers.csproj")))
    {
        projectDir = projectDir.Parent;
    }

    var envPath = projectDir == null
        ? null
        : Path.GetFullPath(Path.Combine(
            projectDir.FullName,
            "..",
            "..",
            "FeedBackApp.Frontend",
            ".env"));

    if (File.Exists(envPath))
    {
        tenant = File.ReadLines(envPath)
            .Select(line => line.Split('=', 2))
            .Where(parts => parts.Length == 2 &&
                parts[0].Trim() == "TENANT")
            .Select(parts => parts[1]
                .Split('#', 2)[0]
                .Trim()
                .Trim('"', '\'')
                .ToUpperInvariant())
            .LastOrDefault();

        if (string.IsNullOrWhiteSpace(tenant))
        {
            tenant = "EXPLORER";
        }
    }
}

IConfigurationSection? tenantSection = null;

if (!string.IsNullOrWhiteSpace(tenant))
{
    tenantSection = builder.Configuration
        .GetSection($"Tenants:{tenant}");

    if (!tenantSection.Exists())
    {
        throw new InvalidOperationException(
            $"Unknown tenant: {tenant}"
        );
    }
}

// ─────────────────────────────────────────────────────
// 2) JSON serializer
// ─────────────────────────────────────────────────────
builder.Services.Configure<WorkerOptions>(o =>
{
    o.Serializer = new JsonObjectSerializer(
        new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
});

builder.Services
    .AddApplicationInsightsTelemetryWorkerService()
    .ConfigureFunctionsApplicationInsights();

// ─────────────────────────────────────────────────────
// 3) EF Core Cosmos – local.settings.json / Azure App Settings
// ─────────────────────────────────────────────────────

builder.Services.AddOptions<CosmosOptions>()
    .Configure<IConfiguration>((opt, cfg) => cfg.GetSection("Cosmos").Bind(opt))
    .Validate(o => !string.IsNullOrWhiteSpace(o.AccountEndpoint)
                && !string.IsNullOrWhiteSpace(o.AccountKey)
                && !string.IsNullOrWhiteSpace(o.DatabaseName)
                && !string.IsNullOrWhiteSpace(o.ContainerName),
        "Cosmos: AccountEndpoint, AccountKey, DatabaseName and ContainerName must all be set")
    .ValidateOnStart();

builder.Services.AddDbContext<AppDBContext>((sp, options) =>
{
    var cosmos = sp.GetRequiredService<IOptions<CosmosOptions>>().Value;
    options.UseCosmos(cosmos.AccountEndpoint, cosmos.AccountKey, cosmos.DatabaseName);
});

// ─────────────────────────────────────────────────────
// 4) Blob Storage – ReportStorage:ConnectionString, ReportStorage:ContainerName
// ─────────────────────────────────────────────────────
builder.Services.AddSingleton(sp =>
{
    var cs = builder.Configuration["ReportStorage:ConnectionString"];
    if (string.IsNullOrWhiteSpace(cs))
        throw new InvalidOperationException("Missing ReportStorage:ConnectionString");

    return new BlobServiceClient(cs);
});

builder.Services.AddSingleton<IBlobContext>(sp =>
{
    var serviceClient = sp.GetRequiredService<BlobServiceClient>();
    var containerName = builder.Configuration["ReportStorage:ContainerName"];

    if (string.IsNullOrWhiteSpace(containerName))
        throw new InvalidOperationException("Missing ReportStorage:ContainerName");

    return new BlobContext(serviceClient, containerName);
});

// ─────────────────────────────────────────────────────
// Self Opt-In
// ─────────────────────────────────────────────────────

builder.Services.AddOptions<SelfOptInJwtOptions>()
    .Configure<IConfiguration>((opt, cfg) =>
    {
        // pulled from "SelfOptInJwtOptions"
        cfg.GetSection("SelfOptInJwtOptions").Bind(opt); // enabled, issuer, audience and expiration in minutes
        opt.SigningKey = cfg["Jwt:SecretKey"]!;    // using jwt secret key
    })
    .Validate(o => !string.IsNullOrWhiteSpace(o.SigningKey) && o.SigningKey.Length >= 32,
        "SelfOptInJwt: SigningKey must be >= 32 chars")
    .ValidateOnStart();

builder.Services.AddSingleton<IOptInTokenService, OptInJwtService>();

builder.Services.AddSingleton(sp =>
{
    var conn = builder.Configuration["AzureWebJobsStorage"]
               ?? throw new InvalidOperationException("AzureWebJobsStorage missing.");
    var client = new QueueClient(conn, "optin-email-jobs",
        new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 });
    client.CreateIfNotExists();
    return client;
});

// ─────────────────────────────────────────────────────
// 5) Egyéb config ellenőrzés (JWT, Google, Email, AdminEmails)
// ─────────────────────────────────────────────────────
builder.Services.AddOptions<JwtOptions>()
    .Configure<IConfiguration>((opt, cfg) => cfg.GetSection("Jwt").Bind(opt))
    .Validate(o => !string.IsNullOrWhiteSpace(o.SecretKey) && o.SecretKey.Length >= 32,
        "Jwt: SecretKey must be >= 32 chars")
    .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer) && !string.IsNullOrWhiteSpace(o.Audience),
        "Jwt: Issuer and Audience must be set")
    .ValidateOnStart();

builder.Services.AddOptions<GoogleAuthOptions>()
    .Configure<IConfiguration>((opt, cfg) => cfg.GetSection("Google").Bind(opt))
    .Validate(o => !string.IsNullOrWhiteSpace(o.ClientId), "Google: ClientId must be set")
    .ValidateOnStart();

builder.Services.AddOptions<MicrosoftAuthOptions>()
    .Configure<IConfiguration>((opt, cfg) => cfg.GetSection("Microsoft").Bind(opt))
    .Validate(o => !string.IsNullOrWhiteSpace(o.ClientId), "Microsoft: ClientId must be set")
    .ValidateOnStart();

builder.Services.AddOptions<AuthorizationOptions>()
    .Configure<IConfiguration>((opt, cfg) =>
    {
        cfg.GetSection("Authorization").Bind(opt);

        tenantSection?
            .GetSection("Authorization")
            .Bind(opt);
    })
    .Validate(o => !o.UseUniversalStudentGroup ||
        !o.RequireStudentWhiteList,
        "UseUniversalStudentGroup requires RequireStudentWhiteList to be false.")
    .ValidateOnStart();

_ = builder.Configuration["Microsoft:ClientId"]
    ?? throw new InvalidOperationException("Missing Microsoft:ClientId");

_ = builder.Configuration["Microsoft:TenantId"]
    ?? "common";

_ = builder.Configuration["LinkedIn:ClientId"]
    ?? throw new InvalidOperationException("Missing LinkedIn:ClientId");

_ = builder.Configuration["LinkedIn:ClientSecret"]
    ?? throw new InvalidOperationException("Missing LinkedIn:ClientSecret");
    
_ = builder.Configuration["LinkedIn:RedirectUri"]
    ?? throw new InvalidOperationException("Missing LinkedIn:RedirectUri");

var rawAdminEmails = builder.Configuration["Authorization:AdminEmails"] ?? string.Empty;
var adminEmails = rawAdminEmails
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

_ = builder.Configuration["Email:FromAddress"]
    ?? throw new InvalidOperationException("Missing Email:FromAddress");

_ = builder.Configuration["Email:FromName"]
    ?? throw new InvalidOperationException("Missing Email:FromName");

_ = builder.Configuration["Email:AppPassword"]
    ?? throw new InvalidOperationException("Missing Email:AppPassword");

builder.Services.AddOptions<OtpOptions>()
    .Configure<IConfiguration>((opt, cfg) => cfg.GetSection("Otp").Bind(opt))
    .Validate(o => o.ExpirationMinutes > 0, "Otp: ExpirationMinutes must be positive")
    .ValidateOnStart();

builder.Services.AddOptions<FrontendOptions>()
    .Configure<IConfiguration>((opt, cfg) => cfg.GetSection("Frontend").Bind(opt))
    .Validate(o => !string.IsNullOrWhiteSpace(o.Url), "Frontend: Url must be set")
    .ValidateOnStart();

builder.Services.AddOptions<InstitutionOptions>()
    .Configure<IConfiguration>((opt, cfg) =>
    {
        cfg.GetSection("Institution").Bind(opt);

        tenantSection?
            .GetSection("Institution")
            .Bind(opt);
    })
    .Validate(o => !string.IsNullOrWhiteSpace(o.DisplayName),
        "Institution: DisplayName must be set")
    .Validate(o => !o.IsInstitutionEvaluation ||
        !string.IsNullOrWhiteSpace(o.EvaluationAspect),
        "EvaluationAspect must be set for institution evaluations")
    .Validate(o => !o.IsInstitutionEvaluation ||
        (System.Net.Mail.MailAddress.TryCreate(
            o.TechnicalEmail, out var address) &&
            address.Address == o.TechnicalEmail),
        "A valid TechnicalEmail is required for institution evaluations")
    .ValidateOnStart();

builder.Services.AddOptions<CorsOptions>()
    .Configure<IConfiguration>((opt, cfg) => cfg.GetSection("Cors").Bind(opt))
    .Validate(o => !string.IsNullOrWhiteSpace(o.AllowedOrigins), "Cors: AllowedOrigins must be set")
    .ValidateOnStart();

// Certificates – localon használod, Azure-on majd KeyVault lesz valószínűleg
var certLoadPath = builder.Configuration["Certificates:LoadPath"];


// ─────────────────────────────────────────────────────
// 6) Services & repositories
// ─────────────────────────────────────────────────────
builder.Services.AddScoped<ISurveyService, SurveyService>();
builder.Services.AddScoped<ISuggestionService, SuggestionService>();
builder.Services.AddScoped<IEvaluationService, EvaluationService>();
builder.Services.AddScoped<IQuestionnaireService, QuestionnaireService>();
builder.Services.AddSingleton<Application.Services.Interfaces.IOtpService, Application.Services.OtpService>();
builder.Services.AddScoped<IQuestionnaireRepository, QuestionnaireRepository>();
builder.Services.AddScoped<IEvaluationRepository, EvaluationRepository>();
builder.Services.AddScoped<IWhitelistRepository, WhitelistRepository>();
builder.Services.AddScoped<IEmailRepository, EmailRepository>();
builder.Services.AddScoped<ISuggestionRepository, SuggestionRepository>();

builder.Services.AddScoped<IReportRepository, ReportRepository>();
// --- Email Services ---
// Email configuration: Loaded from environment variables
builder.Services.AddSingleton<FeedBackApp.Core.Email.Configuration.EmailConfiguration>( sp =>
{
    var cfg  = sp.GetRequiredService<IConfiguration>();
    return new FeedBackApp.Core.Email.Configuration.EmailConfiguration
    {
        FromAddress = cfg["Email:FromAddress"]!,
        FromName = cfg["Email:FromName"]!,
        AppPassword = cfg["Email:AppPassword"]!,
        LeaderEmails = cfg["Authorization:AdminEmails"] ?? string.Empty
    };
});

// Email templates: Loaded at startup and cached in memory
// Templates are loaded once and reused for all email rendering operations
builder.Services.AddSingleton<IReadOnlyDictionary<string, Application.Email.Templates.EmailTemplate>>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var logger = sp.GetRequiredService<ILogger<Program>>();
    return Application.Email.Templates.EmailTemplateLoader.LoadTemplates(config, logger);
});

// Email template service: Renders templates with token replacement
builder.Services.AddScoped<Application.Email.Templates.IEmailTemplateService, Application.Email.Templates.EmailTemplateService>();

// Email content service: Creates email messages using templates (replaces Factory pattern)
builder.Services.AddScoped<Application.Email.IEmailContentService, Application.Email.EmailContentService>();

// Email sender: MailKit-based SMTP implementation
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();

builder.Services.AddScoped<IEmailService, EmailService>();

builder.Services.AddSingleton<ISuggestionNotificationQueue>(_ =>
{
    var conn = builder.Configuration["AzureWebJobsStorage"]
               ?? throw new InvalidOperationException("AzureWebJobsStorage missing.");
    var client = new QueueClient(conn, "suggestion-notifications",
        new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 });
    client.CreateIfNotExists();
    return new SuggestionNotificationQueue(client);
});

// --- Report Services ---
// Report service uses IBlobContext for blob storage operations
builder.Services.AddScoped<EmailSendingFunctions>();
builder.Services.AddScoped<AzureFunctionsAPI.AzureEndPointReaction.Functions.AuthFunctions>();
builder.Services.AddScoped<IReportService, ReportService>();    
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUserService, UserService>();

// ─────────────────────────────────────────────────────
// 8) Validators
// ─────────────────────────────────────────────────────
builder.Services.AddScoped<IValidator<CreateSurveyMetadataDTO>, CreateSurveyMetadataValidator>();
builder.Services.AddScoped<IValidator<MetaTeacherDTO>, MetaTeacherValidator>();
builder.Services.AddScoped<IValidator<QuestionnaireCreationParamDTO>, QuestionnaireCreationParamValidator>();
builder.Services.AddScoped<IValidator<QuestionnaireDTO>, QuestionnaireValidator>();
builder.Services.AddScoped<IValidator<QuestionTemplateDTO>, QuestionTemplateValidator>();
builder.Services.AddScoped<IValidator<StudentSetDTO>, StudentSetValidator>();


builder.Services.AddSingleton<AdminOnlyMiddleware>();
builder.Services.AddSingleton<StudentOnlyMiddleware>();
builder.Services.AddSingleton<MiddlewareSelector>();
builder.Services.AddSingleton<JwtRoleValidator>();

builder
    .UseMiddleware<MiddlewareSelector>();

// ─────────────────────────────────────────────────────
// 10) Build, DB init, Run
// ─────────────────────────────────────────────────────
var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDBContext>();
    await db.Database.EnsureCreatedAsync();
}

app.Run();