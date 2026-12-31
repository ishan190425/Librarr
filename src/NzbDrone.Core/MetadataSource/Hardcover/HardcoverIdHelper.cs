using NzbDrone.Common.Extensions;

namespace NzbDrone.Core.MetadataSource.Hardcover
{
    public static class HardcoverIdHelper
    {
        private const string BookPrefix = "hc-b-";
        private const string AuthorPrefix = "hc-a-";
        private const string EditionPrefix = "hc-e-";
        private const string SeriesPrefix = "hc-s-";

        public static bool IsHardcoverId(string id) =>
            id.IsNotNullOrWhiteSpace() && id.StartsWith("hc-");

        public static bool IsBookId(string id) =>
            id.IsNotNullOrWhiteSpace() && id.StartsWith(BookPrefix);

        public static bool IsAuthorId(string id) =>
            id.IsNotNullOrWhiteSpace() && id.StartsWith(AuthorPrefix);

        public static bool IsEditionId(string id) =>
            id.IsNotNullOrWhiteSpace() && id.StartsWith(EditionPrefix);

        public static bool IsSeriesId(string id) =>
            id.IsNotNullOrWhiteSpace() && id.StartsWith(SeriesPrefix);

        public static string BookId(int id) => BookPrefix + id;
        public static string AuthorId(int id) => AuthorPrefix + id;
        public static string EditionId(int id) => EditionPrefix + id;
        public static string SeriesId(int id) => SeriesPrefix + id;

        public static int? ParseNumericId(string id)
        {
            if (id.IsNullOrWhiteSpace())
            {
                return null;
            }

            // Strip any hc- prefix
            var numeric = id;
            if (id.StartsWith("hc-"))
            {
                var lastDash = id.LastIndexOf('-');
                if (lastDash > 2)
                {
                    numeric = id.Substring(lastDash + 1);
                }
            }

            return int.TryParse(numeric, out var result) ? result : null;
        }
    }
}
