using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NzbDrone.Core.MetadataSource.Hardcover.Resources
{
    // GraphQL response wrapper
    public class HardcoverGraphQLResponse<T>
    {
        public T Data { get; set; }
        public List<HardcoverGraphQLError> Errors { get; set; }
    }

    public class HardcoverGraphQLError
    {
        public string Message { get; set; }
    }

    // Search
    public class HardcoverSearchData
    {
        public HardcoverSearchResult Search { get; set; }
    }

    public class HardcoverSearchResult
    {
        [JsonProperty("results")]
        public Newtonsoft.Json.Linq.JObject Results { get; set; }
    }

    public class HardcoverSearchHit
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Slug { get; set; }

        [JsonProperty("release_year")]
        public int? ReleaseYear { get; set; }

        [JsonProperty("cached_image")]
        public HardcoverImage CachedImage { get; set; }

        [JsonProperty("cached_contributors")]
        public JToken CachedContributors { get; set; }

        public string Document { get; set; }

        [JsonProperty("_formatted")]
        public HardcoverSearchHit Formatted { get; set; }
    }

    // Book
    public class HardcoverBookData
    {
        [JsonProperty("books_by_pk")]
        public HardcoverBook BookByPk { get; set; }

        public List<HardcoverBook> Books { get; set; }
    }

    public class HardcoverBook
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string Slug { get; set; }
        public string Description { get; set; }

        [JsonProperty("release_year")]
        public int? ReleaseYear { get; set; }

        [JsonProperty("release_date")]
        public string ReleaseDate { get; set; }

        public int? Pages { get; set; }

        [JsonProperty("language_id")]
        public int? LanguageId { get; set; }

        public double? Rating { get; set; }

        [JsonProperty("ratings_count")]
        public int? RatingsCount { get; set; }

        [JsonProperty("users_count")]
        public int? UsersCount { get; set; }

        [JsonProperty("users_read_count")]
        public int? UsersReadCount { get; set; }

        [JsonProperty("cached_image")]
        public HardcoverImage CachedImage { get; set; }

        [JsonProperty("cached_contributors")]
        public JToken CachedContributors { get; set; }

        [JsonProperty("cached_tags")]
        public JToken CachedTags { get; set; }

        public List<HardcoverBookContribution> Contributions { get; set; }

        [JsonProperty("book_series")]
        public List<HardcoverBookSeries> BookSeries { get; set; }

        public List<HardcoverEdition> Editions { get; set; }
    }

    public class HardcoverBookContribution
    {
        public HardcoverAuthor Author { get; set; }
        public string Role { get; set; }
    }

    public class HardcoverBookSeries
    {
        public string Position { get; set; }
        public HardcoverSeries Series { get; set; }
        public HardcoverBook Book { get; set; }
    }

    // Author
    public class HardcoverAuthorData
    {
        [JsonProperty("authors_by_pk")]
        public HardcoverAuthor AuthorByPk { get; set; }

        public List<HardcoverAuthor> Authors { get; set; }
    }

    public class HardcoverAuthor
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Slug { get; set; }
        public string Bio { get; set; }

        [JsonProperty("born_year")]
        public int? BornYear { get; set; }

        [JsonProperty("death_year")]
        public int? DeathYear { get; set; }

        public string Location { get; set; }

        [JsonProperty("books_count")]
        public int? BooksCount { get; set; }

        [JsonProperty("users_count")]
        public int? UsersCount { get; set; }

        [JsonProperty("cached_image")]
        public HardcoverImage CachedImage { get; set; }

        public List<HardcoverBookContribution> Contributions { get; set; }
    }

    // Series
    public class HardcoverSeriesData
    {
        [JsonProperty("series_by_pk")]
        public HardcoverSeries SeriesByPk { get; set; }

        public List<HardcoverSeries> Series { get; set; }
    }

    public class HardcoverSeries
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Slug { get; set; }
        public string Description { get; set; }

        [JsonProperty("books_count")]
        public int? BooksCount { get; set; }

        [JsonProperty("primary_books_count")]
        public int? PrimaryBooksCount { get; set; }

        [JsonProperty("is_completed")]
        public bool? IsCompleted { get; set; }

        [JsonProperty("book_series")]
        public List<HardcoverBookSeries> BookSeries { get; set; }
    }

    // Edition
    public class HardcoverEditionData
    {
        public List<HardcoverEdition> Editions { get; set; }
    }

    public class HardcoverEdition
    {
        public int Id { get; set; }
        public string Title { get; set; }

        [JsonProperty("edition_format")]
        public string EditionFormat { get; set; }

        public int? Pages { get; set; }

        [JsonProperty("release_date")]
        public string ReleaseDate { get; set; }

        [JsonProperty("isbn_10")]
        public string Isbn10 { get; set; }

        [JsonProperty("isbn_13")]
        public string Isbn13 { get; set; }

        public string Asin { get; set; }

        [JsonProperty("image")]
        public HardcoverImage Image { get; set; }

        [JsonProperty("cached_image")]
        public HardcoverImage CachedImage { get; set; }

        public HardcoverPublisher Publisher { get; set; }

        public HardcoverBook Book { get; set; }
    }

    public class HardcoverImage
    {
        public string Url { get; set; }
    }

    public class HardcoverPublisher
    {
        public string Name { get; set; }
    }

    // Author works query
    public class HardcoverAuthorWorksData
    {
        [JsonProperty("authors_by_pk")]
        public HardcoverAuthorWithBooks AuthorByPk { get; set; }
    }

    public class HardcoverAuthorWithBooks
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Slug { get; set; }
        public string Bio { get; set; }

        [JsonProperty("born_year")]
        public int? BornYear { get; set; }

        [JsonProperty("death_year")]
        public int? DeathYear { get; set; }

        [JsonProperty("cached_image")]
        public HardcoverImage CachedImage { get; set; }

        public List<HardcoverContributionWithBook> Contributions { get; set; }
    }

    public class HardcoverContributionWithBook
    {
        public string Role { get; set; }
        public HardcoverBook Book { get; set; }
    }
}
