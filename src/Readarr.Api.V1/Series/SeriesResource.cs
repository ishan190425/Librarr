using System.Collections.Generic;
using System.Linq;
using Readarr.Http.REST;

namespace Readarr.Api.V1.Series
{
    public class SeriesResource : RestResource
    {
        public string Title { get; set; }
        public string Description { get; set; }
        public int WorkCount { get; set; }
        public List<SeriesBookLinkResource> Links { get; set; }
    }

    public static class SeriesResourceMapper
    {
        public static SeriesResource ToResource(this NzbDrone.Core.Books.Series model)
        {
            if (model == null)
            {
                return null;
            }

            var links = model.LinkItems?.IsLoaded == true ? model.LinkItems.Value?.ToResource() : null;

            return new SeriesResource
            {
                Id = model.Id,
                Title = model.Title,
                Description = model.Description,
                WorkCount = model.WorkCount,
                Links = links ?? new List<SeriesBookLinkResource>()
            };
        }

        public static List<SeriesResource> ToResource(this IEnumerable<NzbDrone.Core.Books.Series> models)
        {
            return models?.Select(ToResource).ToList();
        }
    }
}
