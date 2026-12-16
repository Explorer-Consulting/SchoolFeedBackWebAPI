using System.Net;
using System.Text;
using ValidatorMobileApp.Config;

namespace ValidatorMobileApp.Rest
{
    public class RestService
    {
        private static readonly CookieContainer CookieContainer = new();

        private static readonly HttpClientHandler Handler = new()
        {
            CookieContainer = CookieContainer,
            UseCookies = true,
            AllowAutoRedirect = false
        };

        private static readonly HttpClient _client = new(Handler);

        public static async Task<string> ValidateFromQRCodeAsync(string token)
        {
            var baseUrl = AppConfig.BaseUrl;

#if !DEBUG
                CookieContainer.Add(new Uri(baseUrl), new Cookie("token", AppConfig.ApiKey));
#endif

            var url = $"{baseUrl}/api/questionnaires/{token}/validate";
            Uri uri = new Uri(string.Format(url, string.Empty));
            try
            {
                StringContent content = new StringContent(token, Encoding.UTF8, "application/json");

#if DEBUG
                if (uri.Scheme != Uri.UriSchemeHttps ||
                    string.IsNullOrWhiteSpace(AppConfig.ApiKey))
                {
                    return "error";
                }

                using var request = new HttpRequestMessage(HttpMethod.Patch, uri);
                request.Content = content;
                request.Headers.Add("X-Validator-Key", AppConfig.ApiKey);

                using var response = await _client.SendAsync(request);
#else
using var response = await _client.PatchAsync(uri, content);
#endif

                return response.IsSuccessStatusCode ? "success" : "fail";
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
                return "error";
            }
        }
    }
}
