using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using PauseOnDisconnect.Core;

namespace PauseOnDisconnect.Platform
{
    public enum AudioEventKind
    {
        StateChanged,
        Removed,
        DefaultChanged,
        Resync,
        ReloadSettings,
        PauseNow,
        Suspending,
        Resumed,
        Stop
    }

    public sealed class AudioEvent
    {
        public AudioEvent(AudioEventKind kind)
        {
            Kind = kind;
            At = DateTime.Now;
        }

        public AudioEventKind Kind { get; private set; }
        public DateTime At { get; private set; }
        public string DeviceId { get; set; }
        public int State { get; set; }
        public EndpointRole Role { get; set; }
        public string Reason { get; set; }
    }

    /// <summary>
    /// Listens to Core Audio endpoint notifications. Callbacks arrive on audio-service threads and
    /// only enqueue; all decisions and COM calls happen on the single worker that drains the queue.
    /// </summary>
    public sealed class AudioWatcher : IDisposable
    {
        public const int DeviceStateActive = 1;
        private const int ERender = 0;
        private const int HResultNotFound = unchecked((int)0x80070490);

        private readonly BlockingCollection<AudioEvent> queue = new BlockingCollection<AudioEvent>();
        private IMMDeviceEnumerator enumerator;
        private NotificationClient client;

        public BlockingCollection<AudioEvent> Queue
        {
            get { return queue; }
        }

        /// <summary>Enqueues an event. Safe from any thread, also during shutdown (then it is dropped).</summary>
        public void Post(AudioEvent e)
        {
            try
            {
                queue.Add(e);
            }
            catch (InvalidOperationException)
            {
                // queue completed or disposed (ObjectDisposedException derives from this): exiting
            }
        }

        public bool IsConnected
        {
            get { return enumerator != null; }
        }

        /// <summary>Creates the enumerator and registers for notifications (again, if needed).</summary>
        public void Connect()
        {
            Disconnect();
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            client = new NotificationClient(this);
            Marshal.ThrowExceptionForHR(enumerator.RegisterEndpointNotificationCallback(client));
        }

        /// <summary>
        /// Reads the default render device for a role. Returns false with a null id when there is no
        /// output at all; throws when the audio service connection is broken, so the caller reconnects.
        /// </summary>
        public bool TryGetDefault(EndpointRole role, out string id)
        {
            id = null;
            IMMDevice device;
            int hr = enumerator.GetDefaultAudioEndpoint(ERender, (int)role, out device);
            if (hr == HResultNotFound) return false;
            Marshal.ThrowExceptionForHR(hr);
            try
            {
                Marshal.ThrowExceptionForHR(device.GetId(out id));
                return true;
            }
            finally
            {
                Marshal.ReleaseComObject(device);
            }
        }

        /// <summary>Device state (1 = active), or 0 when the device no longer exists.</summary>
        public int GetState(string id)
        {
            if (id == null || enumerator == null) return 0;
            IMMDevice device;
            if (enumerator.GetDevice(id, out device) != 0) return 0;
            try
            {
                int state;
                return device.GetState(out state) == 0 ? state : 0;
            }
            finally
            {
                Marshal.ReleaseComObject(device);
            }
        }

        public string FriendlyName(string id)
        {
            if (id == null || enumerator == null) return null;
            IMMDevice device = null;
            IPropertyStore store = null;
            try
            {
                if (enumerator.GetDevice(id, out device) != 0) return null;
                if (device.OpenPropertyStore(0, out store) != 0) return null;
                PropertyKey key = PropertyKeys.DeviceFriendlyName;
                PropVariant value;
                if (store.GetValue(ref key, out value) != 0) return null;
                try
                {
                    return value.vt == 31 ? Marshal.PtrToStringUni(value.pointer) : null; // VT_LPWSTR
                }
                finally
                {
                    NativeMethods.PropVariantClear(ref value);
                }
            }
            catch (COMException)
            {
                return null;
            }
            finally
            {
                if (store != null) Marshal.ReleaseComObject(store);
                if (device != null) Marshal.ReleaseComObject(device);
            }
        }

        public void Disconnect()
        {
            if (enumerator == null) return;
            try
            {
                if (client != null) enumerator.UnregisterEndpointNotificationCallback(client);
            }
            catch (COMException)
            {
                // the audio service is gone; the registration went with it
            }
            Marshal.ReleaseComObject(enumerator);
            enumerator = null;
            client = null;
        }

        public void Dispose()
        {
            Disconnect();
            queue.CompleteAdding();
        }

        private sealed class NotificationClient : IMMNotificationClient
        {
            private readonly AudioWatcher owner;

            public NotificationClient(AudioWatcher owner)
            {
                this.owner = owner;
            }

            public void OnDeviceStateChanged(string id, int newState)
            {
                owner.Post(new AudioEvent(AudioEventKind.StateChanged) { DeviceId = id, State = newState });
            }

            public void OnDeviceAdded(string id)
            {
            }

            public void OnDeviceRemoved(string id)
            {
                owner.Post(new AudioEvent(AudioEventKind.Removed) { DeviceId = id });
            }

            public void OnDefaultDeviceChanged(int flow, int role, string id)
            {
                if (flow != ERender) return;
                owner.Post(new AudioEvent(AudioEventKind.DefaultChanged) { DeviceId = id, Role = (EndpointRole)role });
            }

            public void OnPropertyValueChanged(string id, PropertyKey key)
            {
            }
        }
    }

    internal static class PropertyKeys
    {
        public static readonly PropertyKey DeviceFriendlyName = new PropertyKey
        {
            fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),
            pid = 14
        };
    }

    internal static class NativeMethods
    {
        [DllImport("ole32.dll")]
        public static extern int PropVariantClear(ref PropVariant value);
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PropertyKey
    {
        public Guid fmtid;
        public int pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PropVariant
    {
        public ushort vt;
        public ushort reserved1;
        public ushort reserved2;
        public ushort reserved3;
        public IntPtr pointer;
        public IntPtr pointer2;
    }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMMNotificationClient
    {
        void OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int newState);
        void OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        void OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        void OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string id);
        void OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PropertyKey key);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        int GetCount(out int count);
        int GetAt(int index, out PropertyKey key);
        int GetValue(ref PropertyKey key, out PropVariant value);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        int Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        int OpenPropertyStore(int access, out IPropertyStore store);
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        int GetState(out int state);
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int flow, int stateMask, out IntPtr devices);
        int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        int RegisterEndpointNotificationCallback(IMMNotificationClient client);
        int UnregisterEndpointNotificationCallback(IMMNotificationClient client);
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    internal class MMDeviceEnumeratorComObject
    {
    }
}
