using MYG.VisionQC.Core.Imaging;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.Core.Measurements;

/// <summary>
/// A pure measurement function. Implementations must not mutate <paramref name="crop"/>
/// and must return a new <see cref="MeasurementResult"/>.
/// Functions handled by the engine (ExternalQr, ButtonWait) do not implement this interface.
/// </summary>
public interface IMeasurement
{
    MeasurementFunction Function { get; }

    MeasurementResult Run(GrayImage crop, MeasurementContext ctx);
}
