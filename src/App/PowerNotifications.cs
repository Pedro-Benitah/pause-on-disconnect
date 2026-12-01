using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PauseOnDisconnect.App
{
    /// <summary>
    /// Hidden window that receives WM_POWERBROADCAST. RegisterSuspendResumeNotification makes Windows
    /// deliver suspend and resume to this window, including on Modern Standby (S0) machines where the
    /// classic broadcast is not reliable.
    /// </summary>
    internal sealed class PowerNotifications : NativeWindow, IDisposable
    {
        private const int WmPowerBroadcast = 0x0218;
        private const int PbtApmSuspend = 0x0004;
        private const int PbtApmResumeSuspend = 0x0007;
        private const int PbtApmResumeAutomatic = 0x0012;
        private const int DeviceNotifyWindowHandle = 0;

        private IntPtr registration;

        public PowerNotifications()
        {
            CreateHandle(new CreateParams { Caption = "PauseOnDisconnect.Power" });
            registration = RegisterSuspendResumeNotification(Handle, DeviceNotifyWindowHandle);
        }

        public event EventHandler Suspending;
        public event EventHandler Resumed;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmPowerBroadcast)
            {
                int kind = m.WParam.ToInt32();
                if (kind == PbtApmSuspend) Raise(Suspending);
                else if (kind == PbtApmResumeAutomatic || kind == PbtApmResumeSuspend) Raise(Resumed);
            }
            base.WndProc(ref m);
        }

        private void Raise(EventHandler handler)
        {
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public void Dispose()
        {
            if (registration != IntPtr.Zero)
            {
                UnregisterSuspendResumeNotification(registration);
                registration = IntPtr.Zero;
            }
            DestroyHandle();
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr RegisterSuspendResumeNotification(IntPtr recipient, int flags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterSuspendResumeNotification(IntPtr handle);
    }
}
