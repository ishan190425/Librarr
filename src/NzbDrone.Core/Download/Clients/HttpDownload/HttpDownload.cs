using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Download.Clients.Blackhole;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Organizer;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.RemotePathMappings;

namespace NzbDrone.Core.Download.Clients.HttpDownload
{
    public class HttpDownload : DownloadClientBase<HttpDownloadSettings>
    {
        private readonly IHttpClient _httpClient;
        private readonly IScanWatchFolder _scanWatchFolder;

        public TimeSpan ScanGracePeriod { get; set; }

        public override string Name => "HTTP Download";
        public override DownloadProtocol Protocol => DownloadProtocol.Http;

        public HttpDownload(IScanWatchFolder scanWatchFolder,
                            IHttpClient httpClient,
                            IConfigService configService,
                            IDiskProvider diskProvider,
                            IRemotePathMappingService remotePathMappingService,
                            Logger logger)
            : base(configService, diskProvider, remotePathMappingService, logger)
        {
            _httpClient = httpClient;
            _scanWatchFolder = scanWatchFolder;

            ScanGracePeriod = TimeSpan.FromSeconds(30);
        }

        public override async Task<string> Download(RemoteBook remoteBook, IIndexer indexer)
        {
            var url = remoteBook.Release.DownloadUrl;
            var title = FileNameBuilder.CleanFileName(remoteBook.Release.Title);

            var ext = Path.GetExtension(new Uri(url).AbsolutePath);
            if (ext.IsNullOrWhiteSpace())
            {
                ext = ".pdf";
            }

            var downloadId = Guid.NewGuid().ToString("N");
            var outputFolder = Path.Combine(Settings.DownloadFolder, title);
            _diskProvider.CreateFolder(outputFolder);

            var filePath = Path.Combine(outputFolder, title + ext);

            var request = new HttpRequest(url);
            var response = await _httpClient.GetAsync(request);

            File.WriteAllBytes(filePath, response.ResponseData);

            _logger.Debug("HTTP Download succeeded, saved to: {0} (id: {1})", filePath, downloadId);

            return downloadId;
        }

        public override IEnumerable<DownloadClientItem> GetItems()
        {
            foreach (var item in _scanWatchFolder.GetItems(Settings.DownloadFolder, ScanGracePeriod))
            {
                yield return new DownloadClientItem
                {
                    DownloadClientInfo = DownloadClientItemClientInfo.FromDownloadClient(this, false),
                    DownloadId = Definition.Name + "_" + item.DownloadId,
                    Category = "Readarr",
                    Title = item.Title,

                    TotalSize = item.TotalSize,
                    RemainingTime = item.RemainingTime,

                    OutputPath = item.OutputPath,

                    Status = item.Status,

                    CanBeRemoved = true,
                    CanMoveFiles = true
                };
            }
        }

        public override void RemoveItem(DownloadClientItem item, bool deleteData)
        {
            if (!deleteData)
            {
                throw new NotSupportedException("HTTP Download cannot remove DownloadItem without deleting the data as well, ignoring.");
            }

            DeleteItemData(item);
        }

        public override DownloadClientInfo GetStatus()
        {
            return new DownloadClientInfo
            {
                IsLocalhost = true,
                OutputRootFolders = new List<OsPath> { new OsPath(Settings.DownloadFolder) }
            };
        }

        protected override void Test(List<ValidationFailure> failures)
        {
            failures.AddIfNotNull(TestFolder(Settings.DownloadFolder, "DownloadFolder"));
        }
    }
}
