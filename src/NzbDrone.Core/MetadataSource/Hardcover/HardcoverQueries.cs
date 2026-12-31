namespace NzbDrone.Core.MetadataSource.Hardcover
{
    internal static class HardcoverQueries
    {
        public const string SearchBooks = @"
query ($q: String!) {
  search(query: $q, query_type: ""Book"", per_page: 20, page: 1) {
    results
  }
}";

        public const string SearchAuthors = @"
query ($q: String!) {
  search(query: $q, query_type: ""Author"", per_page: 20, page: 1) {
    results
  }
}";

        public const string SearchSeries = @"
query ($q: String!) {
  search(query: $q, query_type: ""Series"", per_page: 10, page: 1) {
    results
  }
}";

        public const string GetBookById = @"
query ($id: Int!) {
  books_by_pk(id: $id) {
    id title subtitle slug description release_year release_date pages
    rating ratings_count users_count users_read_count
    cached_image cached_contributors cached_tags
    contributions { role author { id name slug cached_image } }
    book_series { position series { id name slug books_count primary_books_count is_completed } }
    editions { id title edition_format pages release_date isbn_10 isbn_13 asin cached_image publisher { name } }
  }
}";

        public const string GetBooksByTitle = @"
query ($title: String!) {
  books(where: {title: {_ilike: $title}}, order_by: {users_read_count: desc}, limit: 20) {
    id title subtitle slug description release_year release_date pages
    rating ratings_count users_count users_read_count
    cached_image cached_contributors
    contributions { role author { id name slug } }
    book_series { position series { id name slug } }
  }
}";

        public const string GetAuthorById = @"
query ($id: Int!) {
  authors_by_pk(id: $id) {
    id name slug bio born_year death_year cached_image
    contributions(order_by: {book: {release_year: desc_nulls_last}}) {
      role
      book {
        id title slug release_year release_date pages
        rating ratings_count cached_image cached_contributors
        book_series { position series { id name slug } }
        editions { id title edition_format pages release_date isbn_10 isbn_13 asin cached_image publisher { name } }
      }
    }
  }
}";

        public const string GetSeriesById = @"
query ($id: Int!) {
  series_by_pk(id: $id) {
    id name slug description books_count primary_books_count is_completed
    book_series(order_by: {position: asc}) {
      position
      book {
        id title slug release_year release_date pages
        rating ratings_count cached_image cached_contributors
        contributions { role author { id name slug } }
        editions { id title edition_format pages release_date isbn_10 isbn_13 asin cached_image publisher { name } }
      }
    }
  }
}";

        public const string GetEditionsByBookId = @"
query ($book_id: Int!) {
  editions(where: {book_id: {_eq: $book_id}}) {
    id title edition_format pages release_date isbn_10 isbn_13 asin
    cached_image publisher { name }
  }
}";

        public const string GetEditionByIsbn = @"
query ($isbn: String!) {
  editions(where: {isbn_13: {_eq: $isbn}}, limit: 1) {
    id title edition_format pages release_date isbn_10 isbn_13 asin
    cached_image publisher { name }
    book { id title slug release_year cached_image cached_contributors
           contributions { role author { id name slug } } }
  }
}";

        public const string GetEditionByIsbn10 = @"
query ($isbn: String!) {
  editions(where: {isbn_10: {_eq: $isbn}}, limit: 1) {
    id title edition_format pages release_date isbn_10 isbn_13 asin
    cached_image publisher { name }
    book { id title slug release_year cached_image cached_contributors
           contributions { role author { id name slug } } }
  }
}";

        public const string GetEditionByAsin = @"
query ($asin: String!) {
  editions(where: {asin: {_eq: $asin}}, limit: 1) {
    id title edition_format pages release_date isbn_10 isbn_13 asin
    cached_image publisher { name }
    book { id title slug release_year cached_image cached_contributors
           contributions { role author { id name slug } } }
  }
}";
    }
}
