using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace X11App
{
    internal sealed class ReleaseCheckResult
    {
        public string status { get; set; }
        public string source { get; set; }
        public string tag { get; set; }
        public string notes { get; set; }
        public string notice { get; set; }
    }

    internal sealed class ManualUpdateService
    {
        internal const string GitHubApi = "https://api.github.com/repos/chenhao2341/X11PRO-Console/releases/latest";
        internal const string GitCodeApi = "https://api.gitcode.com/api/v5/repos/gcw_1yYJM2VV/X11PRO-Console/releases/latest?type=latest";
        internal const int MaxResponseBytes = 256 * 1024;
        internal const int MaxNotesChars = 6000;
        private static readonly Lazy<HttpClient> PublicClient = new Lazy<HttpClient>(() => new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseDefaultCredentials = false,
            // A plain csc-built .NET Framework executable otherwise defaults to SSL 3.0 / TLS 1.0.
            SslProtocols = SslProtocols.Tls12
        }));
        private readonly HttpClient client;
        private readonly TimeSpan sourceTimeout;
        private readonly ReleaseVersionNumber installed;
        private readonly object gate = new object();
        private Task<ReleaseCheckResult> pending;

        internal ManualUpdateService(string installedVersion, HttpClient client = null, TimeSpan? timeout = null)
        {
            installed = ReleaseVersionNumber.Parse(installedVersion);
            this.client = client;
            sourceTimeout = timeout ?? TimeSpan.FromSeconds(6);
        }

        internal Task<ReleaseCheckResult> CheckAsync()
        {
            lock (gate)
            {
                if (pending == null || pending.IsCompleted)
                    pending = Task.Run<ReleaseCheckResult>(new Func<Task<ReleaseCheckResult>>(CheckSourcesAsync));
                return pending;
            }
        }

        private async Task<ReleaseCheckResult> CheckSourcesAsync()
        {
            if (installed == null)
                return new ReleaseCheckResult { status = "unavailable", notice = "当前程序的版本号无法识别。" };

            var failures = new List<string>();
            foreach (string source in new[] { "GitHub", "GitCode" })
            {
                using (var deadline = new CancellationTokenSource(sourceTimeout))
                {
                    try
                    {
                        string json = await FetchReleaseAsync(source, deadline.Token).ConfigureAwait(false);
                        var result = ParseRelease(source, json);
                        result.notice = String.Join("。", failures);
                        return result;
                    }
                    catch (Exception ex)
                    {
                        string reason;
                        if (deadline.IsCancellationRequested || ex is OperationCanceledException)
                            reason = "请求超时";
                        else if (ex is InvalidDataException) reason = ex.Message;
                        else if (ex is HttpRequestException || ex is IOException)
                            reason = "连接失败，请检查网络或代理";
                        else throw;
                        failures.Add(source + " " + reason);
                    }
                }
            }
            return new ReleaseCheckResult { status = "unavailable", notice = String.Join("。", failures) };
        }

        private async Task<string> FetchReleaseAsync(string source, CancellationToken cancellation)
        {
            bool primary = source == "GitHub";
            using (var request = new HttpRequestMessage(HttpMethod.Get, primary ? GitHubApi : GitCodeApi))
            {
                request.Headers.UserAgent.ParseAdd("X11PRO-Console");
                request.Headers.Accept.ParseAdd(primary ? "application/vnd.github+json" : "application/json");
                if (primary) request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
                using (var response = await (client ?? PublicClient.Value)
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false))
                {
                    if (response.StatusCode != HttpStatusCode.OK)
                        throw new InvalidDataException(HttpProblem(response));
                    var type = response.Content.Headers.ContentType;
                    string media = type == null ? "" : type.MediaType;
                    if (!String.Equals(media, "application/json", StringComparison.OrdinalIgnoreCase) &&
                        !media.EndsWith("+json", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("未返回 JSON 发行记录");
                    if (response.Content.Headers.ContentLength > MaxResponseBytes)
                        throw new InvalidDataException("发行记录超过大小限制");

                    using (cancellation.Register(response.Dispose))
                    using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var buffer = new MemoryStream())
                    {
                        byte[] block = new byte[8192];
                        int count;
                        while ((count = await stream.ReadAsync(block, 0, block.Length, cancellation).ConfigureAwait(false)) != 0)
                        {
                            if (buffer.Length + count > MaxResponseBytes)
                                throw new InvalidDataException("发行记录超过大小限制");
                            buffer.Write(block, 0, count);
                        }
                        try { return new UTF8Encoding(false, true).GetString(buffer.ToArray()).TrimStart('\uFEFF'); }
                        catch (DecoderFallbackException) { throw new InvalidDataException("发行记录的文本编码无效"); }
                    }
                }
            }
        }

        private static string HttpProblem(HttpResponseMessage response)
        {
            int code = (int)response.StatusCode;
            IEnumerable<string> remaining;
            if (code == 429 || (code == 403 && (response.Headers.RetryAfter != null ||
                (response.Headers.TryGetValues("X-RateLimit-Remaining", out remaining) && remaining.Contains("0")))))
                return "已限制请求次数（HTTP " + code + "）";
            if (code == 401) return "要求身份验证（HTTP 401）";
            if (code == 403) return "访问被拒绝（HTTP 403）";
            if (code == 404) return "未找到公开正式版（HTTP 404）";
            if (code >= 300 && code < 400) return "返回了重定向（HTTP " + code + "）";
            return "服务暂不可用（HTTP " + code + "）";
        }

        private ReleaseCheckResult ParseRelease(string source, string json)
        {
            Dictionary<string, object> data;
            try
            {
                var serializer = new JavaScriptSerializer { MaxJsonLength = MaxResponseBytes, RecursionLimit = 32 };
                data = serializer.DeserializeObject(json) as Dictionary<string, object>;
            }
            catch (ArgumentException) { throw new InvalidDataException("发行记录格式无效"); }
            catch (InvalidOperationException) { throw new InvalidDataException("发行记录格式无效"); }

            object pre, draft, tagValue, status;
            if (data == null || !data.TryGetValue("prerelease", out pre) || !(pre is bool) ||
                !data.TryGetValue("tag_name", out tagValue) || !(tagValue is string))
                throw new InvalidDataException("发行记录缺少有效版本或发布状态");
            bool hasDraft = data.TryGetValue("draft", out draft);
            if ((source == "GitHub" && !hasDraft) || (hasDraft && !(draft is bool)))
                throw new InvalidDataException("发行记录缺少有效草稿状态");
            if ((bool)pre || (hasDraft && (bool)draft) || (source == "GitCode" &&
                (!data.TryGetValue("release_status", out status) || !Object.Equals(status, "latest"))))
                throw new InvalidDataException("未提供公开正式版");

            string tag = (string)tagValue;
            var latest = ReleaseVersionNumber.Parse(tag);
            if (latest == null) throw new InvalidDataException("发行标签的版本号无效");
            if (latest.IsPreRelease) throw new InvalidDataException("发行标签属于预发行版");
            int comparison = latest.CompareTo(installed);

            object body;
            string notes = data.TryGetValue("body", out body) ? (body as string ?? "") : "";
            if (notes.Length > MaxNotesChars)
            {
                int length = Char.IsHighSurrogate(notes[MaxNotesChars - 1]) ? MaxNotesChars - 1 : MaxNotesChars;
                notes = notes.Substring(0, length) + "\n…完整说明见发行页。";
            }
            return new ReleaseCheckResult
            {
                status = comparison > 0 ? "available" : comparison < 0 ? "ahead" : "current",
                source = source, tag = tag, notes = notes.Trim()
            };
        }

        internal static string ReleasePage(string source)
        {
            switch (source)
            {
                case "GitHub": return "https://github.com/chenhao2341/X11PRO-Console/releases";
                case "GitCode": return "https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases";
                default: throw new ArgumentException("请选择项目的 GitHub 或 GitCode 发行页。");
            }
        }

        internal static void OpenReleasePage(string source)
        {
            string page = ReleasePage(source);
            try
            {
                using (Process.Start(new ProcessStartInfo(page) { UseShellExecute = true })) { }
            }
            catch (Win32Exception) { throw new InvalidOperationException("系统未能打开发行页，请检查默认浏览器设置。"); }
        }
    }
}
