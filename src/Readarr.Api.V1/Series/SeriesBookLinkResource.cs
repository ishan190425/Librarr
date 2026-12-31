using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Books;
using NzbDrone.Core.MediaCover;
using Readarr.Http.REST;

namespace Readarr.Api.V1.Series
{
    public class SeriesBookLinkResource : RestResource
    {
        public string Position { get; set; }
        public int SeriesPosition { get; set; }
        public int SeriesId { get; set; }
        public int BookId { get; set; }
        public string BookTitle { get; set; }
        public bool Monitored { get; set; }
        public List<MediaCover> Images { get; set; }
    }

    public static class SeriesBookLinkResourceMapper
    {
        public static SeriesBookLinkResource ToResource(this SeriesBookLink model)
        {
            var book = model.Book?.IsLoaded == true ? model.Book.Value : null;
            var edition = book?.Editions?.IsLoaded == true
                ? book.Editions.Value?.FirstOrDefault(e => e.Monitored)
                : null;

            return new SeriesBookLinkResource
            {
                Id = model.Id,
                Position = model.Position,
                SeriesPosition = model.SeriesPosition,
                SeriesId = model.SeriesId,
                BookId = model.BookId,
                BookTitle = book?.Title,
                Monitored = book?.Monitored ?? false,
                Images = edition?.Images ?? new List<MediaCover>()
            };
        }

        public static List<SeriesBookLinkResource> ToResource(this IEnumerable<SeriesBookLink> models)
        {
            return models?.Select(ToResource).ToList();
        }
    }
}
