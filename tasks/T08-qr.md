model: haiku
max_turns: 20
# T08 QR measurement
SPEC: S4 row Qr. Files: `src/MYG.VisionQC.Core/Measurements/QrMeasurement.cs`, `tests/MYG.VisionQC.Tests/QrTests.cs`.
ZXing.Net: binarise GrayImage by Threshold → `RGBLuminanceSource` (or LuminanceSource subclass over byte[]) → `MultiFormatReader` with formats QR_CODE, DATA_MATRIX, CODE_128, TryHarder. Text = decoded text or "okunamadı". Test: generate QR with ZXing `BarcodeWriterPixelData` for "ABC-123", convert to GrayImage, expect Pass with Expected="123", fail with Expected="999".
