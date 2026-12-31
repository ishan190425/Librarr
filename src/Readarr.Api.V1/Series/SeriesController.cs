using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.Books;
using Readarr.Http;

namespace Readarr.Api.V1.Series
{
    [V1ApiController]
    public class SeriesController : Controller
    {
        protected readonly ISeriesService _seriesService;

        public SeriesController(ISeriesService seriesService)
        {
            _seriesService = seriesService;
        }

        [HttpGet]
        public List<SeriesResource> GetSeries([FromQuery] int? authorId)
        {
            if (authorId.HasValue)
            {
                return _seriesService.GetByAuthorId(authorId.Value).ToResource();
            }

            return _seriesService.GetAll().ToResource();
        }
    }
}
