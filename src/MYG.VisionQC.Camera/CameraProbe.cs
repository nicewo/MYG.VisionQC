using OpenCvSharp;

namespace MYG.VisionQC.Camera;

/// <summary>Detects which camera indices are usable.</summary>
public static class CameraProbe
{
    private const int MaxIndex = 5;

    /// <summary>Tries indices 0..5 and returns the ones that open and deliver a frame.</summary>
    public static IReadOnlyList<int> List()
    {
        var result = new List<int>();
        for (int i = 0; i <= MaxIndex; i++)
        {
            try
            {
                using var cap = new VideoCapture(i, VideoCaptureAPIs.DSHOW);
                if (!cap.IsOpened()) continue;
                using var mat = new Mat();
                if (cap.Read(mat) && !mat.Empty())
                    result.Add(i);
            }
            catch (Exception)
            {
                // index not usable
            }
        }
        return result;
    }
}
