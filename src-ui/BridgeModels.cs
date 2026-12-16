using System;
using System.Collections.Generic;

namespace X11App
{
    public sealed class RpcRequest
    {
        public string id;
        public string action;
        public Dictionary<string, object> payload;
    }

    public sealed class RpcResponse
    {
        public string id;
        public bool ok;
        public string error;
        public object data;
    }

    public sealed class HostPushMessage
    {
        public string type;
        public object payload;
    }

    public sealed class WindowStateDto
    {
        public bool maximized;
        public int width;
        public int height;
        public double dpiScale;
    }

    public sealed class MacroDto
    {
        public string name;
        public string category;
        public string pack;
        public string note;
        public bool favorite;
        public string batch;
        public string source;
        public int sourceSlot;
        public bool edited;
        public string mode;
        public int repeat;
        public bool sideSwitchTakeover;
        public int switchDelayMs;
        public string[] lines;
    }

    public sealed class ProfileDto
    {
        public string name;
        public string application;
        public string[] bindings;
        public string[] shortcuts;
    }

    public sealed class EngineStateDto
    {
        public bool ready;
        public bool paused;
        public string pauseReason;
        public bool capturing;
        public bool recording;
        public string runningName;
        public bool releasePending;
        public bool rawReady;
        public string hotkeyText;
        public bool hotkeyRegistered;
        public int hotkeyError;
        public string activeProfileName;
        public string selectedProfileName;
        public bool matchApp;
        public bool traceEnabled;
        public string diskFolder;
        public string macroPackFolder;
    }

    public sealed class DeviceReadingDto
    {
        public bool busy;
        public bool connected;
        public string statusText;
        public string infoText;
        public string noteText;
        public string connectionKind; // None, Receiver, ReceiverOffline, Wired, Bluetooth, MultiCandidate
        public string firmware;
        public int? battery;
        public string batteryStatus;
        public string batteryReadAt;
        public int? previousBattery;
        public string previousBatteryAt;
        public int? batteryReplyLength, batteryRawByte8, batteryRawByte9;
        public DeviceInputDto input;
        public DeviceProbeDto probe;
        public BluetoothDetailsDto bluetooth;
        public int activeStage;
        public int stageCount;
        public int hertz;
        public int[] dpis;
        public bool canWrite;
        public bool canCheckOnboard;
        public SensorReportFields sensorFields;
        public bool hasPendingSnapshot;
        public bool hasRestoreSnapshot;
        public string recoveryState; // None, Original, Confirmed, Uncertain
        public string recoveryNote;
        public string lastWriteStatus;
        public string lastReadAt;
        public string lastConfigSource, lastConfigAt;
        public int candidateCount;
        public bool targetCaptureRunning;
        public string[] candidateDescriptions;
        public string onboardStatus;
        public string[] onboardSlots;
    }

    public sealed class DeviceInputDto
    {
        public string[] interfaces; // null if Windows couldn't enumerate
        public string recentKind;
        public string recentAt;
    }

    public sealed class DeviceProbeDto
    {
        public string result;
        public string transport;
        public string finishedAt;
        public long elapsedMs;
    }

    public sealed class BluetoothDetailsDto
    {
        public string state;
        public string gattStatus;
        public string batteryProbe, inputResumedAt;
        public string[] services = new string[0];
        public string firmware, software, hardware, model, manufacturer;
        public double? measuredCpi, measuredHz;
        public string cpiMeasuredAt, hzMeasuredAt;
        public BluetoothLinkDto link;
        public BluetoothPreferencesDto preferred;
        public BluetoothHidCollection[] hid;
        public string batteryCharacteristic;
        public string gattReadAt, connectedSince, disconnectedAt, reconnectedAt;
    }

    public sealed class BluetoothPreferencesDto
    {
        public double minMs, maxMs;
        public int latencyEvents, supervisionTimeoutMs;
    }

    public sealed class BluetoothLinkDto
    {
        public double intervalMs;
        public int latencyEvents, supervisionTimeoutMs;
        public string txPhy, rxPhy;
    }

    public sealed class DiagnosticsRuntimeDto
    {
        public string sourceRevision;
        public long uptimeSeconds;
    }

    public sealed class MotionStateDto
    {
        public bool active;
        public bool measuringRate;
        public string rateText;
        public string displacementText;
        public double? estimatedHz;
        public long reports;
        public long x;
        public long y;
        public long elapsedMs;
    }

    public sealed class DiagnosticLogDto
    {
        public long id;
        public string time;
        public string timestamp;
        public string level; // info, warn, error
        public string category;
        public string message;
    }

    public sealed class LegacyPreviewRowDto
    {
        public int rowIndex;
        public string file;
        public string name;
        public string problem;
        public bool isExtra;
        public int slot;
        public MacroDto macro;
    }

    public sealed class MacroPackPreviewDto
    {
        public string packName;
        public string token;
        public LegacyPreviewRowDto[] rows;
    }

    public sealed class SessionSnapshotDto
    {
        public string appVersion;
        public string buildChannel;
        public string recoveryNotice;
        public WindowStateDto window;
        public EngineStateDto engine;
        public DeviceReadingDto device;
        public MotionStateDto motion;
        public List<MacroDto> macros;
        public object[] macroFolders;
        public List<ImportBatch> importHistory;
        public int libraryRevision;
        public List<ProfileDto> profiles;
        public List<DiagnosticLogDto> diagnostics;
        public string uiDraftJson;
    }
}
