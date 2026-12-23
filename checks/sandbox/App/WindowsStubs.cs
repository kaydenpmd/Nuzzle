// Stand-ins for the Windows (WinRT) and WinUI types the app's C# uses, with
// the members it uses and nothing else. They exist so that the app's C# can be
// type-checked on a machine that has neither Windows nor NuGet.
//
// Written from memory of the real APIs (Windows.Devices.Bluetooth and the
// Windows App SDK), with Microsoft's documentation not to hand. The real build
// on Windows checks the app's code and not this file, so checks/stubcheck
// compares this file with the real assemblies. Run it on Windows after adding
// anything here. Its first run, on Nov 29, 2026, against Windows App SDK
// 2.6.5, found TitleBarTheme's values one out.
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

    public interface IAsyncAction { }

    public struct Rect
    {
        public Rect(double x, double y, double width, double height) => throw new NotImplementedException();

        public double X => throw new NotImplementedException();
        public double Y => throw new NotImplementedException();
        public double Width => throw new NotImplementedException();
        public double Height => throw new NotImplementedException();
    }
}

namespace Windows.UI
{
    public struct Color
    {
        public static Color FromArgb(byte a, byte r, byte g, byte b) => throw new NotImplementedException();
    }
}

namespace System
{
    /// <summary>In the real projection these make an IAsyncOperation awaitable and turn it into a Task.</summary>
    public static class WindowsRuntimeSystemExtensions
    {
        public static System.Runtime.CompilerServices.TaskAwaiter<TResult> GetAwaiter<TResult>(this IAsyncOperation<TResult> source) => throw new NotImplementedException();

        public static System.Runtime.CompilerServices.TaskAwaiter GetAwaiter(this IAsyncAction source) => throw new NotImplementedException();

        public static System.Threading.Tasks.Task<TResult> AsTask<TResult>(this IAsyncOperation<TResult> source) => throw new NotImplementedException();
    }
}

namespace Windows.Storage.Streams
{
    public interface IBuffer
    {
        uint Length { get; }
    }

    public interface IInputStream { }

    public interface IRandomAccessStream : IInputStream { }

    public sealed class InMemoryRandomAccessStream : IRandomAccessStream, IDisposable
    {
        public void Dispose() => throw new NotImplementedException();
    }
}

namespace System.IO
{
    using global::Windows.Storage.Streams;

    public static class WindowsRuntimeStreamExtensions
    {
        public static Stream AsStreamForRead(this IInputStream windowsRuntimeStream) => throw new NotImplementedException();
    }
}

namespace System.Runtime.InteropServices.WindowsRuntime
{
    using global::Windows.Storage.Streams;

    public static class WindowsRuntimeBufferExtensions
    {
        public static byte[] ToArray(this IBuffer source) => throw new NotImplementedException();
    }
}

namespace Windows.Graphics.Imaging
{
    using Windows.Storage.Streams;

    public enum BitmapPixelFormat
    {
        Bgra8 = 87,
    }

    public enum BitmapAlphaMode
    {
        Premultiplied = 0,
    }

    public sealed class BitmapEncoder
    {
        private BitmapEncoder() { }

        public static Guid PngEncoderId => throw new NotImplementedException();

        public static IAsyncOperation<BitmapEncoder> CreateAsync(Guid encoderId, IRandomAccessStream stream) => throw new NotImplementedException();

        public void SetPixelData(BitmapPixelFormat pixelFormat, BitmapAlphaMode alphaMode, uint width, uint height, double dpiX, double dpiY, byte[] pixels) => throw new NotImplementedException();

        public IAsyncAction FlushAsync() => throw new NotImplementedException();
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

        public SizeInt32(int width, int height)
        {
            Width = width;
            Height = height;
        }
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

    public enum DispatcherQueuePriority
    {
        Low = -10,
    }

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

        public bool TryEnqueue(DispatcherQueuePriority priority, DispatcherQueueHandler callback) => throw new NotImplementedException();

        public DispatcherQueueTimer CreateTimer() => throw new NotImplementedException();
    }
}

namespace Microsoft.UI.Windowing
{
    using Windows.Graphics;

    public enum TitleBarTheme
    {
        Light = 2,
        Dark = 3,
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

    public enum OverlappedPresenterState
    {
        Maximized,
        Minimized,
        Restored,
    }

    public sealed class OverlappedPresenter : AppWindowPresenter
    {
        private OverlappedPresenter() { }

        public int? PreferredMinimumWidth { get; set; }

        public int? PreferredMinimumHeight { get; set; }

        public OverlappedPresenterState State => throw new NotImplementedException();

        public void Restore() => throw new NotImplementedException();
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

        public void ResizeClient(SizeInt32 size) => throw new NotImplementedException();

        public void Show() => throw new NotImplementedException();

        public void Show(bool activateWindow) => throw new NotImplementedException();
    }
}

namespace Microsoft.UI.Xaml.Media
{
    public class SystemBackdrop
    {
        protected SystemBackdrop() { }
    }

    public sealed class MicaBackdrop : SystemBackdrop { }

    public class Brush : Microsoft.UI.Xaml.DependencyObject
    {
        private protected Brush() { }
    }

    public sealed class SolidColorBrush : Brush
    {
        public SolidColorBrush(Windows.UI.Color color) => throw new NotImplementedException();
    }

    public class GeneralTransform : Microsoft.UI.Xaml.DependencyObject
    {
        private protected GeneralTransform() { }

        public Rect TransformBounds(Rect rect) => throw new NotImplementedException();
    }

    public sealed class VisualTreeHelper
    {
        private VisualTreeHelper() { }

        public static int GetChildrenCount(Microsoft.UI.Xaml.DependencyObject reference) => throw new NotImplementedException();

        public static Microsoft.UI.Xaml.DependencyObject GetChild(Microsoft.UI.Xaml.DependencyObject reference, int childIndex) => throw new NotImplementedException();

        public static Microsoft.UI.Xaml.DependencyObject GetParent(Microsoft.UI.Xaml.DependencyObject reference) => throw new NotImplementedException();
    }
}

namespace Microsoft.UI.Xaml.Media.Imaging
{
    using Windows.Storage.Streams;

    public sealed class RenderTargetBitmap
    {
        public int PixelWidth => throw new NotImplementedException();

        public int PixelHeight => throw new NotImplementedException();

        public IAsyncAction RenderAsync(Microsoft.UI.Xaml.UIElement element, int scaledWidth, int scaledHeight) => throw new NotImplementedException();

        public IAsyncOperation<IBuffer> GetPixelsAsync() => throw new NotImplementedException();
    }
}

namespace Microsoft.UI.Xaml.Automation.Peers
{
    public enum AutomationLiveSetting
    {
        Off = 0,
        Assertive = 2,
    }

    public enum AutomationNotificationKind
    {
        Other = 4,
    }

    public enum AutomationNotificationProcessing
    {
        ImportantAll = 0,
        CurrentThenMostRecent = 4,
    }

    public class AutomationPeer : Microsoft.UI.Xaml.DependencyObject
    {
        private protected AutomationPeer() { }

        public string GetName() => throw new NotImplementedException();

        public void RaiseNotificationEvent(AutomationNotificationKind notificationKind, AutomationNotificationProcessing notificationProcessing, string displayString, string activityId) => throw new NotImplementedException();
    }

    public class FrameworkElementAutomationPeer : AutomationPeer
    {
        private protected FrameworkElementAutomationPeer() { }

        public static AutomationPeer CreatePeerForElement(Microsoft.UI.Xaml.UIElement element) => throw new NotImplementedException();
    }
}

namespace Microsoft.UI.Xaml.Input
{
    public sealed class FocusManager
    {
        private FocusManager() { }

        public static object GetFocusedElement(Microsoft.UI.Xaml.XamlRoot xamlRoot) => throw new NotImplementedException();

        public static Microsoft.UI.Xaml.DependencyObject FindFirstFocusableElement(Microsoft.UI.Xaml.DependencyObject searchScope) => throw new NotImplementedException();
    }

    public class KeyboardAccelerator : Microsoft.UI.Xaml.DependencyObject
    {
        private protected KeyboardAccelerator() { }
    }

    public sealed class KeyboardAcceleratorInvokedEventArgs
    {
        private KeyboardAcceleratorInvokedEventArgs() { }

        public bool Handled { get; set; }
    }
}

namespace Microsoft.UI.Xaml
{
    using Microsoft.UI.Dispatching;

    public class DependencyObject
    {
        private protected DependencyObject() { }

        public DispatcherQueue DispatcherQueue => throw new NotImplementedException();

        public object GetValue(DependencyProperty dp) => throw new NotImplementedException();

        public void SetValue(DependencyProperty dp, object value) => throw new NotImplementedException();

        public long RegisterPropertyChangedCallback(DependencyProperty dp, DependencyPropertyChangedCallback callback) => throw new NotImplementedException();
    }

    public sealed class DependencyProperty
    {
        private DependencyProperty() { }

        public static DependencyProperty RegisterAttached(string name, Type propertyType, Type ownerType, PropertyMetadata defaultMetadata) => throw new NotImplementedException();
    }

    public class PropertyMetadata
    {
        public PropertyMetadata(object defaultValue, PropertyChangedCallback propertyChangedCallback) => throw new NotImplementedException();
    }

    public sealed class DependencyPropertyChangedEventArgs
    {
        private DependencyPropertyChangedEventArgs() { }
    }

    public delegate void PropertyChangedCallback(DependencyObject d, DependencyPropertyChangedEventArgs e);

    public delegate void DependencyPropertyChangedCallback(DependencyObject sender, DependencyProperty dp);

    public delegate void RoutedEventHandler(object sender, RoutedEventArgs e);

    public enum Visibility
    {
        Visible = 0,
        Collapsed = 1,
    }

    public enum VerticalAlignment
    {
        Top = 0,
    }

    public enum FocusState
    {
        Programmatic = 3,
    }

    public enum ApplicationTheme
    {
        Light = 0,
        Dark = 1,
    }

    public enum ElementTheme
    {
        Dark = 2,
    }

    public sealed class XamlRoot
    {
        private XamlRoot() { }

        public bool IsHostVisible => throw new NotImplementedException();

        public double RasterizationScale => throw new NotImplementedException();
    }

    public class UIElement : DependencyObject
    {
        private protected UIElement() { }

        public Visibility Visibility { get; set; }

        public double Opacity => throw new NotImplementedException();

        public double RasterizationScale { get; set; }

        public XamlRoot XamlRoot => throw new NotImplementedException();

        public void UpdateLayout() => throw new NotImplementedException();

        public Microsoft.UI.Xaml.Media.GeneralTransform TransformToVisual(UIElement visual) => throw new NotImplementedException();

        public bool Focus(FocusState value) => throw new NotImplementedException();
    }

    public class FrameworkElement : UIElement
    {
        private protected FrameworkElement() { }

        public double ActualWidth => throw new NotImplementedException();

        public double ActualHeight => throw new NotImplementedException();

        public double Width { get; set; }

        public VerticalAlignment VerticalAlignment { get; set; }

        public object DataContext { get; set; }

        public ResourceDictionary Resources => throw new NotImplementedException();

        public ElementTheme ActualTheme => throw new NotImplementedException();

        public event TypedEventHandler<FrameworkElement, object> ActualThemeChanged;

        public event RoutedEventHandler Loaded;

        public event RoutedEventHandler Unloaded;

        protected virtual void OnApplyTemplate() => throw new NotImplementedException();
    }

    public class ResourceDictionary : DependencyObject
    {
        private protected ResourceDictionary() { }

        public bool TryGetValue(object key, out object value) => throw new NotImplementedException();

        public object this[object key] => throw new NotImplementedException();
    }

    public class DataTemplate : DependencyObject
    {
        private protected DataTemplate() { }

        public DependencyObject LoadContent() => throw new NotImplementedException();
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
        public static Application Current => throw new NotImplementedException();

        public ResourceDictionary Resources => throw new NotImplementedException();

        public ApplicationTheme RequestedTheme { get; set; }

        public event UnhandledExceptionEventHandler UnhandledException;

        protected virtual void OnLaunched(LaunchActivatedEventArgs args) { }

        public void Exit() => throw new NotImplementedException();
    }

    public sealed class WindowEventArgs
    {
        private WindowEventArgs() { }
    }

    public class Window
    {
        public event TypedEventHandler<object, WindowEventArgs> Closed;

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
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Media;

    public enum ScrollBarVisibility
    {
        Hidden = 2,
    }

    public class Control : FrameworkElement
    {
        private protected Control() { }

        protected DependencyObject GetTemplateChild(string childName) => throw new NotImplementedException();
    }

    public class UserControl : Control { }

    public class ContentControl : Control
    {
        public object Content { get; set; }
    }

    public sealed class ScrollViewer : ContentControl
    {
        public ScrollBarVisibility VerticalScrollBarVisibility { get; set; }

        public double VerticalOffset => throw new NotImplementedException();

        public double ViewportHeight => throw new NotImplementedException();

        public double ExtentHeight => throw new NotImplementedException();

        public double ScrollableHeight => throw new NotImplementedException();

        public bool ChangeView(double? horizontalOffset, double? verticalOffset, float? zoomFactor, bool disableAnimation) => throw new NotImplementedException();
    }

    public sealed class Border : FrameworkElement
    {
        public Brush Background { get; set; }

        public UIElement Child { get; set; }
    }

    public class Panel : FrameworkElement
    {
        private protected Panel() { }

        public UIElementCollection Children => throw new NotImplementedException();
    }

    public sealed class UIElementCollection
    {
        private UIElementCollection() { }

        public int Count => throw new NotImplementedException();

        public UIElement this[int index] => throw new NotImplementedException();

        public void Insert(int index, UIElement item) => throw new NotImplementedException();

        public void RemoveAt(int index) => throw new NotImplementedException();
    }

    public sealed class StackPanel : Panel
    {
        private StackPanel() { }
    }

    public sealed class Button : Control
    {
        private Button() { }
    }

    public sealed class TextBlock : FrameworkElement
    {
        private TextBlock() { }

        public static DependencyProperty TextProperty => throw new NotImplementedException();

        public string Text => throw new NotImplementedException();

        public bool IsTextSelectionEnabled { get; set; }
    }

    public sealed class TextBox : Control
    {
        private TextBox() { }

        public string Text { get; set; }
    }

    public enum InfoBarSeverity
    {
        Error = 3,
    }

    public class InfoBar : Control
    {
        public static DependencyProperty MessageProperty => throw new NotImplementedException();

        public string Message { get; set; }

        public InfoBarSeverity Severity { get; set; }

        public bool IsClosable { get; set; }

        public bool IsOpen { get; set; }
    }
}

namespace CommunityToolkit.WinUI.Controls
{
    public sealed class SettingsExpander : Microsoft.UI.Xaml.Controls.Control
    {
        private SettingsExpander() { }
    }
}
