using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

static class Google {
    static readonly HttpClient Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) {
        Timeout = TimeSpan.FromSeconds(15)
    };

    public static HttpRequestMessage Request(string text, string key,string language="en-US") {
        var request = new HttpRequestMessage(HttpMethod.Post,
            "https://translation.googleapis.com/language/translate/v2");
        request.Headers.Add("X-Goog-Api-Key", key);
        var body = new JavaScriptSerializer().Serialize(new { q = text, source = OcrLanguage.Code(language), target = "zh-CN", format = "text" });
        request.Content = new StringContent(body,Encoding.UTF8,"application/json");
        return request;
    }

    public class Response { public Data data { get; set; } }
    public class Data { public Translation[] translations { get; set; } }
    public class Translation { public string translatedText { get; set; } }

    public static string Parse(string body) {
        return new JavaScriptSerializer().Deserialize<Response>(body).data.translations[0].translatedText;
    }
    public static async Task<string> Translate(string text, string key, CancellationToken token,string language="en-US") {
        using (var request = Request(text,key,language))
        using (var response = await Client.SendAsync(request,token)) {
            switch ((int)response.StatusCode) {
                case 400: case 401: throw new Exception("请检查 API Key 和文字长度。");
                case 403: throw new Exception("访问被拒绝，请检查 API 授权、结算和配额。");
                case 429: throw new Exception("请求过于频繁或配额已用完，请稍后重试。");
            }
            if (!response.IsSuccessStatusCode) throw new Exception("翻译失败，HTTP " + (int)response.StatusCode);
            try { return Parse(await response.Content.ReadAsStringAsync()); }
            catch { throw new Exception("无法读取 Google 返回的译文。"); }
        }
    }
}
