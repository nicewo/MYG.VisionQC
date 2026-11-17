model: haiku
max_turns: 25
# T10 IO devices
SPEC: S1 steps 1,7,8 and S3 Uart/Plc. Files: `src/MYG.VisionQC.Core/Io/{IOutputDevice.cs,Outputs.cs}`, `src/MYG.VisionQC.Io/{UartDevice.cs,S7Device.cs,NullDevice.cs,IoManager.cs}`, `tests/MYG.VisionQC.Tests/IoTests.cs`.
- `Outputs` record (Lamp,Piston,Stamp,Aux bools). `IOutputDevice { string Name; bool IsConnected; Task<bool> ConnectAsync(); Task WriteAsync(Outputs o); event EventHandler? StartPressed, ResetPressed; }`.
- Uart: byte mapping via bit indexes; DataReceived '1'→Start '2'→Reset. Pure static `UartDevice.ToByte(Outputs, UartSettings)` for tests.
- S7 (Sharp7 S7Client): write DB OutByte bits; poll InByte every 100 ms, raise events on rising edge.
- IoManager: aggregates enabled devices, WriteAsync to all, merges events, reconnect loop every 2 s, `StatusText` (Loc key) for UI.
- Tests: ToByte mapping; rising-edge detector helper.
