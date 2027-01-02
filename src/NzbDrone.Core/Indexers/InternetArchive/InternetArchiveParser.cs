using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.Indexers.InternetArchive
{
    public class InternetArchiveParser : IParseIndexerResponse
    {
        private static readonly string[] PreferredFormats = { "EPUB", "PDF", "MOBI", "DJVU", "TXT" };

        public IList<ReleaseInfo> ParseResponse(IndexerResponse indexerResponse)
        {
            var releases = new List<ReleaseInfo>();

            if (indexerResponse.HttpResponse.StatusCode != System.Net.HttpStatusCode.OK)
            {
                return releases;
            }

            var jsonDoc = JsonDocument.Parse(indexerResponse.Content);
            var response = jsonDoc.RootElement.GetProperty("response");
            var docs = response.GetProperty("docs");

            foreach (var doc in docs.EnumerateArray())
            {
                var identifier = doc.GetProperty("identifier").GetString();
                var title = doc.TryGetProperty("title", out var titleEl) ? titleEl.GetString() : identifier;
                var creator = doc.TryGetProperty("creator", out var creatorEl) ? GetStringOrFirst(creatorEl) : null;
                var itemSize = doc.TryGetProperty("item_size", out var sizeEl) ? sizeEl.GetInt64() : 0;

                var formats = new List<string>();
                if (doc.TryGetProperty("format", out var formatEl))
                {
                    if (formatEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var f in formatEl.EnumerateArray())
                        {
                            formats.Add(f.GetString());
                        }
                    }
                    else
                    {
                        formats.Add(formatEl.GetString());
                    }
                }

                // Skip DRM-encrypted items
                if (formats.Any(f => f.Contains("ACS Encrypted", StringComparison.OrdinalIgnoreCase)
                    || f.Contains("LCP Encrypted", StringComparison.OrdinalIgnoreCase)))
                {
                    // Only skip if there's no unencrypted version of the format
                    var hasUnencryptedEpub = formats.Contains("EPUB") &&
                        !formats.All(f => f.Contains("Encrypted", StringComparison.OrdinalIgnoreCase) || !f.Contains("EPUB", StringComparison.OrdinalIgnoreCase));

                    if (!hasUnencryptedEpub && !formats.Contains("Text PDF"))
                    {
                        continue;
                    }
                }

                var bestFormat = PreferredFormats.FirstOrDefault(pf =>
                    formats.Any(f => f.Equals(pf, StringComparison.OrdinalIgnoreCase)
                        || (f.Equals("Text PDF", StringComparison.OrdinalIgnoreCase) && pf == "PDF")));

                if (bestFormat == null)
                {
                    continue;
                }

                var ext = bestFormat.ToLowerInvariant();
                var displayTitle = creator != null ? $"{title} - {creator} [{bestFormat}]" : $"{title} [{bestFormat}]";

                // IA download URLs use /download/{identifier}/{filename}
                // The filename is typically "{title}.{ext}" or "{title} - {creator}.{ext}"
                // Use the metadata endpoint pattern: try title first, then identifier
                var safeTitle = title?.Replace("/", "_")?.Replace("\\", "_") ?? identifier;
                var downloadFile = creator != null
                    ? $"{safeTitle} - {creator}.{ext}"
                    : $"{safeTitle}.{ext}";

                var release = new ReleaseInfo
                {
                    Guid = $"ia-{identifier}-{ext}",
                    Title = displayTitle,
                    DownloadUrl = $"https://archive.org/download/{Uri.EscapeDataString(identifier)}/{Uri.EscapeDataString(downloadFile)}",
                    InfoUrl = $"https://archive.org/details/{identifier}",
                    Size = itemSize,
                    DownloadProtocol = DownloadProtocol.Http,
                    PublishDate = DateTime.UtcNow
                };

                releases.Add(release);
            }

            return releases;
        }

        private static string GetStringOrFirst(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Array)
            {
                return element.EnumerateArray().FirstOrDefault().GetString();
            }

            return element.GetString();
        }
    }
}
