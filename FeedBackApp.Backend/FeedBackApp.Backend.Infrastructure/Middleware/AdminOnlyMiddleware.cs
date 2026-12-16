using FeedBackApp.Backend.Infrastructure.Middleware.Utils;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;
using System.Net;
using System.Security.Claims;

namespace FeedBackApp.Backend.Infrastructure.Middleware
{
    public class AdminOnlyMiddleware : IFunctionsWorkerMiddleware
    {
        private readonly JwtRoleValidator _jwtRoleValidator;
        private const string JwtCookieName = AuthCookie.Name; // Name of the cookie containing the token

        public AdminOnlyMiddleware(JwtRoleValidator jwtRoleValidator)
        {
            _jwtRoleValidator = jwtRoleValidator;
        }
        public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
        {
            var httpRequestData = await context.GetHttpRequestDataAsync();

            if (httpRequestData == null)
            {
                await next(context);
                return;
            }

        
            const string requiredRole = "Admin";

            var token = httpRequestData.Cookies.FirstOrDefault(cookie => cookie.Name == JwtCookieName)?.Value;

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
    }
}
