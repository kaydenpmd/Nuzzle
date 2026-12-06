// Stand-ins for the Windows (WinRT) and WinUI types the app's C# uses, with
// the members it uses and nothing else. They exist so that the app's C# can be
// type-checked on a machine that has neither Windows nor NuGet.
//
// Written from memory of the real APIs (Windows.Devices.Bluetooth and the
// Windows App SDK), with Microsoft's documentation not to hand. The real build
// on Windows checks the app's code and not this file, so checks/stubcheck
// compares this file with the real assemblies. Run it on Windows after adding
// anything here. Its first run, on 29 Nov 2026 against Windows App SDK 2.6.5,
// found TitleBarTheme's values one out.
//
// A type that can't be made with `new` on Windows has a constructor here that
// isn't public, so the sandbox refuses what Windows would.
//
// Nothing here does anything: every body throws.

#nullable disable
#pragma warning disable CS0067 // an event that is never raised

using Windows.Foundation;

// The app runs on Windows only, which its real project says by what it
// targets. This says it for the sandbox's build, so the app can call .NET's
// own Windows-only methods (LogFile does) without a warning here.
[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows")]

namespace Windows.Foundation
{
    public delegate void TypedEventHandler<TSender, TResult>(TSender sender, TResult args);

    public interface IAsyncOperation<TResult> { }
}

namespace System
{
    /// <summary>In the real projection these make an IAsyncOperation awaitable and turn it into a Task.</summary>
    public static class WindowsRuntimeSystemExtensions
    {
        public static System.Runtime.CompilerServices.TaskAwaiter<TResult> GetAwaiter<TResult>(this IAsyncOperation<TResult> source) => throw new NotImplementedException();

        public static System.Threading.Tasks.Task<TResult> AsTask<TResult>(this IAsyncOperation<TResult> source) => throw new NotImplementedException();
    }
}

namespace Windows.Storage.Streams
{
    public interface IBuffer
    {
        uint Length { get; }
    }
}

namespace Windows.Security.Cryptography
{
    using Windows.Storage.Streams;

    public static class CryptographicBuffer
    {
        public static void CopyToByteArray(IBuffer buffer, out byte[] value) => throw new NotImplementedException();

        public static IBuffer CreateFromByteArray(byte[] value) => throw new NotImplementedException();
    }
}

namespace Windows.Graphics
{
    public struct SizeInt32
    {
        public int Width;
        public int Height;
    }

    public struct RectInt32
    {
        public int X;
        public int Y;
        public int Width;
        public int Height;

        public RectInt32(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }
    }
}

namespace Windows.ApplicationModel.DataTransfer
{
    public sealed class DataPackage
    {
        public void SetText(string value) => throw new NotImplementedException();
    }

    public sealed class ClipboardContentOptions
    {
        public bool IsAllowedInHistory { get; set; }
        public bool IsRoamable { get; set; }
    }

    public static class Clipboard
    {
        public static bool SetContentWithOptions(DataPackage content, ClipboardContentOptions options) => throw new NotImplementedException();
        public static void Flush() => throw new NotImplementedException();
    }
}

namespace Windows.Devices.Radios
{
    public enum RadioState
    {
        Unknown,
        On,
        Off,
        Disabled,
    }

    public sealed class Radio
    {
        private Radio() { }

        public RadioState State => throw new NotImplementedException();
    }
}

namespace Windows.Devices.Bluetooth
{
    using Windows.Devices.Bluetooth.GenericAttributeProfile;
    using Windows.Devices.Radios;

    public enum BluetoothError
    {
        Success,
        RadioNotAvailable,
        ResourceInUse,
        DeviceNotConnected,
        OtherError,
        DisabledByPolicy,
        NotSupported,
        DisabledByUser,
        ConsentRequired,
        TransportNotSupported,
    }

    public enum BluetoothConnectionStatus
    {
        Disconnected,
        Connected,
    }

    public enum BluetoothCacheMode
    {
        Cached,
        Uncached,
    }

    public sealed class BluetoothDeviceId
    {
        private BluetoothDeviceId() { }
    }

    public sealed class BluetoothAdapter
    {
        private BluetoothAdapter() { }

        public static IAsyncOperation<BluetoothAdapter> GetDefaultAsync() => throw new NotImplementedException();

        public bool IsCentralRoleSupported => throw new NotImplementedException();

        public IAsyncOperation<Radio> GetRadioAsync() => throw new NotImplementedException();
    }

    public sealed class BluetoothLEDevice : IDisposable
    {
        private BluetoothLEDevice() { }

        public static IAsyncOperation<BluetoothLEDevice> FromBluetoothAddressAsync(ulong bluetoothAddress) => throw new NotImplementedException();

        public BluetoothConnectionStatus ConnectionStatus => throw new NotImplementedException();

        public BluetoothDeviceId BluetoothDeviceId => throw new NotImplementedException();

        public event TypedEventHandler<BluetoothLEDevice, object> ConnectionStatusChanged;

        public IAsyncOperation<GattDeviceServicesResult> GetGattServicesAsync(BluetoothCacheMode cacheMode) => throw new NotImplementedException();

        public void Dispose() { }
    }
}

namespace Windows.Devices.Bluetooth.Advertisement
{
    public enum BluetoothLEScanningMode
    {
        Passive,
        Active,
        None,
    }

    public sealed class BluetoothLEAdvertisement
    {
        public string LocalName { get; set; }
    }

    public sealed class BluetoothLEAdvertisementReceivedEventArgs
    {
        private BluetoothLEAdvertisementReceivedEventArgs() { }

        public ulong BluetoothAddress => throw new NotImplementedException();

        public BluetoothLEAdvertisement Advertisement => throw new NotImplementedException();
    }

    public sealed class BluetoothLEAdvertisementWatcherStoppedEventArgs
    {
        private BluetoothLEAdvertisementWatcherStoppedEventArgs() { }

        public BluetoothError Error => throw new NotImplementedException();
    }

    public sealed class BluetoothLEAdvertisementWatcher
    {
        public BluetoothLEScanningMode ScanningMode { get; set; }

        public event TypedEventHandler<BluetoothLEAdvertisementWatcher, BluetoothLEAdvertisementReceivedEventArgs> Received;

        public event TypedEventHandler<BluetoothLEAdvertisementWatcher, BluetoothLEAdvertisementWatcherStoppedEventArgs> Stopped;

        public void Start() => throw new NotImplementedException();

        public void Stop() => throw new NotImplementedException();
    }
}

namespace Windows.Devices.Bluetooth.GenericAttributeProfile
{
    using Windows.Storage.Streams;

    public enum GattCommunicationStatus
    {
        Success,
        Unreachable,
        ProtocolError,
        AccessDenied,
    }

    [Flags]
    public enum GattCharacteristicProperties : uint
    {
        None = 0,
        Broadcast = 1,
        Read = 2,
        WriteWithoutResponse = 4,
        Write = 8,
        Notify = 16,
        Indicate = 32,
        AuthenticatedSignedWrites = 64,
        ExtendedProperties = 128,
        ReliableWrites = 256,
        WritableAuxiliaries = 512,
    }

    public enum GattWriteOption
    {
        WriteWithResponse,
        WriteWithoutResponse,
    }

    public enum GattClientCharacteristicConfigurationDescriptorValue
    {
        None,
        Notify,
        Indicate,
    }

    public sealed class GattSession : IDisposable
    {
        private GattSession() { }

        public static IAsyncOperation<GattSession> FromDeviceIdAsync(BluetoothDeviceId deviceId) => throw new NotImplementedException();

        public bool CanMaintainConnection => throw new NotImplementedException();

        public bool MaintainConnection { get; set; }

        public void Dispose() { }
    }

    public sealed class GattDeviceServicesResult
    {
        private GattDeviceServicesResult() { }

        public GattCommunicationStatus Status => throw new NotImplementedException();

        public byte? ProtocolError => throw new NotImplementedException();

        public IReadOnlyList<GattDeviceService> Services => throw new NotImplementedException();
    }

    public sealed class GattDeviceService : IDisposable
    {
        private GattDeviceService() { }

        public Guid Uuid => throw new NotImplementedException();

        public IAsyncOperation<GattCharacteristicsResult> GetCharacteristicsAsync(BluetoothCacheMode cacheMode) => throw new NotImplementedException();

        public void Dispose() { }
    }

    public sealed class GattCharacteristicsResult
    {
        private GattCharacteristicsResult() { }

        public GattCommunicationStatus Status => throw new NotImplementedException();

        public byte? ProtocolError => throw new NotImplementedException();

        public IReadOnlyList<GattCharacteristic> Characteristics => throw new NotImplementedException();
    }

    public sealed class GattValueChangedEventArgs
    {
        private GattValueChangedEventArgs() { }

        public IBuffer CharacteristicValue => throw new NotImplementedException();
    }

    public sealed class GattWriteResult
    {
        private GattWriteResult() { }

        public GattCommunicationStatus Status => throw new NotImplementedException();

        public byte? ProtocolError => throw new NotImplementedException();
    }

    public sealed class GattCharacteristic
    {
        private GattCharacteristic() { }

        public Guid Uuid => throw new NotImplementedException();

        public GattCharacteristicProperties CharacteristicProperties => throw new NotImplementedException();

        public event TypedEventHandler<GattCharacteristic, GattValueChangedEventArgs> ValueChanged;

        public IAsyncOperation<GattCommunicationStatus> WriteClientCharacteristicConfigurationDescriptorAsync(
            GattClientCharacteristicConfigurationDescriptorValue clientCharacteristicConfigurationDescriptorValue) => throw new NotImplementedException();

        public IAsyncOperation<GattWriteResult> WriteValueWithResultAsync(IBuffer value, GattWriteOption writeOption) => throw new NotImplementedException();
    }
}

namespace WinRT.Interop
{
    public static class WindowNative
    {
        public static nint GetWindowHandle(object target) => throw new NotImplementedException();
    }
}

namespace Microsoft.UI
{
    public struct WindowId { }
}

namespace Microsoft.UI.Dispatching
{
    public delegate void DispatcherQueueHandler();

    public sealed class DispatcherQueueTimer
    {
        private DispatcherQueueTimer() { }

        public TimeSpan Interval { get; set; }

        public event TypedEventHandler<DispatcherQueueTimer, object> Tick;

        public void Start() => throw new NotImplementedException();

        public void Stop() => throw new NotImplementedException();
    }

    public sealed class DispatcherQueue
    {
        private DispatcherQueue() { }

        public static DispatcherQueue GetForCurrentThread() => throw new NotImplementedException();

        public bool TryEnqueue(DispatcherQueueHandler callback) => throw new NotImplementedException();

        public DispatcherQueueTimer CreateTimer() => throw new NotImplementedException();
    }
}

namespace Microsoft.UI.Windowing
{
    using Windows.Graphics;

    public enum TitleBarTheme
    {
        Legacy,
        UseDefaultAppMode,
        Light,
        Dark,
    }

    public enum DisplayAreaFallback
    {
        None,
        Primary,
        Nearest,
    }

    public sealed class AppWindowTitleBar
    {
        private AppWindowTitleBar() { }

        public TitleBarTheme PreferredTheme { get; set; }
    }

    public sealed class AppWindowClosingEventArgs
    {
        private AppWindowClosingEventArgs() { }

        public bool Cancel { get; set; }
    }

    public sealed class DisplayArea
    {
        private DisplayArea() { }

        public static DisplayArea GetFromWindowId(Microsoft.UI.WindowId windowId, DisplayAreaFallback displayAreaFallback) => throw new NotImplementedException();

        public RectInt32 WorkArea => throw new NotImplementedException();
    }

    public class AppWindowPresenter
    {
        private protected AppWindowPresenter() { }
    }

    public sealed class OverlappedPresenter : AppWindowPresenter
    {
        private OverlappedPresenter() { }

        public int? PreferredMinimumWidth { get; set; }

        public int? PreferredMinimumHeight { get; set; }
    }

    public sealed class AppWindow
    {
        private AppWindow() { }

        public Microsoft.UI.WindowId Id => throw new NotImplementedException();

        public SizeInt32 Size => throw new NotImplementedException();

        public SizeInt32 ClientSize => throw new NotImplementedException();

        public AppWindowTitleBar TitleBar => throw new NotImplementedException();

        public AppWindowPresenter Presenter => throw new NotImplementedException();

        public event TypedEventHandler<AppWindow, AppWindowClosingEventArgs> Closing;

        public void MoveAndResize(RectInt32 rect) => throw new NotImplementedException();
    }
}

namespace Microsoft.UI.Xaml.Media
{
    public class SystemBackdrop
    {
        protected SystemBackdrop() { }
    }

    public sealed class MicaBackdrop : SystemBackdrop { }
}

namespace Microsoft.UI.Xaml
{
    public class UIElement
    {
        private protected UIElement() { }
    }

    public class RoutedEventArgs { }

    public sealed class LaunchActivatedEventArgs
    {
        private LaunchActivatedEventArgs() { }
    }

    public sealed class UnhandledExceptionEventArgs
    {
        private UnhandledExceptionEventArgs() { }

        public Exception Exception => throw new NotImplementedException();

        public string Message => throw new NotImplementedException();

        public bool Handled { get; set; }
    }

    public delegate void UnhandledExceptionEventHandler(object sender, UnhandledExceptionEventArgs e);

    public class Application
    {
        public event UnhandledExceptionEventHandler UnhandledException;

        protected virtual void OnLaunched(LaunchActivatedEventArgs args) { }

        public void Exit() => throw new NotImplementedException();
    }

    public class Window
    {
        public string Title { get; set; }

        public UIElement Content { get; set; }

        public Microsoft.UI.Xaml.Media.SystemBackdrop SystemBackdrop { get; set; }

        public Microsoft.UI.Windowing.AppWindow AppWindow => throw new NotImplementedException();

        public void Activate() => throw new NotImplementedException();

        public void Close() => throw new NotImplementedException();
    }
}

namespace Microsoft.UI.Xaml.Controls
{
    public class UserControl : Microsoft.UI.Xaml.UIElement { }
}
