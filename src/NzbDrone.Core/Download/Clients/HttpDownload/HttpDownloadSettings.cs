using FluentValidation;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.ThingiProvider;
using NzbDrone.Core.Validation;
using NzbDrone.Core.Validation.Paths;

namespace NzbDrone.Core.Download.Clients.HttpDownload
{
    public class HttpDownloadSettingsValidator : AbstractValidator<HttpDownloadSettings>
    {
        public HttpDownloadSettingsValidator()
        {
            RuleFor(c => c.DownloadFolder).IsValidPath();
        }
    }

    public class HttpDownloadSettings : IProviderConfig
    {
        private static readonly HttpDownloadSettingsValidator Validator = new HttpDownloadSettingsValidator();

        [FieldDefinition(0, Label = "Download Folder", Type = FieldType.Path, HelpText = "Folder where downloaded files will be saved")]
        public string DownloadFolder { get; set; }

        public NzbDroneValidationResult Validate()
        {
            return new NzbDroneValidationResult(Validator.Validate(this));
        }
    }
}
