using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.Books;
using NzbDrone.Core.IndexerSearch;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Messaging.Commands;
using Readarr.Http;

namespace Readarr.Api.V1.Series
{
    [V1ApiController]
    public class SeriesController : Controller
    {
        private readonly ISeriesService _seriesService;
        private readonly ISeriesBookLinkRepository _seriesBookLinkRepository;
        private readonly IBookService _bookService;
        private readonly IEditionService _editionService;
        private readonly IMapCoversToLocal _coverService;
        private readonly IManageCommandQueue _commandQueueManager;

        public SeriesController(ISeriesService seriesService,
            ISeriesBookLinkRepository seriesBookLinkRepository,
            IBookService bookService,
            IEditionService editionService,
            IMapCoversToLocal coverService,
            IManageCommandQueue commandQueueManager)
        {
            _seriesService = seriesService;
            _seriesBookLinkRepository = seriesBookLinkRepository;
            _bookService = bookService;
            _editionService = editionService;
            _coverService = coverService;
            _commandQueueManager = commandQueueManager;
        }

        [HttpGet]
        public List<SeriesResource> GetSeries([FromQuery] int? authorId)
        {
            var allSeries = authorId.HasValue
                ? _seriesService.GetByAuthorId(authorId.Value)
                : _seriesService.GetAll();

            var result = new List<SeriesResource>();

            foreach (var series in allSeries)
            {
                var links = _seriesBookLinkRepository.GetLinksBySeries(series.Id);
                var bookIds = links.Select(l => l.BookId).ToList();
                var books = _bookService.GetBooks(bookIds);
                var bookDict = books.ToDictionary(b => b.Id);

                var monitoredEditions = _editionService.GetEditionsByBook(bookIds)
                    .Where(e => e.Monitored)
                    .GroupBy(e => e.BookId)
                    .ToDictionary(g => g.Key, g => g.First());

                var linkResources = links
                    .OrderBy(l => l.SeriesPosition)
                    .Select(l =>
                    {
                        bookDict.TryGetValue(l.BookId, out var book);
                        monitoredEditions.TryGetValue(l.BookId, out var edition);

                        var images = edition?.Images ?? new List<MediaCover>();
                        if (book != null && images.Any())
                        {
                            _coverService.ConvertToLocalUrls(book.Id, MediaCoverEntity.Book, images);
                        }

                        return new SeriesBookLinkResource
                        {
                            Id = l.Id,
                            Position = l.Position,
                            SeriesPosition = l.SeriesPosition,
                            SeriesId = l.SeriesId,
                            BookId = l.BookId,
                            BookTitle = book?.Title,
                            Monitored = book?.Monitored ?? false,
                            Images = images
                        };
                    })
                    .ToList();

                result.Add(new SeriesResource
                {
                    Id = series.Id,
                    Title = series.Title,
                    Description = series.Description,
                    WorkCount = series.WorkCount,
                    Links = linkResources
                });
            }

            return result;
        }

        [HttpPost("{id}/search")]
        public IActionResult SearchSeries(int id)
        {
            var links = _seriesBookLinkRepository.GetLinksBySeries(id);
            var bookIds = links.Select(l => l.BookId).ToList();

            if (!bookIds.Any())
            {
                return NotFound();
            }

            _bookService.SetMonitored(bookIds, true);
            _commandQueueManager.Push(new BookSearchCommand(bookIds));

            return Ok(new { monitored = bookIds.Count });
        }
    }
}
