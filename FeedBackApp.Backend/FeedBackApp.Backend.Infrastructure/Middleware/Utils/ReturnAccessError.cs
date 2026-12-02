using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using System.Net;

namespace FeedBackApp.Backend.Infrastructure.Middleware.Utils
{
    public static class ReturnAccessError
    {
        public static async Task ExecuteAsync(FunctionContext context, HttpRequestData req, HttpStatusCode status, string message)
        {
            var response = req.CreateResponse(status);
            await response.WriteStringAsync(message);
            context.GetInvocationResult().Value = response;
        }
    }
}