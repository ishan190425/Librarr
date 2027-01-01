using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NLog;
using NzbDrone.Core.Books;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.IndexerSearch;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.MetadataSource.Hardcover;
using NzbDrone.Core.MetadataSource.OpenLibrary;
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
        private readonly IAddBookService _addBookService;
        private readonly OpenLibraryProxy _openLibraryProxy;
        private readonly HardcoverProxy _hardcoverProxy;
        private readonly IConfigService _configService;
        private readonly Logger _logger;

        public SeriesController(ISeriesService seriesService,
            ISeriesBookLinkRepository seriesBookLinkRepository,
            IBookService bookService,
            IEditionService editionService,
            IMapCoversToLocal coverService,
            IManageCommandQueue commandQueueManager,
            IAddBookService addBookService,
            OpenLibraryProxy openLibraryProxy,
            HardcoverProxy hardcoverProxy,
            IConfigService configService,
            Logger logger)
        {
            _seriesService = seriesService;
            _seriesBookLinkRepository = seriesBookLinkRepository;
            _bookService = bookService;
            _editionService = editionService;
            _coverService = coverService;
            _commandQueueManager = commandQueueManager;
            _addBookService = addBookService;
            _openLibraryProxy = openLibraryProxy;
            _hardcoverProxy = hardcoverProxy;
            _configService = configService;
            _logger = logger;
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
                var validLinks = links.Where(l => l.BookId > 0).ToList();
                var bookIds = validLinks.Select(l => l.BookId).Distinct().ToList();

                List<Book> books;
                try
                {
                    books = _bookService.GetBooks(bookIds);
                }
                catch
                {
                    books = bookIds.SelectMany(id =>
                    {
                        try
                        {
                            return new[] { _bookService.GetBook(id) };
                        }
                        catch
                        {
                            return global::System.Array.Empty<Book>();
                        }
                    }).ToList();
                }

                var bookDict = books.ToDictionary(b => b.Id);

                var monitoredEditions = _editionService.GetEditionsByBook(bookIds)
                    .Where(e => e.Monitored)
                    .GroupBy(e => e.BookId)
                    .ToDictionary(g => g.Key, g => g.First());

                var linkResources = validLinks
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

            if (!links.Any())
            {
                return NotFound();
            }

            var bookIds = links.Select(l => l.BookId).ToList();
            var existingBooks = _bookService.GetBooks(bookIds);

            var addedCount = 0;
            var seedBook = existingBooks.FirstOrDefault();
            if (seedBook != null)
            {
                var existingForeignIds = existingBooks.Select(b => b.ForeignBookId).ToHashSet();
                var seriesWorkIds = _configService.MetadataSourceType.Equals("Hardcover", global::System.StringComparison.OrdinalIgnoreCase)
                    ? _hardcoverProxy.GetSeriesWorkIds(seedBook.ForeignBookId)
                    : _openLibraryProxy.GetSeriesWorkIds(seedBook.ForeignBookId);

                foreach (var workId in seriesWorkIds)
                {
                    if (existingForeignIds.Contains(workId))
                    {
                        continue;
                    }

                    try
                    {
                        var newBook = new Book
                        {
                            ForeignBookId = workId,
                            Monitored = true,
                            AddOptions = new AddBookOptions
                            {
                                SearchForNewBook = true
                            }
                        };

                        _addBookService.AddBook(newBook);
                        addedCount++;
                        _logger.Info("Added series book {0} from Open Library", workId);
                    }
                    catch (global::System.Exception ex)
                    {
                        _logger.Warn(ex, "Failed to add series book {0}", workId);
                    }
                }
            }

            var updatedLinks = _seriesBookLinkRepository.GetLinksBySeries(id);
            var allBookIds = updatedLinks.Select(l => l.BookId).ToList();
            _bookService.SetMonitored(allBookIds, true);
            _commandQueueManager.Push(new BookSearchCommand(allBookIds));

            return Ok(new { monitored = allBookIds.Count, added = addedCount });
        }
    }
}
