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
    public class HardcoverListImportList : ImportListBase<HardcoverListImportListSettings>
    {
        private readonly HardcoverProxy _hardcoverProxy;

        public override string Name => "Hardcover List";
        public override ImportListType ListType => ImportListType.Other;
        public override TimeSpan MinRefreshInterval => TimeSpan.FromHours(12);

        public HardcoverListImportList(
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
                var books = _hardcoverProxy.GetListBooks(Settings.ListId, Settings.Limit);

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
                _logger.Warn(ex, "Hardcover list import failed");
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
                var books = _hardcoverProxy.GetListBooks(Settings.ListId, 1);
                if (books == null)
                {
                    return new ValidationFailure(
                        nameof(Settings.ListId),
                        "Hardcover list returned no results. Verify the list ID and API key.");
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
