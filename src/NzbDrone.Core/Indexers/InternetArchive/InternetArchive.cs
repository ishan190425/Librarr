using NLog;
using NzbDrone.Common.Http;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Parser;

namespace NzbDrone.Core.Indexers.InternetArchive
{
    public class InternetArchive : HttpIndexerBase<InternetArchiveSettings>
    {
        public override string Name => "Internet Archive";

        public override DownloadProtocol Protocol => DownloadProtocol.Http;

        public override bool SupportsRss => true;
        public override bool SupportsSearch => true;

        public InternetArchive(IHttpClient httpClient, IIndexerStatusService indexerStatusService, IConfigService configService, IParsingService parsingService, Logger logger)
            : base(httpClient, indexerStatusService, configService, parsingService, logger)
        {
        }

        public override IIndexerRequestGenerator GetRequestGenerator()
        {
            return new InternetArchiveRequestGenerator
            {
                Settings = Settings
            };
        }

        public override IParseIndexerResponse GetParser()
        {
            return new InternetArchiveParser();
        }
    }
}
