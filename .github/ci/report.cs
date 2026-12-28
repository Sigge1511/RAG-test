// Collects the results of all checks, writes the pull request comment and fails on anything above
// low severity.
// Usage: dotnet run .github/ci/report.cs -- <results directory>
using System.Globalization;
using System.Text;
using System.Text.Json;

const int MaxRows = 100;
var directory = args[0];
var workspace = (Environment.GetEnvironmentVariable("GITHUB_WORKSPACE") ?? Directory.GetCurrentDirectory())
    .Replace('\\', '/').TrimEnd('/') + "/";
var findings = new List<Finding>();

// Every step that must have succeeded, so that nothing passes just because it never ran.
var expected = new Dictionary<string, string>
{
    ["age"] = "Release age and pins",
    ["restore"] = "NuGet restore (locked)",
    ["nuget_signatures"] = "NuGet signatures",
    ["build_dotnet"] = "C# build",
    ["format"] = "dotnet format",
    ["npm_ci"] = "npm ci",
    ["npm_signatures"] = "npm signatures",
    ["build_client"] = "Client build",
    ["oxlint"] = "oxlint",
    ["eslint"] = "ESLint",
    ["opengrep_install"] = "Opengrep download and signature",
    ["opengrep"] = "Opengrep scan",
    ["osv_install"] = "OSV-Scanner download and provenance",
    ["sbom"] = "SBOM",
    ["osv"] = "OSV-Scanner",
};

var succeeded = new HashSet<string>();
Read("steps.json", steps =>
{
    foreach (var (id, name) in expected)
    {
        var outcome = steps.TryGetProperty(id, out var step) ? step.GetProperty("outcome").GetString() : "missing";
        if (outcome == "success")
        {
            succeeded.Add(id);
        }
        else
        {
            findings.Add(new(Severity.High, name, $"Step did not succeed ({outcome}), see the job log", ""));
        }
    }
});

// The age check writes its details also when it fails.
if (File.Exists(Path.Combine(directory, "release-age.json")))
{
    Read("release-age.json", root =>
    {
        foreach (var item in root.EnumerateArray())
        {
            findings.Add(new(Severity.High, "Release age", Text(item, "title"), Text(item, "location")));
        }
    });
}

if (succeeded.Contains("format"))
{
    Read("format/format-report.json", root =>
    {
        foreach (var file in root.EnumerateArray())
        {
            foreach (var change in file.GetProperty("FileChanges").EnumerateArray())
            {
                findings.Add(new(
                    Severity.Medium,
                    "dotnet format",
                    $"{Text(change, "DiagnosticId")}: {Text(change, "FormatDescription")}",
                    $"{Relative(Text(file, "FilePath"))}:{change.GetProperty("LineNumber")}"));
            }
        }
    });
}

if (succeeded.Contains("oxlint"))
{
    Read("oxlint.json", root =>
    {
        foreach (var item in root.GetProperty("diagnostics").EnumerateArray())
        {
            var labels = item.GetProperty("labels");
            var line = labels.GetArrayLength() > 0 ? $":{labels[0].GetProperty("span").GetProperty("line")}" : "";
            findings.Add(new(
                Text(item, "severity") == "error" ? Severity.Medium : Severity.Low,
                "oxlint",
                $"{Text(item, "code")}: {Text(item, "message")}",
                $"rag-ssc.client/{Text(item, "filename").Replace('\\', '/')}{line}"));
        }
    });
}

if (succeeded.Contains("eslint"))
{
    Read("eslint.json", root =>
    {
        foreach (var file in root.EnumerateArray())
        {
            foreach (var message in file.GetProperty("messages").EnumerateArray())
            {
                var line = message.TryGetProperty("line", out var number) ? $":{number}" : "";
                findings.Add(new(
                    message.GetProperty("severity").GetInt32() == 2 ? Severity.Medium : Severity.Low,
                    "ESLint",
                    $"{Text(message, "ruleId")}: {Text(message, "message")}",
                    Relative(Text(file, "filePath")) + line));
            }
        }
    });
}

if (succeeded.Contains("opengrep"))
{
    Read("opengrep.json", root =>
    {
        var scanned = root.GetProperty("paths").GetProperty("scanned").EnumerateArray()
            .Select(p => p.GetString()!).ToList();
        var byType = scanned.GroupBy(p => Path.GetExtension(p)).OrderByDescending(g => g.Count())
            .Select(g => $"{g.Key} {g.Count()}");
        Console.WriteLine($"Opengrep scanned {scanned.Count} files: {string.Join(", ", byType)}");

        if (scanned.Count == 0)
        {
            findings.Add(new(Severity.High, "Opengrep", "No files were scanned", ""));
        }

        foreach (var result in root.GetProperty("results").EnumerateArray())
        {
            var extra = result.GetProperty("extra");
            var severity = Text(extra, "severity") switch
            {
                "CRITICAL" => Severity.Critical,
                "ERROR" or "HIGH" => Severity.High,
                "INFO" or "LOW" => Severity.Low,
                _ => Severity.Medium,
            };
            findings.Add(new(
                severity,
                "Opengrep",
                $"{Text(result, "check_id").Split('.')[^1]}: {Text(extra, "message")}",
                $"{Component(Text(result, "path"))}:{result.GetProperty("start").GetProperty("line")}"));
        }
    });
}

if (succeeded.Contains("osv"))
{
    Read("osv.json", root =>
    {
        foreach (var source in Items(root, "results"))
        {
            foreach (var package in Items(source, "packages"))
            {
                var info = package.GetProperty("package");
                var ratings = Items(package, "vulnerabilities")
                    .Where(v => v.TryGetProperty("database_specific", out var d) && d.TryGetProperty("severity", out _))
                    .ToDictionary(v => Text(v, "id"), v => Text(v.GetProperty("database_specific"), "severity"));

                foreach (var group in Items(package, "groups"))
                {
                    var ids = Items(group, "ids").Select(i => i.GetString()!).ToList();
                    findings.Add(new(
                        Rate(Text(group, "max_severity"), ids.Where(ratings.ContainsKey).Select(i => ratings[i])),
                        "OSV-Scanner",
                        $"{Text(info, "name")} {Text(info, "version")}: {string.Join(", ", ids)}",
                        Relative(Text(source.GetProperty("source"), "path"))));
                }
            }
        }
    });
}

// A .vue file and the copy of its script can report the same thing.
findings = findings.Distinct().ToList();

var blocking = findings.Where(f => f.Severity > Severity.Low)
    .OrderByDescending(f => f.Severity).ThenBy(f => f.Check).ThenBy(f => f.Location).ToList();
var low = findings.Count - blocking.Count;

var comment = new StringBuilder("<!-- pr-checks -->\n## PR checks\n\n");
if (blocking.Count == 0)
{
    comment.Append("No findings above low severity.\n");
}
else
{
    comment.Append($"**{blocking.Count} finding(s) above low severity.**\n\n");
    comment.Append("| Severity | Check | Finding | Where |\n|---|---|---|---|\n");
    foreach (var f in blocking.Take(MaxRows))
    {
        comment.Append($"| {f.Severity} | {Cell(f.Check)} | {Cell(f.Message)} | {Cell(f.Location)} |\n");
    }

    if (blocking.Count > MaxRows)
    {
        comment.Append($"\n{blocking.Count - MaxRows} more are listed in the job log.\n");
    }
}

if (low > 0)
{
    comment.Append($"\n{low} low severity finding(s) are listed in the job log.\n");
}

File.WriteAllText(Path.Combine(directory, "comment.md"), comment.ToString());

var summary = Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY");
if (!string.IsNullOrEmpty(summary))
{
    File.AppendAllText(summary, comment.ToString());
}

foreach (var f in findings.OrderByDescending(f => f.Severity))
{
    Console.WriteLine($"[{f.Severity}] {f.Check}: {f.Message} {f.Location}");
}

Console.WriteLine($"{blocking.Count} above low, {low} low.");
return blocking.Count == 0 ? 0 : 1;

// A result that cannot be read is a finding of its own.
void Read(string file, Action<JsonElement> parse)
{
    try
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, file)));
        parse(document.RootElement);
    }
    catch (Exception e)
    {
        findings.Add(new(Severity.High, "Report", $"Could not read {file}: {e.Message}", ""));
    }
}

string Relative(string path)
{
    var normalized = path.Replace('\\', '/');
    return normalized.StartsWith(workspace, StringComparison.OrdinalIgnoreCase)
        ? normalized[workspace.Length..]
        : normalized;
}

// A finding in the copy of a Vue script, such as vue-scripts/src/App.vue.js, belongs to the component.
static string Component(string path)
{
    const string folder = "/vue-scripts/";
    var start = path.IndexOf(folder, StringComparison.Ordinal);
    return start < 0 ? path : path[(start + folder.Length)..^".js".Length];
}

static string Text(JsonElement element, string property) =>
    element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
        ? value.GetString()!
        : "";

static IEnumerable<JsonElement> Items(JsonElement element, string property) =>
    element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Array
        ? value.EnumerateArray().ToList()
        : [];

// A CVSS score wins. Without one the advisory's own rating is used, and unknown counts as medium.
static Severity Rate(string score, IEnumerable<string> ratings)
{
    if (double.TryParse(score, NumberStyles.Float, CultureInfo.InvariantCulture, out var cvss))
    {
        return cvss switch { >= 9 => Severity.Critical, >= 7 => Severity.High, >= 4 => Severity.Medium, _ => Severity.Low };
    }

    return ratings
        .Select(r => r.ToUpperInvariant() switch
        {
            "CRITICAL" => Severity.Critical,
            "HIGH" => Severity.High,
            "LOW" => Severity.Low,
            _ => Severity.Medium,
        })
        .DefaultIfEmpty(Severity.Medium)
        .Max();
}

// Keeps a value inside its table cell and stops names such as @types from mentioning anyone.
static string Cell(string value)
{
    var flat = value.ReplaceLineEndings(" ");
    if (flat.Length > 200)
    {
        flat = flat[..200] + "...";
    }

    return flat.Replace("|", "\\|").Replace("<", "&lt;").Replace("@", "@\u200B");
}

enum Severity { Low, Medium, High, Critical }

record Finding(Severity Severity, string Check, string Message, string Location);
