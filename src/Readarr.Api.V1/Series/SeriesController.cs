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
using NzbDrone.Core.RootFolders;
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
        private readonly IRootFolderService _rootFolderService;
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
            IRootFolderService rootFolderService,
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
            _rootFolderService = rootFolderService;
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

        [HttpGet("lookup")]
        public IActionResult LookupSeries([FromQuery] string term)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return Ok(new List<object>());
            }

            var results = _hardcoverProxy.SearchForNewSeries(term);

            var existingSeries = _seriesService.GetAll()
                .Select(s => s.ForeignSeriesId)
                .ToHashSet();

            var response = results.Select(r => new
            {
                id = r.Id,
                foreignSeriesId = $"hc-s-{r.Id}",
                title = r.Name,
                booksCount = r.BooksCount,
                imageUrl = r.ImageUrl,
                inLibrary = existingSeries.Contains($"hc-s-{r.Id}")
            });

            return Ok(response);
        }

        [HttpPost("add/{hardcoverId}")]
        public IActionResult AddSeries(int hardcoverId)
        {
            var foreignSeriesId = $"hc-s-{hardcoverId}";

            var existing = _seriesService.GetAll()
                .FirstOrDefault(s => s.ForeignSeriesId == foreignSeriesId);

            if (existing != null)
            {
                return Ok(new { seriesId = existing.Id, message = "Series already exists", added = 0 });
            }

            var workIds = _hardcoverProxy.GetSeriesWorkIdsWithPositions(foreignSeriesId, true);

            if (!workIds.Any())
            {
                return NotFound(new { message = "Series not found on Hardcover" });
            }

            var addedCount = 0;
            var rootFolder = _rootFolderService.All().FirstOrDefault()?.Path ?? string.Empty;

            // Create the series record
            var series = new global::NzbDrone.Core.Books.Series
            {
                ForeignSeriesId = foreignSeriesId,
                Title = "New Series",
                Numbered = true,
            };

            _seriesService.InsertMany(new List<global::NzbDrone.Core.Books.Series> { series });

            foreach (var (workId, position) in workIds)
            {
                try
                {
                    var newBook = new Book
                    {
                        ForeignBookId = workId,
                        Monitored = true,
                        AddOptions = new AddBookOptions { SearchForNewBook = true }
                    };

                    newBook.Author.Value.RootFolderPath = rootFolder;
                    var added = _addBookService.AddBook(newBook);

                    if (added?.Id > 0)
                    {
                        int.TryParse(position, out var posInt);
                        var link = new SeriesBookLink
                        {
                            SeriesId = series.Id,
                            BookId = added.Id,
                            Position = position,
                            SeriesPosition = posInt,
                            IsPrimary = true
                        };

                        _seriesBookLinkRepository.Insert(link);
                        addedCount++;
                    }
                }
                catch (global::System.Exception ex)
                {
                    _logger.Warn(ex, "Failed to add series book {0}", workId);
                }
            }

            return Ok(new { seriesId = series.Id, added = addedCount });
        }

        [HttpPost("{id}/search")]
        public IActionResult SearchSeries(int id)
        {
            var links = _seriesBookLinkRepository.GetLinksBySeries(id);

            if (!links.Any())
            {
                return NotFound();
            }

            var bookIds = links.Select(l => l.BookId).Where(bid => bid > 0).Distinct().ToList();

            List<Book> existingBooks;
            try
            {
                existingBooks = _bookService.GetBooks(bookIds);
            }
            catch
            {
                existingBooks = bookIds.SelectMany(bid =>
                {
                    try
                    {
                        return new[] { _bookService.GetBook(bid) };
                    }
                    catch
                    {
                        return global::System.Array.Empty<Book>();
                    }
                }).ToList();
            }

            var addedCount = 0;
            var seedBook = existingBooks.FirstOrDefault();
            if (seedBook != null)
            {
                var seedAuthor = seedBook.Author?.Value;
                var rootFolder = seedAuthor?.Path != null
                    ? global::System.IO.Path.GetDirectoryName(seedAuthor.Path)
                    : _rootFolderService.All().FirstOrDefault()?.Path;

                var existingForeignIds = existingBooks.Select(b => b.ForeignBookId).ToHashSet();
                var seriesWorkIdsWithPositions = _configService.MetadataSourceType.Equals("Hardcover", global::System.StringComparison.OrdinalIgnoreCase)
                    ? _hardcoverProxy.GetSeriesWorkIdsWithPositions(seedBook.ForeignBookId)
                    : _openLibraryProxy.GetSeriesWorkIds(seedBook.ForeignBookId)
                        .Select(wid => (WorkId: wid, Position: string.Empty)).ToList();

                foreach (var (workId, position) in seriesWorkIdsWithPositions)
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

                        newBook.Author.Value.RootFolderPath = rootFolder ?? string.Empty;
                        var addedBook = _addBookService.AddBook(newBook);
                        addedCount++;

                        if (addedBook?.Id > 0)
                        {
                            int.TryParse(position, out var posInt);
                            var link = new SeriesBookLink
                            {
                                SeriesId = id,
                                BookId = addedBook.Id,
                                Position = position,
                                SeriesPosition = posInt,
                                IsPrimary = true
                            };

                            _seriesBookLinkRepository.Insert(link);
                        }

                        _logger.Info("Added series book {0} at position {1}", workId, position);
                    }
                    catch (global::System.Exception ex)
                    {
                        _logger.Warn(ex, "Failed to add series book {0}", workId);
                    }
                }
            }

            // Clean up any orphan links and reload
            var updatedLinks = _seriesBookLinkRepository.GetLinksBySeries(id);
            var orphanLinks = updatedLinks.Where(l => l.BookId <= 0).ToList();

            foreach (var orphan in orphanLinks)
            {
                _seriesBookLinkRepository.Delete(orphan.Id);
            }

            var allBookIds = updatedLinks.Select(l => l.BookId).Where(bid => bid > 0).Distinct().ToList();

            if (allBookIds.Any())
            {
                _bookService.SetMonitored(allBookIds, true);
                _commandQueueManager.Push(new BookSearchCommand(allBookIds));
            }

            return Ok(new { monitored = allBookIds.Count, added = addedCount });
        }
    }
}
