using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.MetadataSource.Hardcover;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.ImportLists.Hardcover
{
    public class HardcoverTrendingImportList : ImportListBase<HardcoverTrendingImportListSettings>
    {
        private readonly HardcoverProxy _hardcoverProxy;

        public override string Name => "Hardcover Trending";
        public override ImportListType ListType => ImportListType.Other;
        public override TimeSpan MinRefreshInterval => TimeSpan.FromHours(6);

        public HardcoverTrendingImportList(
            HardcoverProxy hardcoverProxy,
            IImportListStatusService importListStatusService,
            IConfigService configService,
            IParsingService parsingService,
            Logger logger)
            : base(importListStatusService, configService, parsingService, logger)
        {
            _hardcoverProxy = hardcoverProxy;
        }

        public override IList<ImportListItemInfo> Fetch()
        {
            var result = new List<ImportListItemInfo>();

            try
            {
                var books = _hardcoverProxy.GetTrendingBooks(Settings.Limit);

                foreach (var book in books)
                {
                    if (book.ForeignBookId.IsNullOrWhiteSpace())
                    {
                        continue;
                    }

                    var meta = book.AuthorMetadata?.IsLoaded == true ? book.AuthorMetadata.Value : null;
                    var authorName = meta?.Name;
                    var authorId = meta?.ForeignAuthorId;

                    result.Add(new ImportListItemInfo
                    {
                        BookGoodreadsId = book.ForeignBookId,
                        Book = book.Title,
                        EditionGoodreadsId = null,
                        Author = authorName,
                        AuthorGoodreadsId = authorId
                    });
                }

                _importListStatusService.RecordSuccess(Definition.Id);
            }
            catch (global::System.Exception ex)
            {
                _logger.Warn(ex, "Hardcover trending import list failed");
                _importListStatusService.RecordFailure(Definition.Id);
            }

            return CleanupListItems(result);
        }

        protected override void Test(List<ValidationFailure> failures)
        {
            failures.AddIfNotNull(TestConnection());
        }

        private ValidationFailure TestConnection()
        {
            try
            {
                var books = _hardcoverProxy.GetTrendingBooks(1);
                if (books == null)
                {
                    return new ValidationFailure(string.Empty, "Hardcover API returned no results. Check API key configuration.");
                }

                return null;
            }
            catch (global::System.Exception ex)
            {
                _logger.Warn(ex, "Unable to connect to Hardcover");
                return new ValidationFailure(string.Empty, "Unable to connect to Hardcover, check the log for more details");
            }
        }
    }
}
