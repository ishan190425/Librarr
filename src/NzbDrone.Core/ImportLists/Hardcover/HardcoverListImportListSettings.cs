using FluentValidation;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.ImportLists.Hardcover
{
    public class HardcoverListImportListValidator : AbstractValidator<HardcoverListImportListSettings>
    {
        public HardcoverListImportListValidator()
        {
            RuleFor(c => c.ListId).GreaterThan(0);
            RuleFor(c => c.Limit).InclusiveBetween(1, 500);
        }
    }

    public class HardcoverListImportListSettings : IImportListSettings
    {
        private static readonly HardcoverListImportListValidator Validator = new();

        public HardcoverListImportListSettings()
        {
            BaseUrl = "https://api.hardcover.app";
            ListId = 0;
            Limit = 100;
        }

        public string BaseUrl { get; set; }

        [FieldDefinition(0, Label = "List ID", HelpText = "Hardcover list ID (from the list URL).")]
        public int ListId { get; set; }

        [FieldDefinition(1, Label = "Limit", HelpText = "Maximum books to import per refresh (1-500).")]
        public int Limit { get; set; }

        public NzbDroneValidationResult Validate()
        {
            return new NzbDroneValidationResult(Validator.Validate(this));
        }
    }
}
