using FeedBackApp.Backend.Infrastructure.Middleware.Utils;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace FeedBackApp.Backend.Infrastructure.Middleware
{
    public class AdminOnlyMiddleware : IFunctionsWorkerMiddleware
    {
        private readonly JwtRoleValidator _jwtRoleValidator;
        private readonly IConfiguration _configuration;

        public AdminOnlyMiddleware(
            JwtRoleValidator jwtRoleValidator,
            IConfiguration configuration)
        {
            _jwtRoleValidator = jwtRoleValidator;
            _configuration = configuration;
        }

        public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
        {
            var httpRequestData = await context.GetHttpRequestDataAsync();
            if (httpRequestData == null)
            {
                await next(context);
                return;
            }

            // Allow validator authentication only for QR validation.
            if (context.FunctionDefinition.Name == "ValidateQuestionnaire"
                && string.Equals(
                    httpRequestData.Method,
                    "PATCH",
                    StringComparison.OrdinalIgnoreCase)
                && httpRequestData.Headers.Contains("X-Validator-Key"))
            {
                if (!IsValidValidatorKey(httpRequestData))
                {
                    await ReturnAccessError.ExecuteAsync(
                        context,
                        httpRequestData,
                        HttpStatusCode.Unauthorized,
                        "Érvénytelen validátorkulcs.");

                    return;
                }

                await next(context);
                return;
            }

            const string requiredRole = "Admin";

            var token = AuthCookie.SelectToken(httpRequestData.Cookies.Select(cookie => (cookie.Name, cookie.Value)));

            var principal = string.IsNullOrWhiteSpace(token)
                ? null
                : _jwtRoleValidator.ValidateToken(token);

            if (principal == null)
            {
                await ReturnAccessError.ExecuteAsync(
                    context, httpRequestData, HttpStatusCode.Unauthorized,
                    "A folytatáshoz jelentkezz be újra.");
                return;
            }

            if (principal.FindFirst(ClaimTypes.Role)?.Value != requiredRole)
            {
                await ReturnAccessError.ExecuteAsync(
                    context, httpRequestData, HttpStatusCode.Forbidden,
                    "A jelenlegi fiókkal ez az oldal nem érhető el.");
                return;
            }

            context.Items["User"] = principal;
            await next(context);
        }

        private bool IsValidValidatorKey(HttpRequestData request)
        {
            var expectedKey = _configuration["Validator:ApiKey"];

            if (string.IsNullOrWhiteSpace(expectedKey))
                return false;

            if (!request.Headers.TryGetValues(
                "X-Validator-Key", out var values))
                return false;

            var keys = values.ToArray();

            if (keys.Length != 1 || string.IsNullOrWhiteSpace(keys[0]))
                return false;

            var providedKey = keys[0];

            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expectedKey),
                Encoding.UTF8.GetBytes(providedKey));
        }
    }
}
