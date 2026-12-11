using Evidentia.Modules.Evidences.Application.Abstractions.DocumentEngine;
using Microsoft.Extensions.Options;

namespace Evidentia.Modules.Evidences.Infrastructure.DocumentEngine;

internal sealed class EvidenceExtractionSettings(IOptions<DocumentEngineOptions> options) : IEvidenceExtractionSettings
{
    public bool ExtractOnUpload => options.Value.ExtractOnUpload;
}
