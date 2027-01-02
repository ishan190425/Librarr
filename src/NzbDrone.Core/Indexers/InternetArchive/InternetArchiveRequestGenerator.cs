using System;
using System.Collections.Generic;
using NzbDrone.Common.Http;
using NzbDrone.Core.IndexerSearch.Definitions;

namespace NzbDrone.Core.Indexers.InternetArchive
{
    public class InternetArchiveRequestGenerator : IIndexerRequestGenerator
    {
        public InternetArchiveSettings Settings { get; set; }

        public IndexerPageableRequestChain GetRecentRequests()
        {
            var pageableRequests = new IndexerPageableRequestChain();

            var url = $"{Settings.BaseUrl}/advancedsearch.php?q=mediatype:texts+-collection:inlibrary&fl[]=identifier&fl[]=title&fl[]=creator&fl[]=format&fl[]=item_size&output=json&rows=20&sort[]=addeddate+desc";

            pageableRequests.Add(GetRequest(url));

            return pageableRequests;
        }

        public IndexerPageableRequestChain GetSearchRequests(BookSearchCriteria searchCriteria)
        {
            var pageableRequests = new IndexerPageableRequestChain();

            if (!string.IsNullOrEmpty(searchCriteria.BookIsbn))
            {
                var isbnUrl = $"{Settings.BaseUrl}/advancedsearch.php?q=isbn:{searchCriteria.BookIsbn}+AND+mediatype:texts+-collection:inlibrary&fl[]=identifier&fl[]=title&fl[]=creator&fl[]=format&fl[]=item_size&output=json&rows=20";
                pageableRequests.Add(GetRequest(isbnUrl));
            }

            var query = Uri.EscapeDataString(searchCriteria.BookQuery);
            var author = Uri.EscapeDataString(searchCriteria.AuthorQuery);

            pageableRequests.AddTier();

            var url = $"{Settings.BaseUrl}/advancedsearch.php?q={author}+{query}+AND+mediatype:texts+-collection:inlibrary&fl[]=identifier&fl[]=title&fl[]=creator&fl[]=format&fl[]=item_size&output=json&rows=20";

            pageableRequests.Add(GetRequest(url));

            return pageableRequests;
        }

        public IndexerPageableRequestChain GetSearchRequests(AuthorSearchCriteria searchCriteria)
        {
            var pageableRequests = new IndexerPageableRequestChain();

            var author = Uri.EscapeDataString(searchCriteria.AuthorQuery);

            var url = $"{Settings.BaseUrl}/advancedsearch.php?q={author}+AND+mediatype:texts+-collection:inlibrary&fl[]=identifier&fl[]=title&fl[]=creator&fl[]=format&fl[]=item_size&output=json&rows=20";

            pageableRequests.Add(GetRequest(url));

            return pageableRequests;
        }

        private IEnumerable<IndexerRequest> GetRequest(string url)
        {
            yield return new IndexerRequest(url, HttpAccept.Json);
        }
    }
}
