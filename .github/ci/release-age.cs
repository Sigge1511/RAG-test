// Fails when a tool or library that CI uses is younger than the minimum age, or when a pinned
// commit is not the signed release it claims to be.
// Usage, from the repository root: dotnet run .github/ci/release-age.cs -- <output.json>
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

const int MinimumAgeDays = 14;
var cutoff = DateTimeOffset.UtcNow.AddDays(-MinimumAgeDays);
var output = args.Length > 0 ? args[0] : "release-age.json";
var findings = new ConcurrentBag<(string Title, string Location)>();
var checkedCount = 0;

using var http = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All });
http.DefaultRequestHeaders.UserAgent.ParseAdd("release-age-check");

// NuGet: everything in the lock file, plus the MSBuild SDK and local tools that are not listed there.
var nuget = new HashSet<(string Id, string Version)>();
using (var lockFile = JsonDocument.Parse(File.ReadAllText("RAG-SSC.Server/packages.lock.json")))
{
    foreach (var framework in lockFile.RootElement.GetProperty("dependencies").EnumerateObject())
    {
        foreach (var package in framework.Value.EnumerateObject())
        {
            if (package.Value.GetProperty("type").GetString() != "Project")
            {
                nuget.Add((package.Name, package.Value.GetProperty("resolved").GetString()!));
            }
        }
    }
}

var msbuildSdk = XDocument.Load("rag-ssc.client/rag-ssc.client.esproj").Root!.Attribute("Sdk")!.Value.Split('/');
nuget.Add((msbuildSdk[0], msbuildSdk[1]));

using (var tools = JsonDocument.Parse(File.ReadAllText("dotnet-tools.json")))
{
    foreach (var tool in tools.RootElement.GetProperty("tools").EnumerateObject())
    {
        nuget.Add((tool.Name, tool.Value.GetProperty("version").GetString()!));
    }
}

await Parallel.ForEachAsync(nuget, new ParallelOptions { MaxDegreeOfParallelism = 8 }, async (package, _) =>
    await Check($"NuGet {package.Id} {package.Version}", "NuGet", () => NuGetDate(package.Id, package.Version)));

// npm: everything in the lock file.
var npm = new HashSet<(string Name, string Version)>();
using (var lockFile = JsonDocument.Parse(File.ReadAllText("rag-ssc.client/package-lock.json")))
{
    foreach (var entry in lockFile.RootElement.GetProperty("packages").EnumerateObject())
    {
        var at = entry.Name.LastIndexOf("node_modules/", StringComparison.Ordinal);
        if (at < 0 || entry.Value.TryGetProperty("link", out _))
        {
            continue;
        }

        var name = entry.Value.TryGetProperty("name", out var alias)
            ? alias.GetString()!
            : entry.Name[(at + "node_modules/".Length)..];

        if (entry.Value.TryGetProperty("resolved", out var resolved)
            && !resolved.GetString()!.StartsWith("https://registry.npmjs.org/", StringComparison.Ordinal))
        {
            findings.Add(($"npm {name} is not installed from the npm registry", "package-lock.json"));
        }

        npm.Add((name, entry.Value.GetProperty("version").GetString()!));
    }
}

await Parallel.ForEachAsync(npm.GroupBy(p => p.Name), new ParallelOptions { MaxDegreeOfParallelism = 8 }, async (group, _) =>
{
    Task<JsonElement>? packument = null;
    foreach (var (name, version) in group)
    {
        await Check($"npm {name} {version}", "package-lock.json", async () =>
            (await (packument ??= GetJson($"https://registry.npmjs.org/{name}")))
                .GetProperty("time").GetProperty(version).GetDateTimeOffset());
    }
});

// GitHub Actions: pinned to the commit of a release, and that commit is signed.
var uses = new Regex(@"uses:\s*(?<repo>[\w.-]+/[\w.-]+)(/[^@\s]+)?@(?<ref>\S+)([ \t]+#[ \t]*(?<tag>\S+))?");
var actions = Directory.GetFiles(".github/workflows", "*.y*ml")
    .SelectMany(file => uses.Matches(File.ReadAllText(file)))
    .Select(m => (Repo: m.Groups["repo"].Value, Ref: m.Groups["ref"].Value, Tag: m.Groups["tag"].Value))
    .Distinct();

foreach (var action in actions)
{
    if (!Regex.IsMatch(action.Ref, "^[0-9a-f]{40}$") || action.Tag.Length == 0)
    {
        findings.Add(($"{action.Repo}@{action.Ref} is not pinned to a commit SHA with a version comment", "workflow"));
        continue;
    }

    await CheckRelease(action.Repo, action.Tag);
    await Check($"{action.Repo} {action.Tag} commit", "workflow", async () =>
    {
        var commit = await Commit(action.Repo, action.Tag);
        if (commit.Sha != action.Ref)
        {
            throw new InvalidOperationException($"the pinned SHA is not the commit of {action.Tag}");
        }

        return commit.Signed ? commit.Date : throw new InvalidOperationException("the commit has no verified signature");
    });
}

// Tools and runtimes that the workflow downloads. Their signatures are checked where they are downloaded.
await CheckRelease("opengrep/opengrep", Env("OPENGREP_VERSION"));
await CheckRelease("google/osv-scanner", Env("OSV_SCANNER_VERSION"));
await Check("opengrep rules", "workflow", async () =>
{
    var commit = await Commit("opengrep/opengrep-rules", Env("OPENGREP_RULES_SHA"));
    return commit.Signed ? commit.Date : throw new InvalidOperationException("the commit has no verified signature");
});
await Check($".NET SDK {Env("DOTNET_SDK_VERSION")}", "workflow", async () =>
{
    var index = await GetJson("https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json");
    var release = index.GetProperty("releases").EnumerateArray().First(r =>
        r.TryGetProperty("sdks", out var sdks)
        && sdks.EnumerateArray().Any(s => s.GetProperty("version").GetString() == Env("DOTNET_SDK_VERSION")));
    return DateTimeOffset.Parse(release.GetProperty("release-date").GetString() + "T00:00:00Z");
});
await Check($"Node {Env("NODE_VERSION")}", "workflow", async () =>
{
    var index = await GetJson("https://nodejs.org/dist/index.json");
    var release = index.EnumerateArray().First(r => r.GetProperty("version").GetString() == $"v{Env("NODE_VERSION")}");
    return DateTimeOffset.Parse(release.GetProperty("date").GetString() + "T00:00:00Z");
});

var json = new JsonArray(findings
    .OrderBy(f => f.Title, StringComparer.Ordinal)
    .Select(f => (JsonNode)new JsonObject { ["title"] = f.Title, ["location"] = f.Location })
    .ToArray());
File.WriteAllText(output, json.ToJsonString());

Console.WriteLine($"Checked {checkedCount} releases, {findings.Count} finding(s).");
foreach (var finding in findings)
{
    Console.WriteLine($"- {finding.Title}");
}

return findings.IsEmpty ? 0 : 1;

// Anything that cannot be looked up counts as a finding.
async Task Check(string what, string location, Func<Task<DateTimeOffset>> released)
{
    Interlocked.Increment(ref checkedCount);
    try
    {
        var date = await released();
        if (date > cutoff)
        {
            findings.Add(($"{what} was released {date:yyyy-MM-dd}, less than {MinimumAgeDays} days ago", location));
        }
    }
    catch (Exception e)
    {
        findings.Add(($"{what} could not be verified: {e.Message}", location));
    }
}

Task CheckRelease(string repo, string tag) => Check($"{repo} {tag}", "workflow", async () =>
    (await GetJson($"https://api.github.com/repos/{repo}/releases/tags/{tag}"))
        .GetProperty("published_at").GetDateTimeOffset());

async Task<(string Sha, bool Signed, DateTimeOffset Date)> Commit(string repo, string reference)
{
    var commit = await GetJson($"https://api.github.com/repos/{repo}/commits/{reference}");
    var details = commit.GetProperty("commit");
    return (
        commit.GetProperty("sha").GetString()!,
        details.GetProperty("verification").GetProperty("verified").GetBoolean(),
        details.GetProperty("committer").GetProperty("date").GetDateTimeOffset());
}

async Task<DateTimeOffset> NuGetDate(string id, string version)
{
    var leaf = await GetJson(
        $"https://api.nuget.org/v3/registration5-gz-semver2/{id.ToLowerInvariant()}/{version.ToLowerInvariant()}.json");
    var published = leaf.GetProperty("published").GetDateTimeOffset();

    // Unlisted packages report the year 1900. The catalog entry still has the upload date.
    if (published.Year > 1900)
    {
        return published;
    }

    var entry = await GetJson(leaf.GetProperty("catalogEntry").GetString()!);
    return entry.GetProperty("created").GetDateTimeOffset();
}

async Task<JsonElement> GetJson(string url)
{
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN");

            // The token is only ever sent to GitHub.
            if (request.RequestUri!.Host == "api.github.com" && !string.IsNullOrEmpty(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            using var response = await http.SendAsync(request);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return document.RootElement.Clone();
        }
        catch (HttpRequestException) when (attempt < 3)
        {
            await Task.Delay(TimeSpan.FromSeconds(2 * attempt));
        }
    }
}

static string Env(string name) =>
    Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException($"{name} is not set.");
