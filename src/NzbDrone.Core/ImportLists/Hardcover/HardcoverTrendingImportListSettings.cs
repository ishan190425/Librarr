using FluentValidation;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.ImportLists.Hardcover
{
    public class HardcoverTrendingImportListValidator : AbstractValidator<HardcoverTrendingImportListSettings>
    {
        public HardcoverTrendingImportListValidator()
        {
            RuleFor(c => c.Limit).InclusiveBetween(1, 200);
        }
    }

    public class HardcoverTrendingImportListSettings : IImportListSettings
    {
        private static readonly HardcoverTrendingImportListValidator Validator = new();

        public HardcoverTrendingImportListSettings()
        {
            BaseUrl = "https://api.hardcover.app";
            Limit = 50;
        }

        public string BaseUrl { get; set; }

        [FieldDefinition(0, Label = "Limit", HelpText = "Maximum books to import per refresh (1-200).")]
        public int Limit { get; set; }

        public NzbDroneValidationResult Validate()
        {
            return new NzbDroneValidationResult(Validator.Validate(this));
        }
    }
}
