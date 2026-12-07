using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using AxiGitAPI.DTOs;

namespace AxiGitAPI.Services
{
    // Reads a product's <directory>/exportedobjects.json and lists the structures of one version:
    //   { "latest": "version2",
    //     "version1": { "tstruct": "ItemMast (itema),...", "iview": "..." },
    //     "version2": { ... } }
    // "Latest" (or no version) is the section the "latest" key names. A file with "tstruct" / "iview"
    // at the top (a plugin without versions) is used as it is.
    // Authenticates with the PAT sent in the request, like DirectoryListService.
    public class ExportedObjectsService
    {
        public const string FileName = "exportedobjects.json";

        private const string DefaultRef = "main";

        // "Caption (name)": the name is the text in the last brackets.
        private static readonly Regex CaptionAndName =
            new Regex(@"^(?<caption>.*)\((?<name>[^()]*)\)\s*$", RegexOptions.CultureInvariant);

        private readonly IHttpClientFactory _httpClientFactory;

        private readonly ILogger<ExportedObjectsService> _logger;

        public ExportedObjectsService(
            IHttpClientFactory httpClientFactory,
            ILogger<ExportedObjectsService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public async Task<ExportedObjectsResponse> GetExportedObjects(
            ExportedObjectsRequest request,
            CancellationToken cancellationToken)
        {
            string account = request.Account.Trim();
            string repo = request.Repo.Trim();
            string directory = request.Directory.Trim();
            string version = (request.Version ?? string.Empty).Trim();
            string gitRef = string.IsNullOrWhiteSpace(request.CommitSha) ? DefaultRef : request.CommitSha.Trim();

            string filePath = $"{Uri.EscapeDataString(directory)}/{FileName}";

            string url =
                $"repos/{Uri.EscapeDataString(account)}/{Uri.EscapeDataString(repo)}/contents/{filePath}" +
                $"?ref={Uri.EscapeDataString(gitRef)}";

            var response = new ExportedObjectsResponse
            {
                Account = account,
                Repo = repo,
                Directory = directory,
                Version = version,
                Ref = gitRef
            };

            HttpClient client = _httpClientFactory.CreateClient(DirectoryListService.GitHubClientName);

            using var message = new HttpRequestMessage(HttpMethod.Get, url);
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", request.Token.Trim());
            // The raw media type returns the file itself instead of base64 JSON.
            message.Headers.Accept.Clear();
            message.Headers.Accept.ParseAdd("application/vnd.github.raw+json");

            using HttpResponseMessage gitHubResponse = await SendToGitHub(client, message, cancellationToken);

            // No exportedobjects.json in the package: install everything, nothing to choose.
            if (gitHubResponse.StatusCode == HttpStatusCode.NotFound)
            {
                _logger.LogInformation(
                    "No {FileName} in '{Account}/{Repository}' at {Path} ({Ref}).",
                    FileName, account, repo, filePath, gitRef);

                return response;
            }

            if (!gitHubResponse.IsSuccessStatusCode)
            {
                string body = await gitHubResponse.Content.ReadAsStringAsync(cancellationToken);

                _logger.LogWarning(
                    "GitHub request for {Path} in '{Account}/{Repository}' failed with {StatusCode}: {Response}",
                    filePath, account, repo, (int)gitHubResponse.StatusCode, body);

                if (gitHubResponse.StatusCode == HttpStatusCode.Unauthorized)
                    throw new GitHubPatRejectedException();

                throw new GitHubApiException((int)gitHubResponse.StatusCode);
            }

            string json = await gitHubResponse.Content.ReadAsStringAsync(cancellationToken);

            response.Found = ParseInto(json, version, response);

            if (response.Found)
            {
                _logger.LogInformation(
                    "{FileName} in '{Account}/{Repository}' at {Path} lists {TstructCount} tstructs and {IviewCount} iviews for '{Version}'.",
                    FileName, account, repo, filePath, response.Tstructs.Count, response.Iviews.Count, version);
            }
            else
            {
                _logger.LogInformation(
                    "{FileName} in '{Account}/{Repository}' at {Path} has no section for version '{Version}'.",
                    FileName, account, repo, filePath, version);
            }

            return response;
        }

        // Fills the lists from the version's section; false when the file has no section for it.
        private static bool ParseInto(string json, string version, ExportedObjectsResponse response)
        {
            JsonDocument document;

            try
            {
                document = JsonDocument.Parse(json);
            }
            catch (JsonException)
            {
                throw new ExportedObjectsInvalidException();
            }

            using (document)
            {
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                    throw new ExportedObjectsInvalidException();

                JsonElement? section = SelectSection(document.RootElement, version);

                if (section == null)
                    return false;

                ReadSection(section.Value, response);

                return true;
            }
        }

        // The structures of a version: the file itself when it has "tstruct" / "iview" at the top,
        // else the version's key (case-insensitive); "Latest" or no version follows the "latest" key,
        // which names a version or is a section itself.
        private static JsonElement? SelectSection(JsonElement root, string version)
        {
            if (TryGetProperty(root, "tstruct", out _) || TryGetProperty(root, "iview", out _))
                return root;

            string wanted = version;

            if (wanted.Length == 0 || wanted.Equals("latest", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryGetProperty(root, "latest", out JsonElement latest))
                    return null;

                if (latest.ValueKind == JsonValueKind.Object)
                    return latest;

                if (latest.ValueKind != JsonValueKind.String)
                    return null;

                wanted = (latest.GetString() ?? string.Empty).Trim();
            }

            return TryGetProperty(root, wanted, out JsonElement section) && section.ValueKind == JsonValueKind.Object
                ? section
                : null;
        }

        private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (property.Name.Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }

            value = default;
            return false;
        }

        // Keys are matched case-insensitively; a value may be the comma list or an array of items.
        private static void ReadSection(JsonElement section, ExportedObjectsResponse response)
        {
            foreach (JsonProperty property in section.EnumerateObject())
            {
                List<ExportedObject>? target =
                    property.Name.Equals("tstruct", StringComparison.OrdinalIgnoreCase) ? response.Tstructs :
                    property.Name.Equals("iview", StringComparison.OrdinalIgnoreCase) ? response.Iviews :
                    null;

                if (target == null)
                    continue;

                IEnumerable<string> items = property.Value.ValueKind switch
                {
                    JsonValueKind.String => (property.Value.GetString() ?? string.Empty).Split(','),
                    JsonValueKind.Array => property.Value.EnumerateArray()
                        .Where(e => e.ValueKind == JsonValueKind.String)
                        .Select(e => e.GetString() ?? string.Empty),
                    _ => Enumerable.Empty<string>()
                };

                foreach (string item in items)
                {
                    ExportedObject? parsed = ParseItem(item);

                    if (parsed != null &&
                        !target.Any(o => o.Name.Equals(parsed.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        target.Add(parsed);
                    }
                }
            }
        }

        // "ItemMast (itema)" -> ItemMast / itema; "itema" -> itema / itema; blank -> null.
        internal static ExportedObject? ParseItem(string item)
        {
            string text = item.Trim();

            if (text.Length == 0)
                return null;

            Match match = CaptionAndName.Match(text);

            if (match.Success)
            {
                string name = match.Groups["name"].Value.Trim();

                if (name.Length > 0)
                {
                    string caption = match.Groups["caption"].Value.Trim();

                    return new ExportedObject { Caption = caption.Length > 0 ? caption : name, Name = name };
                }
            }

            return new ExportedObject { Caption = text, Name = text };
        }

        // A GitHub that cannot be reached (connection failure, timeout) is a GitHubApiException (502).
        // A cancellation requested by our own caller is left to propagate.
        private async Task<HttpResponseMessage> SendToGitHub(
            HttpClient client,
            HttpRequestMessage message,
            CancellationToken cancellationToken)
        {
            try
            {
                return await client.SendAsync(message, cancellationToken);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "GitHub request '{Url}' could not be sent.", message.RequestUri);

                throw new GitHubApiException();
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "GitHub request '{Url}' timed out.", message.RequestUri);

                throw new GitHubApiException();
            }
        }
    }
}
