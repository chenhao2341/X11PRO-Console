using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace X11App
{
    internal static class UpdatesChecks
    {
        private static int checks;

        private static void Expect(bool condition, string description)
        {
            if (!condition) throw new Exception(description);
            checks++;
        }

        private sealed class Handler : HttpMessageHandler
        {
            internal int Calls;
            private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send;
            internal Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) { this.send = send; }
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                Interlocked.Increment(ref Calls);
                Expect(request.Method == HttpMethod.Get && request.Headers.Authorization == null &&
                    !request.Headers.Contains("Cookie") && request.Content == null, "anonymous metadata GET");
                return send(request, token);
            }
        }

        private static HttpResponseMessage Json(string body)
        {
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }

        private static HttpResponseMessage Release(string tag, bool mirror, string body)
        {
            var data = new Dictionary<string, object> { { "tag_name", tag }, { "prerelease", false },
                { "body", body }, { "html_url", "https://example.invalid/" } };
            if (mirror) data["release_status"] = "latest";
            else data["draft"] = false;
            return Json(new JavaScriptSerializer().Serialize(data));
        }

        private static void CheckSemVer()
        {
            string[] ordered = { "1.0.0-alpha", "1.0.0-alpha.1", "1.0.0-alpha.beta", "1.0.0-beta",
                "1.0.0-beta.2", "1.0.0-beta.11", "1.0.0-rc.1", "v1.0.0", "V1.0.1+build.01", "1.10.0", "2.0.0",
                "9999999999999999999999.0.0" };
            for (int i = 1; i < ordered.Length; i++)
                Expect(ReleaseVersionNumber.Parse(ordered[i - 1]).CompareTo(ReleaseVersionNumber.Parse(ordered[i])) < 0,
                    "SemVer ordering: " + ordered[i]);
            Expect(ReleaseVersionNumber.Parse("1.5.0+001").CompareTo(ReleaseVersionNumber.Parse("V1.5.0+prod")) == 0,
                "build metadata ignored");
            foreach (string invalid in new[] { null, "", "1.2", "1.2.3.4", "01.2.3", "1.02.3", "1.2.03",
                "1.2.3-02", "1.2.3-", "1.2.3-rc..1", "1.2.3+", "1.2.3+x/extra", " v1.2.3", "v1.2.3\n",
                "1.2.３", new string('1', 129) })
                Expect(ReleaseVersionNumber.Parse(invalid) == null, "invalid SemVer: " + invalid);
        }

        private static async Task<ReleaseCheckResult> WithSources(string local, Func<HttpResponseMessage> primary,
            Func<HttpResponseMessage> mirror, int count)
        {
            var handler = new Handler((request, token) =>
            {
                bool first = request.RequestUri.AbsoluteUri == ManualUpdateService.GitHubApi;
                Expect(first || request.RequestUri.AbsoluteUri == ManualUpdateService.GitCodeApi, "only two approved endpoints");
                Expect(first == request.Headers.Contains("X-GitHub-Api-Version"), "provider-specific request headers");
                return Task.FromResult(first ? primary() : mirror());
            });
            using (var client = new HttpClient(handler))
            {
                var service = new ManualUpdateService(local, client);
                Expect(handler.Calls == 0, "service construction has no network I/O");
                var result = await service.CheckAsync();
                Expect(handler.Calls == count, "number of HTTP requests");
                return result;
            }
        }

        private static HttpResponseMessage Never() { throw new Exception("unexpected HTTP request"); }
        private static HttpResponseMessage Mirror() { return Release("v1.4.1", true, "镜像说明"); }
        private static HttpResponseMessage NoRecord() { return new HttpResponseMessage(HttpStatusCode.NotFound); }

        private static async Task CheckResults()
        {
            foreach (string status in new[] { "available", "current", "ahead" })
            {
                string local = status == "available" ? "1.5.0-rc.2" : status == "current" ? "1.5.0+local" : "1.10.0";
                var result = await WithSources(local, () => Release("v1.5.0", false, "<img src=x> plain text"), Never, 1);
                Expect(result.source == "GitHub" && result.tag == "v1.5.0" && result.status == status &&
                    result.notes == "<img src=x> plain text" && result.notice == "", "valid primary release: " + status);
            }
            var invalidLocal = await WithSources("development", Never, Never, 0);
            Expect(invalidLocal.status == "unavailable", "invalid installed version cannot report current");
            var limited = await WithSources("1.5.0", delegate {
                var reply = new HttpResponseMessage(HttpStatusCode.Forbidden);
                reply.Headers.Add("X-RateLimit-Remaining", "0");
                return reply;
            }, Mirror, 2);
            Expect(limited.source == "GitCode" && limited.status == "ahead" && limited.notes == "镜像说明" &&
                limited.notice.Contains("403") && limited.notice.Contains("限制"), "rate-limited primary falls back with attribution");
            foreach (string invalid in new[] {
                "{\"tag_name\":\"v2.0.0\",\"prerelease\":false,\"draft\":true}",
                "{\"tag_name\":\"v2.0.0\",\"prerelease\":true,\"draft\":false}",
                "{\"tag_name\":\"v2.0.0-rc.1\",\"prerelease\":false,\"draft\":false}",
                "{\"tag_name\":\"v2.0.0\",\"prerelease\":false}",
                "{\"tag_name\":\"v2.0.0\",\"prerelease\":\"false\",\"draft\":false}",
                "{\"tag_name\":\"latest\",\"prerelease\":false,\"draft\":false}", "null", "[]", "{"
            })
            {
                var result = await WithSources("1.4.1", () => Json(invalid), Mirror, 2);
                Expect(result.status == "current" && result.source == "GitCode" && result.notice.Contains("GitHub"),
                    "unusable primary metadata cannot publish a version");
            }
            foreach (string invalid in new[] {
                "{\"tag_name\":\"v2.0.0\",\"prerelease\":false,\"release_status\":\"pre\"}",
                "{\"tag_name\":\"v2.0.0\",\"prerelease\":false}",
                "{\"tag_name\":\"v2.0.0\",\"prerelease\":false,\"release_status\":\"latest\",\"draft\":true}",
                "{\"tag_name\":\"v2.0.0-rc.2\",\"prerelease\":false,\"release_status\":\"latest\"}"
            })
            {
                var result = await WithSources("1.4.1", NoRecord, () => Json(invalid), 2);
                Expect(result.status == "unavailable" && result.notice.Contains("GitCode"), "reject unpublished mirror metadata");
            }
            Func<HttpResponseMessage> offline = () => { throw new HttpRequestException("private network detail"); };
            var failed = await WithSources("1.5.0", offline, offline, 2);
            Expect(failed.status == "unavailable" && failed.tag == null && failed.notice.Contains("GitHub") &&
                failed.notice.Contains("GitCode") && !failed.notice.Contains("private"), "offline is distinct from current");
            var throttled = await WithSources("1.5.0", () => new HttpResponseMessage((HttpStatusCode)429),
                () => new HttpResponseMessage(HttpStatusCode.Unauthorized), 2);
            Expect(throttled.notice.Contains("429") && throttled.notice.Contains("401"), "operator can identify service failures");
            var redirect = await WithSources("1.5.0", () => new HttpResponseMessage(HttpStatusCode.Redirect), NoRecord, 2);
            Expect(redirect.status == "unavailable" && redirect.notice.Contains("302"), "redirect is unavailable");
            var wrongType = await WithSources("1.5.0", () => new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new StringContent("<html></html>", Encoding.UTF8, "text/html") }, NoRecord, 2);
            Expect(wrongType.notice.Contains("JSON"), "HTML instead of metadata");
            var large = await WithSources("1.5.0", () => Json(new string(' ', ManualUpdateService.MaxResponseBytes + 1)), NoRecord, 2);
            Expect(large.notice.Contains("大小"), "bound declared length");
            var chunked = await WithSources("1.5.0", LargeChunkedResponse, NoRecord, 2);
            Expect(chunked.notice.Contains("大小"), "bound streamed length");
            string notes = new string('x', ManualUpdateService.MaxNotesChars - 1) + "\U0001F40D!";
            var capped = await WithSources("1.4.1", () => Release("v1.5.0", false, notes), Never, 1);
            Expect(capped.notes.Contains("完整说明") && !capped.notes.Contains("!") && !capped.notes.Contains("\ud83d"),
                "bounded notes preserve valid Unicode");
        }

        private sealed class UnseekableStream : MemoryStream
        {
            internal UnseekableStream(byte[] data) : base(data) { }
            public override bool CanSeek { get { return false; } }
        }

        private static HttpResponseMessage LargeChunkedResponse()
        {
            var content = new StreamContent(new UnseekableStream(new byte[ManualUpdateService.MaxResponseBytes + 1]));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        }

        private static async Task CheckTiming()
        {
            var handler = new Handler(async (request, token) => {
                await Task.Delay(Timeout.Infinite, token);
                return Never();
            });
            using (var client = new HttpClient(handler))
            {
                var service = new ManualUpdateService("1.5.0", client, TimeSpan.FromMilliseconds(40));
                var result = await service.CheckAsync();
                Expect(handler.Calls == 2 && result.status == "unavailable" && result.notice.Contains("超时"), "bounded source timeout");
            }
            var ready = new TaskCompletionSource<HttpResponseMessage>();
            var concurrent = new Handler((request, token) => ready.Task);
            using (var client = new HttpClient(concurrent))
            {
                var service = new ManualUpdateService("1.4.1", client);
                Task<ReleaseCheckResult> first = service.CheckAsync(), second = service.CheckAsync();
                Expect(Object.ReferenceEquals(first, second), "in-flight checks coalesce");
                ready.SetResult(Release("1.4.1", false, null));
                Expect((await first).status == "current" && (await second).notes == "" && concurrent.Calls == 1,
                    "coalesced call finishes with one request");
            }
        }

        private static void CheckPages()
        {
            Expect(ManualUpdateService.ReleasePage("GitHub") == "https://github.com/chenhao2341/X11PRO-Console/releases", "GitHub page");
            Expect(ManualUpdateService.ReleasePage("GitCode") == "https://gitcode.com/gcw_1yYJM2VV/X11PRO-Console/releases", "GitCode page");
            foreach (string invalid in new[] { null, "github", "https://github.com/chenhao2341/X11PRO-Console/releases",
                "file:///C:/example", "https://example.invalid", "GitCode/../../" })
            {
                bool rejected = false;
                try { ManualUpdateService.ReleasePage(invalid); }
                catch (ArgumentException) { rejected = true; }
                Expect(rejected, "unapproved launch target rejected");
            }
        }

        public static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            try
            {
                CheckSemVer();
                CheckResults().GetAwaiter().GetResult();
                CheckTiming().GetAwaiter().GetResult();
                CheckPages();
                Console.WriteLine("Manual update checks PASS ({0} assertions, offline)", checks);
                if (args.Length == 2 && args[0] == "--live")
                {
                    var timer = Stopwatch.StartNew();
                    var release = new ManualUpdateService(args[1]).CheckAsync().GetAwaiter().GetResult();
                    Console.WriteLine("Live check: installed={0}, source={1}, tag={2}, status={3}, notesChars={4}, elapsedMs={5}, notice={6}",
                        args[1], release.source, release.tag, release.status, (release.notes ?? "").Length, timer.ElapsedMilliseconds, release.notice);
                    return release.status == "unavailable" ? 1 : 0;
                }
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
