using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using LazyCache;
using LazyCache.Providers;
using Microsoft.Extensions.Caching.Memory;
using Newtonsoft.Json;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Core.Books;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.MetadataSource.Hardcover.Mappers;
using NzbDrone.Core.MetadataSource.Hardcover.Resources;
using NzbDrone.Core.MetadataSource.OpenLibrary;
using MediaCoverEntity = NzbDrone.Core.MediaCover.MediaCover;
using MediaCoverTypes = NzbDrone.Core.MediaCover.MediaCoverTypes;

namespace NzbDrone.Core.MetadataSource.Hardcover
{
    public class HardcoverProxy
    {
        private const string ApiUrl = "https://api.hardcover.app/v1/graphql";
        private const int MaxRetries = 3;
        private static readonly TimeSpan InitialRetryDelay = TimeSpan.FromSeconds(2);

        private static readonly TimeSpan AuthorCacheTtl = TimeSpan.FromHours(24);
        private static readonly TimeSpan BookCacheTtl = TimeSpan.FromDays(7);
        private static readonly TimeSpan SearchCacheTtl = TimeSpan.FromHours(1);
        private static readonly TimeSpan SeriesCacheTtl = TimeSpan.FromDays(1);

        private readonly IHttpClient _httpClient;
        private readonly IConfigService _configService;
        private readonly Logger _logger;
        private readonly CachingService _cache;

        public HardcoverProxy(IHttpClient httpClient,
                              IConfigService configService,
                              Logger logger)
        {
            _httpClient = httpClient;
            _configService = configService;
            _logger = logger;
            _cache = new CachingService(new MemoryCacheProvider(new MemoryCache(new MemoryCacheOptions())));
        }

        // IProvideAuthorInfo
        public Author GetAuthorInfo(string foreignAuthorId, bool useCache = true)
        {
            var numericId = HardcoverIdHelper.ParseNumericId(foreignAuthorId);
            if (!numericId.HasValue)
            {
                _logger.Warn("Cannot parse Hardcover author id: {0}", foreignAuthorId);
                return null;
            }

            var cacheKey = $"hc:author:{numericId.Value}";
            if (!useCache)
            {
                _cache.Remove(cacheKey);
            }

            Author Factory()
            {
                var result = ExecuteQuery<HardcoverAuthorWorksData>(
                    HardcoverQueries.GetAuthorById,
                    new { id = numericId.Value });

                return result?.AuthorByPk != null
                    ? HardcoverMapper.ToAuthor(result.AuthorByPk)
                    : null;
            }

            return _cache.GetOrAdd(cacheKey, Factory, DateTimeOffset.UtcNow.Add(AuthorCacheTtl));
        }

        public HashSet<string> GetChangedAuthors(DateTime startTime)
        {
            // Hardcover doesn't have a changes-since endpoint.
            // Return empty — the periodic full refresh handles it.
            return new HashSet<string>();
        }

        // IProvideBookInfo
        public Tuple<string, Book, List<AuthorMetadata>> GetBookInfo(string id, bool useCache = true)
        {
            var numericId = HardcoverIdHelper.ParseNumericId(id);
            if (!numericId.HasValue)
            {
                _logger.Warn("Cannot parse Hardcover book id: {0}", id);
                return null;
            }

            var cacheKey = $"hc:book:{numericId.Value}";
            if (!useCache)
            {
                _cache.Remove(cacheKey);
            }

            Tuple<string, Book, List<AuthorMetadata>> Factory()
            {
                var result = ExecuteQuery<HardcoverBookData>(
                    HardcoverQueries.GetBookById,
                    new { id = numericId.Value });

                if (result?.BookByPk == null)
                {
                    return null;
                }

                var hcBook = result.BookByPk;
                var authorMetadataList = new List<AuthorMetadata>();

                AuthorMetadata primaryAuthor = null;
                if (hcBook.Contributions?.Count > 0)
                {
                    foreach (var contribution in hcBook.Contributions)
                    {
                        if (contribution.Author != null)
                        {
                            var meta = HardcoverMapper.ToAuthorMetadataSlim(contribution.Author);
                            authorMetadataList.Add(meta);
                            if (primaryAuthor == null)
                            {
                                primaryAuthor = meta;
                            }
                        }
                    }
                }

                var book = HardcoverMapper.ToBook(hcBook, primaryAuthor);
                var primaryAuthorId = primaryAuthor?.ForeignAuthorId ?? string.Empty;

                return Tuple.Create(primaryAuthorId, book, authorMetadataList);
            }

            return _cache.GetOrAdd(cacheKey, Factory, DateTimeOffset.UtcNow.Add(BookCacheTtl));
        }

        public List<CoverCandidate> GetCoverCandidates(string foreignBookId)
        {
            var numericId = HardcoverIdHelper.ParseNumericId(foreignBookId);
            if (!numericId.HasValue)
            {
                return new List<CoverCandidate>();
            }

            var result = ExecuteQuery<HardcoverEditionData>(
                HardcoverQueries.GetEditionsByBookId,
                new { book_id = numericId.Value });

            if (result?.Editions == null)
            {
                return new List<CoverCandidate>();
            }

            return result.Editions
                .Select(HardcoverMapper.ToCoverCandidate)
                .Where(c => c != null)
                .ToList();
        }

        // ISearchForNewAuthor
        public List<Author> SearchForNewAuthor(string title)
        {
            var cacheKey = $"hc:search:author:{title?.ToLowerInvariant()}";

            List<Author> Factory()
            {
                var result = ExecuteQuery<HardcoverSearchData>(
                    HardcoverQueries.SearchAuthors,
                    new { q = title });

                return ParseAuthorSearchResults(result);
            }

            return _cache.GetOrAdd(cacheKey, Factory, DateTimeOffset.UtcNow.Add(SearchCacheTtl))
                   ?? new List<Author>();
        }

        // ISearchForNewBook
        public List<Book> SearchForNewBook(string title, string author, bool getAllEditions = true)
        {
            var query = author.IsNotNullOrWhiteSpace() ? $"{title} {author}" : title;
            var cacheKey = $"hc:search:book:{query?.ToLowerInvariant()}";

            List<Book> Factory()
            {
                var result = ExecuteQuery<HardcoverSearchData>(
                    HardcoverQueries.SearchBooks,
                    new { q = query });

                return ParseBookSearchResults(result);
            }

            return _cache.GetOrAdd(cacheKey, Factory, DateTimeOffset.UtcNow.Add(SearchCacheTtl))
                   ?? new List<Book>();
        }

        public List<Book> SearchByIsbn(string isbn)
        {
            if (isbn.IsNullOrWhiteSpace())
            {
                return new List<Book>();
            }

            var query = isbn.Length == 10
                ? HardcoverQueries.GetEditionByIsbn10
                : HardcoverQueries.GetEditionByIsbn;

            var result = ExecuteQuery<HardcoverEditionData>(query, new { isbn = isbn });
            return EditionResultToBooks(result);
        }

        public List<Book> SearchByAsin(string asin)
        {
            if (asin.IsNullOrWhiteSpace())
            {
                return new List<Book>();
            }

            var result = ExecuteQuery<HardcoverEditionData>(
                HardcoverQueries.GetEditionByAsin,
                new { asin = asin });

            return EditionResultToBooks(result);
        }

        public List<Book> SearchByForeignBookId(string foreignBookId, bool getAllEditions)
        {
            var numericId = HardcoverIdHelper.ParseNumericId(foreignBookId);
            if (!numericId.HasValue)
            {
                return new List<Book>();
            }

            var result = ExecuteQuery<HardcoverBookData>(
                HardcoverQueries.GetBookById,
                new { id = numericId.Value });

            if (result?.BookByPk == null)
            {
                return new List<Book>();
            }

            return new List<Book> { HardcoverMapper.ToBook(result.BookByPk) };
        }

        // Series
        public HashSet<string> GetSeriesWorkIds(string foreignBookId)
        {
            var result = new HashSet<string>();
            var numericId = HardcoverIdHelper.ParseNumericId(foreignBookId);
            if (!numericId.HasValue)
            {
                return result;
            }

            try
            {
                // Get the book to find its series
                var bookResult = ExecuteQuery<HardcoverBookData>(
                    HardcoverQueries.GetBookById,
                    new { id = numericId.Value });

                if (bookResult?.BookByPk?.BookSeries == null || bookResult.BookByPk.BookSeries.Count == 0)
                {
                    return result;
                }

                // Use the first series
                var seriesId = bookResult.BookByPk.BookSeries[0].Series?.Id;
                if (!seriesId.HasValue)
                {
                    return result;
                }

                var cacheKey = $"hc:series:{seriesId.Value}";

                HardcoverSeriesData SeriesFactory() => ExecuteQuery<HardcoverSeriesData>(
                    HardcoverQueries.GetSeriesById,
                    new { id = seriesId.Value });

                var seriesResult = _cache.GetOrAdd(cacheKey, SeriesFactory, DateTimeOffset.UtcNow.Add(SeriesCacheTtl));

                if (seriesResult?.SeriesByPk?.BookSeries == null)
                {
                    return result;
                }

                // Deduplicate by position — prefer the book with the most ratings
                // (the canonical English edition is almost always the most popular)
                var byPosition = new Dictionary<string, (int BookId, int Ratings)>();
                foreach (var bs in seriesResult.SeriesByPk.BookSeries)
                {
                    var pos = bs.Position ?? "none";
                    if (bs.Book == null)
                    {
                        continue;
                    }

                    if (pos == "none")
                    {
                        continue;
                    }

                    var ratings = bs.Book.RatingsCount ?? 0;

                    if (!byPosition.TryGetValue(pos, out var existing) || ratings > existing.Ratings)
                    {
                        byPosition[pos] = (bs.Book.Id, ratings);
                    }
                }

                foreach (var kvp in byPosition)
                {
                    result.Add(HardcoverIdHelper.BookId(kvp.Value.BookId));
                }

                _logger.Debug("Series has {0} unique positions for book {1}", result.Count, foreignBookId);
            }
            catch (global::System.Exception ex)
            {
                _logger.Warn(ex, "Failed to look up series for {0}", foreignBookId);
            }

            return result;
        }

        public List<(string WorkId, string Position)> GetSeriesWorkIdsWithPositions(string foreignId, bool isSeries)
        {
            if (isSeries)
            {
                return GetSeriesWorkIdsBySeriesId(foreignId);
            }

            return GetSeriesWorkIdsWithPositions(foreignId);
        }

        public List<(string WorkId, string Position)> GetSeriesWorkIdsWithPositions(string foreignBookId)
        {
            var result = new List<(string WorkId, string Position)>();
            var numericId = HardcoverIdHelper.ParseNumericId(foreignBookId);
            if (!numericId.HasValue)
            {
                return result;
            }

            try
            {
                var bookResult = ExecuteQuery<HardcoverBookData>(
                    HardcoverQueries.GetBookById,
                    new { id = numericId.Value });

                if (bookResult?.BookByPk?.BookSeries == null || bookResult.BookByPk.BookSeries.Count == 0)
                {
                    return result;
                }

                var seriesId = bookResult.BookByPk.BookSeries[0].Series?.Id;
                if (!seriesId.HasValue)
                {
                    return result;
                }

                var cacheKey = $"hc:series:{seriesId.Value}";

                HardcoverSeriesData SeriesFactory() => ExecuteQuery<HardcoverSeriesData>(
                    HardcoverQueries.GetSeriesById,
                    new { id = seriesId.Value });

                var seriesResult = _cache.GetOrAdd(cacheKey, SeriesFactory, DateTimeOffset.UtcNow.Add(SeriesCacheTtl));

                if (seriesResult?.SeriesByPk?.BookSeries == null)
                {
                    return result;
                }

                var byPosition = new Dictionary<string, (int BookId, int Ratings)>();
                foreach (var bs in seriesResult.SeriesByPk.BookSeries)
                {
                    var pos = bs.Position ?? "none";
                    if (bs.Book == null || pos == "none")
                    {
                        continue;
                    }

                    var ratings = bs.Book.RatingsCount ?? 0;

                    if (!byPosition.TryGetValue(pos, out var existing) || ratings > existing.Ratings)
                    {
                        byPosition[pos] = (bs.Book.Id, ratings);
                    }
                }

                foreach (var kvp in byPosition)
                {
                    result.Add((HardcoverIdHelper.BookId(kvp.Value.BookId), kvp.Key));
                }
            }
            catch (global::System.Exception ex)
            {
                _logger.Warn(ex, "Failed to look up series with positions for {0}", foreignBookId);
            }

            return result;
        }

        private List<(string WorkId, string Position)> GetSeriesWorkIdsBySeriesId(string foreignSeriesId)
        {
            var result = new List<(string WorkId, string Position)>();
            var idStr = foreignSeriesId.Replace("hc-s-", string.Empty);
            if (!int.TryParse(idStr, out var seriesId))
            {
                return result;
            }

            try
            {
                var cacheKey = $"hc:series:{seriesId}";

                HardcoverSeriesData SeriesFactory() => ExecuteQuery<HardcoverSeriesData>(
                    HardcoverQueries.GetSeriesById,
                    new { id = seriesId });

                var seriesResult = _cache.GetOrAdd(cacheKey, SeriesFactory, DateTimeOffset.UtcNow.Add(SeriesCacheTtl));

                if (seriesResult?.SeriesByPk?.BookSeries == null)
                {
                    return result;
                }

                var byPosition = new Dictionary<string, (int BookId, int Ratings)>();
                foreach (var bs in seriesResult.SeriesByPk.BookSeries)
                {
                    var pos = bs.Position ?? "none";
                    if (bs.Book == null || pos == "none")
                    {
                        continue;
                    }

                    var ratings = bs.Book.RatingsCount ?? 0;

                    if (!byPosition.TryGetValue(pos, out var existing) || ratings > existing.Ratings)
                    {
                        byPosition[pos] = (bs.Book.Id, ratings);
                    }
                }

                foreach (var kvp in byPosition)
                {
                    result.Add((HardcoverIdHelper.BookId(kvp.Value.BookId), kvp.Key));
                }
            }
            catch (global::System.Exception ex)
            {
                _logger.Warn(ex, "Failed to look up series by ID {0}", foreignSeriesId);
            }

            return result;
        }

        public List<(int Id, string Name, string Slug, int BooksCount, string ImageUrl)> SearchForNewSeries(string term)
        {
            var results = new List<(int Id, string Name, string Slug, int BooksCount, string ImageUrl)>();

            try
            {
                var searchData = ExecuteQuery<HardcoverSearchData>(
                    HardcoverQueries.SearchSeries,
                    new { q = term });

                if (searchData?.Search?.Results == null)
                {
                    return results;
                }

                var typesenseResult = searchData.Search.Results.ToObject<TypesenseResponse>();

                if (typesenseResult?.Hits == null)
                {
                    return results;
                }

                foreach (var hit in typesenseResult.Hits.Take(10))
                {
                    var doc = hit.Document;
                    if (doc == null)
                    {
                        continue;
                    }

                    results.Add((
                        doc.Id,
                        doc.Name ?? doc.Title ?? "Unknown",
                        doc.Slug ?? string.Empty,
                        doc.BooksCount ?? 0,
                        doc.Image?.Url ?? string.Empty));
                }
            }
            catch (global::System.Exception ex)
            {
                _logger.Warn(ex, "Failed to search series for: {0}", term);
            }

            return results;
        }

        // ISearchForNewEntity
        public List<object> SearchForNewEntity(string title)
        {
            var results = new List<object>();

            // Search authors
            var authors = SearchForNewAuthor(title);
            if (authors != null)
            {
                results.AddRange(authors);
            }

            // Search books
            var books = SearchForNewBook(title, null, false);
            if (books != null)
            {
                results.AddRange(books);
            }

            return results;
        }

        // Import list support — popular/trending books
        public List<Book> GetTrendingBooks(int limit = 50)
        {
            var result = ExecuteQuery<HardcoverBookData>(
                @"query ($limit: Int!) { books(order_by: {users_read_count: desc}, limit: $limit) {
                    id title slug release_year release_date pages rating ratings_count
                    users_read_count cached_image cached_contributors
                    contributions { author { id name slug } }
                    book_series { position series { id name slug } }
                    editions(limit: 3) { id isbn_13 edition_format cached_image publisher { name } }
                } }",
                new { limit = limit });

            if (result?.Books == null)
            {
                return new List<Book>();
            }

            return result.Books.Select(b => HardcoverMapper.ToBook(b)).ToList();
        }

        public List<Book> GetListBooks(int listId, int limit = 100)
        {
            var result = ExecuteQuery<HardcoverListData>(
                @"query ($id: Int!, $limit: Int!) { lists_by_pk(id: $id) {
                    list_books(limit: $limit, order_by: {position: asc}) {
                        book { id title slug release_year release_date pages rating ratings_count
                               users_read_count cached_image cached_contributors
                               contributions { author { id name slug } }
                               editions(limit: 3) { id isbn_13 edition_format cached_image publisher { name } }
                        }
                    }
                } }",
                new { id = listId, limit = limit });

            if (result?.ListByPk?.ListBooks == null)
            {
                return new List<Book>();
            }

            return result.ListByPk.ListBooks
                .Where(lb => lb.Book != null)
                .Select(lb => HardcoverMapper.ToBook(lb.Book))
                .ToList();
        }

        // GraphQL execution
        private T ExecuteQuery<T>(string query, object variables)
        {
            var apiKey = _configService.HardcoverApiKey;
            if (apiKey.IsNullOrWhiteSpace())
            {
                _logger.Error("Hardcover API key not configured");
                return default;
            }

            var body = JsonConvert.SerializeObject(new { query, variables });

            var request = new HttpRequest(ApiUrl)
            {
                Method = HttpMethod.Post,
            };
            request.Headers.ContentType = "application/json";
            request.SetContent(body);
            request.Headers.Add("Authorization", $"Bearer {apiKey}");

            for (var attempt = 0; attempt <= MaxRetries; attempt++)
            {
                try
                {
                    var response = _httpClient.Execute(request);
                    var wrapper = JsonConvert.DeserializeObject<HardcoverGraphQLResponse<T>>(response.Content);

                    if (wrapper?.Errors != null && wrapper.Errors.Count > 0)
                    {
                        _logger.Warn("Hardcover GraphQL errors: {0}",
                            string.Join("; ", wrapper.Errors.Select(e => e.Message)));
                        return default;
                    }

                    return wrapper != null ? wrapper.Data : default;
                }
                catch (HttpException ex) when (ex.Response?.StatusCode == System.Net.HttpStatusCode.TooManyRequests && attempt < MaxRetries)
                {
                    var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt + 1));
                    _logger.Debug("Hardcover rate limited, waiting {0}s", delay.TotalSeconds);
                    Thread.Sleep(delay);
                }
                catch (global::System.Exception ex) when (attempt < MaxRetries)
                {
                    var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt + 1));
                    _logger.Warn(
                        ex,
                        "Hardcover request failed (attempt {0}/{1}), retrying in {2}s",
                        attempt + 1,
                        MaxRetries + 1,
                        delay.TotalSeconds);
                    Thread.Sleep(delay);
                }
            }

            return default;
        }

        private List<Author> ParseAuthorSearchResults(HardcoverSearchData searchData)
        {
            if (searchData?.Search?.Results == null)
            {
                return new List<Author>();
            }

            var typesenseResult = searchData.Search.Results.ToObject<TypesenseResponse>();

            if (typesenseResult?.Hits == null)
            {
                return new List<Author>();
            }

            return typesenseResult.Hits
                .Where(h => h.Document != null)
                .Take(20)
                .Select(h =>
                {
                    var doc = h.Document;
                    var foreignId = HardcoverIdHelper.AuthorId(doc.Id);
                    var metadata = new AuthorMetadata
                    {
                        ForeignAuthorId = foreignId,
                        TitleSlug = foreignId,
                        Name = doc.Name?.CleanSpaces() ?? string.Empty,
                        Status = AuthorStatusType.Continuing,
                        WorkCount = doc.BooksCount ?? 0,
                    };
                    metadata.SortName = metadata.Name?.ToLowerInvariant();
                    metadata.NameLastFirst = metadata.Name.ToLastFirst();
                    metadata.SortNameLastFirst = metadata.NameLastFirst?.ToLowerInvariant();

                    if (doc.Image?.Url.IsNotNullOrWhiteSpace() == true)
                    {
                        metadata.Images = new List<MediaCoverEntity>
                        {
                            new MediaCoverEntity { Url = doc.Image.Url, CoverType = MediaCoverTypes.Poster }
                        };
                    }

                    return new Author
                    {
                        Metadata = metadata,
                        CleanName = Parser.Parser.CleanAuthorName(metadata.Name),
                        Monitored = true,
                    };
                })
                .ToList();
        }

        private List<Book> ParseBookSearchResults(HardcoverSearchData searchData)
        {
            if (searchData?.Search?.Results == null)
            {
                return new List<Book>();
            }

            var typesenseResult = searchData.Search.Results.ToObject<TypesenseResponse>();

            if (typesenseResult?.Hits == null)
            {
                return new List<Book>();
            }

            return typesenseResult.Hits
                .Where(h => h.Document != null)
                .Take(20)
                .Select(h =>
                {
                    var doc = h.Document;
                    var foreignBookId = HardcoverIdHelper.BookId(doc.Id);
                    var images = new List<MediaCoverEntity>();
                    if (doc.Image?.Url.IsNotNullOrWhiteSpace() == true)
                    {
                        images.Add(new MediaCoverEntity { Url = doc.Image.Url, CoverType = MediaCoverTypes.Cover });
                    }

                    var placeholderEdition = new Edition
                    {
                        ForeignEditionId = foreignBookId,
                        TitleSlug = foreignBookId,
                        Title = doc.Title,
                        Monitored = true,
                        Images = images,
                    };

                    var releaseDate = doc.ReleaseYear.HasValue
                        ? new DateTime(doc.ReleaseYear.Value, 1, 1)
                        : PlaceholderReleaseDate.Value;

                    // Parse author from cached_contributors if available
                    AuthorMetadata authorMeta = null;
                    if (doc.AuthorNames?.Count > 0)
                    {
                        authorMeta = new AuthorMetadata
                        {
                            Name = doc.AuthorNames[0],
                            Status = AuthorStatusType.Continuing,
                        };
                        authorMeta.SortName = authorMeta.Name?.ToLowerInvariant();
                    }

                    return new Book
                    {
                        ForeignBookId = foreignBookId,
                        TitleSlug = foreignBookId,
                        Title = doc.Title,
                        CleanTitle = Parser.Parser.CleanAuthorName(doc.Title),
                        ReleaseDate = releaseDate,
                        AnyEditionOk = true,
                        Monitored = true,
                        Editions = new List<Edition> { placeholderEdition },
                        AuthorMetadata = authorMeta,
                        Ratings = new Ratings
                        {
                            Value = 5.0m,
                            Votes = doc.ActivitiesCount ?? 0,
                        },
                    };
                })
                .ToList();
        }

        private List<Book> EditionResultToBooks(HardcoverEditionData editionData)
        {
            if (editionData?.Editions == null || editionData.Editions.Count == 0)
            {
                return new List<Book>();
            }

            return editionData.Editions
                .Where(e => e.Book != null)
                .Select(e => HardcoverMapper.ToBook(e.Book))
                .ToList();
        }

        // Typesense search result types (Hardcover search returns Typesense format)
        private class TypesenseResponse
        {
            [JsonProperty("hits")]
            public List<TypesenseHit> Hits { get; set; }

            [JsonProperty("found")]
            public int Found { get; set; }
        }

        private class TypesenseHit
        {
            [JsonProperty("document")]
            public TypesenseDocument Document { get; set; }
        }

        private class TypesenseDocument
        {
            [JsonProperty("id")]
            public int Id { get; set; }

            [JsonProperty("title")]
            public string Title { get; set; }

            [JsonProperty("name")]
            public string Name { get; set; }

            [JsonProperty("slug")]
            public string Slug { get; set; }

            [JsonProperty("release_year")]
            public int? ReleaseYear { get; set; }

            [JsonProperty("image")]
            public TypesenseImage Image { get; set; }

            [JsonProperty("activities_count")]
            public int? ActivitiesCount { get; set; }

            [JsonProperty("books_count")]
            public int? BooksCount { get; set; }

            [JsonProperty("author_names")]
            public List<string> AuthorNames { get; set; }
        }

        private class TypesenseImage
        {
            [JsonProperty("url")]
            public string Url { get; set; }
        }
    }

    // List query support resources
    public class HardcoverListData
    {
        [JsonProperty("lists_by_pk")]
        public HardcoverList ListByPk { get; set; }
    }

    public class HardcoverList
    {
        [JsonProperty("list_books")]
        public List<HardcoverListBook> ListBooks { get; set; }
    }

    public class HardcoverListBook
    {
        public Resources.HardcoverBook Book { get; set; }
    }
}
