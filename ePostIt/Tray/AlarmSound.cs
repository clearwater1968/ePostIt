using System.Media;
using System.Runtime.InteropServices;

namespace ePostIt.Tray;

/// <summary>The sound played when alarms go off: the Windows notification sound, once.</summary>
internal static class AlarmSound
{
    private const uint SND_ASYNC = 0x0001, SND_NODEFAULT = 0x0002, SND_ALIAS = 0x00010000;

    public static void Play()
    {
        // "Notification.Default" is the sound set for notifications in the Sound control panel.
        if (!PlaySound("Notification.Default", IntPtr.Zero, SND_ALIAS | SND_ASYNC | SND_NODEFAULT))
        {
            SystemSounds.Asterisk.Play();
        }
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(string sound, IntPtr module, uint flags);
}
