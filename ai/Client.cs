using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Clementia
{
    internal sealed class PlanError : Exception
    {
        public PlanError(string message, params object[] args) : base(Lang.Get(message, args)) { }
    }

    internal static class Client
    {
        private static readonly HttpClient Http = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false, UseCookies = false
        }) { Timeout = TimeSpan.FromSeconds(90), MaxResponseContentBufferSize = 512 * 1024 };

        public static string Model(State s) { return s.Provider == "DeepSeek" ? s.DeepModel : s.OpenModel; }

        internal static string Body(State s, DateTime now, string prompt, bool carry)
        {
            var body = new Dictionary<string, object> {
                { "model", Model(s) },
                { "messages", new[] {
                    new { role = "system", content = Plan.Instructions(s.Language, now) },
                    new { role = "user", content = Plan.Input(s, now, prompt, carry) }
                } },
                { "response_format", Plan.Format(s.Provider) }
            };
            if (s.Provider == "OpenAI") body.Add("store", false);
            else body.Add("thinking", new { type = "disabled" });
            return new JavaScriptSerializer().Serialize(body);
        }

        // A connection test only requests model metadata. Only an explicit submission includes tasks.
        public static async Task<string> Send(string provider, string body, CancellationToken cancel)
        {
            string host = provider == "OpenAI" ? "https://api.openai.com/v1/" : "https://api.deepseek.com/";
            bool test = body == null;
            using (var request = new HttpRequestMessage(test ? HttpMethod.Get : HttpMethod.Post,
                host + (test ? "models" : "chat/completions")))
            {
                if (!Keys.Exists(provider)) throw new PlanError("Save a {0} key under Settings → AI first.", provider);
                try { request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Keys.Read(provider)); }
                catch { throw new PlanError("The saved key is unavailable. Check the Windows account and key permissions."); }
                if (!test) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
                using (var response = await Http.SendAsync(request, cancel))
                {
                    int code = (int)response.StatusCode;
                    if (code == 401 || code == 403) throw new PlanError("Access denied. Check this provider’s key and permissions.");
                    if (code == 429) throw new PlanError("The provider’s usage limit was reached. Check your quota or try later.");
                    if (!response.IsSuccessStatusCode) throw new PlanError("The provider returned HTTP {0}. Check your model and try again.", code);
                    if (test) return null;
                    return Extract(await response.Content.ReadAsStringAsync());
                }
            }
        }

        internal static string Extract(string json)
        {
            Reply result;
            try { result = new JavaScriptSerializer().Deserialize<Reply>(json); }
            catch (Exception) { throw new PlanError("The provider returned an unreadable response."); }
            var first = result != null && result.choices != null && result.choices.Length > 0 ? result.choices[0] : null;
            if (first != null && !String.IsNullOrEmpty(first.finish_reason) && first.finish_reason != "stop")
                throw new PlanError("The reply ended before a complete plan was returned. Try a shorter request.");
            if (first == null || first.message == null || !String.IsNullOrWhiteSpace(first.message.refusal) ||
                String.IsNullOrWhiteSpace(first.message.content))
                throw new PlanError("No plan was returned. Please try again.");
            string text = first.message.content.Trim().TrimStart('\uFEFF');
            int start = text.IndexOf('\n') + 1;
            if (text.StartsWith("```") && text.EndsWith("```") && start > 0 && text.Length >= start + 3)
                text = text.Substring(start, text.Length - start - 3).Trim();
            return text;
        }

        private sealed class Reply { public Choice[] choices { get; set; } }
        private sealed class Choice { public string finish_reason { get; set; } public Message message { get; set; } }
        private sealed class Message { public string content { get; set; } public string refusal { get; set; } }
    }
}
