using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Books;
using NzbDrone.Core.MetadataSource.Hardcover.Resources;
using NzbDrone.Core.MetadataSource.OpenLibrary;
using MediaCoverEntity = NzbDrone.Core.MediaCover.MediaCover;
using MediaCoverTypes = NzbDrone.Core.MediaCover.MediaCoverTypes;

namespace NzbDrone.Core.MetadataSource.Hardcover.Mappers
{
    internal static class HardcoverMapper
    {
        public static Author ToAuthor(HardcoverAuthorWithBooks resource)
        {
            if (resource == null)
            {
                return null;
            }

            var metadata = ToAuthorMetadata(resource);
            var books = ToBooks(resource.Contributions, metadata);
            var series = ExtractSeries(resource.Contributions);

            return new Author
            {
                Metadata = metadata,
                CleanName = Parser.Parser.CleanAuthorName(metadata.Name),
                Monitored = true,
                Series = series,
                Books = books,
            };
        }

        public static AuthorMetadata ToAuthorMetadata(HardcoverAuthorWithBooks resource)
        {
            var foreignId = HardcoverIdHelper.AuthorId(resource.Id);

            var metadata = new AuthorMetadata
            {
                ForeignAuthorId = foreignId,
                TitleSlug = foreignId,
                Name = resource.Name?.CleanSpaces() ?? string.Empty,
                Overview = resource.Bio,
                Status = resource.DeathYear.HasValue
                    ? AuthorStatusType.Ended
                    : AuthorStatusType.Continuing,
            };

            if (resource.BornYear.HasValue)
            {
                metadata.Born = new DateTime(resource.BornYear.Value, 1, 1);
            }

            if (resource.DeathYear.HasValue)
            {
                metadata.Died = new DateTime(resource.DeathYear.Value, 1, 1);
            }

            metadata.SortName = metadata.Name?.ToLowerInvariant();
            metadata.NameLastFirst = metadata.Name.ToLastFirst();
            metadata.SortNameLastFirst = metadata.NameLastFirst?.ToLowerInvariant();

            if (resource.CachedImage?.Url.IsNotNullOrWhiteSpace() == true)
            {
                metadata.Images = new List<MediaCoverEntity>
                {
                    new MediaCoverEntity { Url = resource.CachedImage.Url, CoverType = MediaCoverTypes.Poster }
                };
            }

            return metadata;
        }

        public static AuthorMetadata ToAuthorMetadataSlim(HardcoverAuthor resource)
        {
            if (resource == null)
            {
                return null;
            }

            var foreignId = HardcoverIdHelper.AuthorId(resource.Id);
            var metadata = new AuthorMetadata
            {
                ForeignAuthorId = foreignId,
                TitleSlug = foreignId,
                Name = resource.Name?.CleanSpaces() ?? string.Empty,
                Status = AuthorStatusType.Continuing,
            };

            metadata.SortName = metadata.Name?.ToLowerInvariant();
            metadata.NameLastFirst = metadata.Name.ToLastFirst();
            metadata.SortNameLastFirst = metadata.NameLastFirst?.ToLowerInvariant();

            if (resource.CachedImage?.Url.IsNotNullOrWhiteSpace() == true)
            {
                metadata.Images = new List<MediaCoverEntity>
                {
                    new MediaCoverEntity { Url = resource.CachedImage.Url, CoverType = MediaCoverTypes.Poster }
                };
            }

            return metadata;
        }

        public static Book ToBook(HardcoverBook resource, AuthorMetadata authorMetadata = null)
        {
            if (resource == null)
            {
                return null;
            }

            var foreignBookId = HardcoverIdHelper.BookId(resource.Id);
            var editions = ToEditions(resource.Editions, foreignBookId, resource.Title);
            if (editions.Count == 0)
            {
                editions.Add(MakePlaceholderEdition(foreignBookId, resource));
            }

            var releaseDate = ParseReleaseDate(resource.ReleaseDate, resource.ReleaseYear);

            // Extract author from contributions if not provided
            if (authorMetadata == null && resource.Contributions?.Count > 0)
            {
                var primaryAuthor = resource.Contributions[0].Author;
                if (primaryAuthor != null)
                {
                    authorMetadata = ToAuthorMetadataSlim(primaryAuthor);
                }
            }

            return new Book
            {
                ForeignBookId = foreignBookId,
                TitleSlug = foreignBookId,
                Title = resource.Title,
                CleanTitle = Parser.Parser.CleanAuthorName(resource.Title),
                ReleaseDate = releaseDate ?? PlaceholderReleaseDate.Value,
                Ratings = new Ratings
                {
                    Value = resource.Rating.HasValue ? (decimal)resource.Rating.Value : 0m,
                    Votes = resource.RatingsCount ?? 0,
                },
                AnyEditionOk = true,
                Monitored = true,
                Editions = editions,
                AuthorMetadata = authorMetadata,
            };
        }

        public static List<Book> ToBooks(List<HardcoverContributionWithBook> contributions, AuthorMetadata authorMetadata)
        {
            if (contributions == null || contributions.Count == 0)
            {
                return new List<Book>();
            }

            return contributions
                .Where(c => c.Book != null && c.Book.Title.IsNotNullOrWhiteSpace())
                .Select(c => ToBook(c.Book, authorMetadata))
                .ToList();
        }

        public static List<Edition> ToEditions(List<HardcoverEdition> editions, string parentBookId, string bookTitle)
        {
            if (editions == null || editions.Count == 0)
            {
                return new List<Edition>();
            }

            return editions
                .Select(e =>
                {
                    var foreignEditionId = HardcoverIdHelper.EditionId(e.Id);
                    return new Edition
                    {
                        ForeignEditionId = foreignEditionId,
                        TitleSlug = foreignEditionId,
                        Title = e.Title.IsNotNullOrWhiteSpace() ? e.Title : bookTitle,
                        Monitored = true,
                        PageCount = e.Pages ?? 0,
                        ReleaseDate = ParseReleaseDate(e.ReleaseDate, null),
                        Isbn13 = e.Isbn13,
                        Asin = e.Asin,
                        Format = e.EditionFormat,
                        Publisher = e.Publisher?.Name,
                        Images = BuildEditionImages(e),
                    };
                })
                .ToList();
        }

        public static List<Series> ExtractSeries(List<HardcoverContributionWithBook> contributions)
        {
            if (contributions == null)
            {
                return new List<Series>();
            }

            var seriesDict = new Dictionary<int, (Series Series, List<SeriesBookLink> Links)>();

            foreach (var contribution in contributions)
            {
                if (contribution.Book?.BookSeries == null)
                {
                    continue;
                }

                foreach (var bs in contribution.Book.BookSeries)
                {
                    if (bs.Series == null)
                    {
                        continue;
                    }

                    if (!seriesDict.ContainsKey(bs.Series.Id))
                    {
                        var series = new Series
                        {
                            ForeignSeriesId = HardcoverIdHelper.SeriesId(bs.Series.Id),
                            Title = bs.Series.Name,
                            Description = bs.Series.Description,
                            Numbered = true,
                            WorkCount = bs.Series.BooksCount ?? 0,
                            PrimaryWorkCount = bs.Series.PrimaryBooksCount ?? 0,
                        };
                        seriesDict[bs.Series.Id] = (series, new List<SeriesBookLink>());
                    }

                    var seriesPosition = 0;
                    var posStr = bs.Position ?? string.Empty;
                    if (posStr.Length > 0)
                    {
                        int.TryParse(posStr.Split('.')[0], out seriesPosition);
                    }

                    var foreignBookId = HardcoverIdHelper.BookId(contribution.Book.Id);
                    var link = new SeriesBookLink
                    {
                        Position = posStr,
                        SeriesPosition = seriesPosition,
                        IsPrimary = true,
                        Book = new Book { ForeignBookId = foreignBookId, Title = contribution.Book.Title ?? string.Empty },
                    };
                    seriesDict[bs.Series.Id].Links.Add(link);
                }
            }

            return seriesDict.Values
                .Select(x =>
                {
                    x.Series.LinkItems = x.Links;
                    return x.Series;
                })
                .ToList();
        }

        public static CoverCandidate ToCoverCandidate(HardcoverEdition edition)
        {
            var imageUrl = edition.CachedImage?.Url;
            if (imageUrl.IsNullOrWhiteSpace())
            {
                return null;
            }

            return new CoverCandidate
            {
                Url = imageUrl,
                Source = "edition",
                EditionTitle = edition.Title ?? "Unknown",
                Publisher = edition.Publisher?.Name,
            };
        }

        private static Edition MakePlaceholderEdition(string foreignBookId, HardcoverBook resource)
        {
            var images = new List<MediaCoverEntity>();
            if (resource.CachedImage?.Url.IsNotNullOrWhiteSpace() == true)
            {
                images.Add(new MediaCoverEntity { Url = resource.CachedImage.Url, CoverType = MediaCoverTypes.Cover });
            }

            return new Edition
            {
                ForeignEditionId = foreignBookId,
                TitleSlug = foreignBookId,
                Title = resource.Title,
                Overview = resource.Description ?? string.Empty,
                PageCount = resource.Pages ?? 0,
                Monitored = true,
                Images = images,
            };
        }

        private static List<MediaCoverEntity> BuildEditionImages(HardcoverEdition edition)
        {
            var images = new List<MediaCoverEntity>();
            var url = edition.CachedImage?.Url;
            if (url.IsNotNullOrWhiteSpace())
            {
                images.Add(new MediaCoverEntity { Url = url, CoverType = MediaCoverTypes.Cover });
            }

            return images;
        }

        private static DateTime? ParseReleaseDate(string dateStr, int? year)
        {
            if (dateStr.IsNotNullOrWhiteSpace())
            {
                if (DateTime.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                {
                    return parsed;
                }
            }

            if (year.HasValue && year.Value > 0)
            {
                return new DateTime(year.Value, 1, 1);
            }

            return null;
        }
    }
}
