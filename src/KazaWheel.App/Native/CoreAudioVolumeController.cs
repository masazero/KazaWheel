using System.Runtime.InteropServices;
using KazaWheel.Core;

namespace KazaWheel.App.Native;

internal readonly record struct AudioStatus(int VolumePercent, bool IsMuted);

/// <summary>
/// Adjusts and mutes the default Windows audio output endpoint directly via Windows Core Audio COM APIs.
/// Re-acquires the default endpoint per action so switching between speakers/headphones works seamlessly.
/// </summary>
internal sealed class CoreAudioVolumeController
{
    private const int ERender = 0;
    private const int EMultimedia = 1;
    private const int ClsCtxAll = 23;

    private static readonly Guid ClsidMMDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IidAudioEndpointVolume = new("5CDF2C82-841E-4546-9722-0CF74078229A");

    public AudioStatus? AdjustMasterVolume(float notches, float stepPercent, bool unmuteOnVolumeUp)
    {
        if (Math.Abs(notches) < 0.001f)
        {
            return null;
        }

        return WithEndpointVolume(endpointVolume =>
        {
            if (endpointVolume.GetMasterVolumeLevelScalar(out var currentVolume) != 0)
            {
                return (AudioStatus?)null;
            }

            endpointVolume.GetMute(out var isMuted);
            var (newVolume, shouldUnmute) = VolumeStepCalculator.ComputeNextVolume(
                currentVolume,
                isMuted,
                notches,
                stepPercent,
                unmuteOnVolumeUp);

            var eventContext = Guid.Empty;
            var resultingMuted = isMuted;
            if (shouldUnmute)
            {
                endpointVolume.SetMute(false, ref eventContext);
                resultingMuted = false;
            }

            endpointVolume.SetMasterVolumeLevelScalar(newVolume, ref eventContext);
            var percent = Math.Clamp((int)Math.Round(newVolume * 100f), 0, 100);
            return new AudioStatus(percent, resultingMuted);
        });
    }

    public AudioStatus? ToggleMute()
    {
        return WithEndpointVolume(endpointVolume =>
        {
            if (endpointVolume.GetMasterVolumeLevelScalar(out var currentVolume) != 0)
            {
                return (AudioStatus?)null;
            }

            if (endpointVolume.GetMute(out var isMuted) != 0)
            {
                return (AudioStatus?)null;
            }

            var newMuted = !isMuted;
            var eventContext = Guid.Empty;
            if (endpointVolume.SetMute(newMuted, ref eventContext) != 0)
            {
                return (AudioStatus?)null;
            }

            var percent = Math.Clamp((int)Math.Round(currentVolume * 100f), 0, 100);
            return new AudioStatus(percent, newMuted);
        });
    }

    private static T? WithEndpointVolume<T>(Func<IAudioEndpointVolume, T?> action) where T : struct
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        IAudioEndpointVolume? endpointVolume = null;

        try
        {
            var enumeratorType = Type.GetTypeFromCLSID(ClsidMMDeviceEnumerator);
            if (enumeratorType is null)
            {
                return null;
            }

            enumerator = (IMMDeviceEnumerator?)Activator.CreateInstance(enumeratorType);
            if (enumerator is null)
            {
                return null;
            }

            if (enumerator.GetDefaultAudioEndpoint(ERender, EMultimedia, out device) != 0 || device is null)
            {
                return null;
            }

            var iid = IidAudioEndpointVolume;
            if (device.Activate(ref iid, ClsCtxAll, 0, out var rawVolume) != 0 || rawVolume is not IAudioEndpointVolume volume)
            {
                return null;
            }

            endpointVolume = volume;
            return action(endpointVolume);
        }
        catch (COMException)
        {
            // Audio service restarting or no active audio device; ignore gracefully.
            return null;
        }
        finally
        {
            if (endpointVolume is not null)
            {
                Marshal.FinalReleaseComObject(endpointVolume);
            }

            if (device is not null)
            {
                Marshal.FinalReleaseComObject(device);
            }

            if (enumerator is not null)
            {
                Marshal.FinalReleaseComObject(enumerator);
            }
        }
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints(int dataFlow, int dwStateMask, out nint ppDevices);

        [PreserveSig]
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);

        [PreserveSig]
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);

        [PreserveSig]
        int RegisterEndpointNotificationCallback(nint pClient);

        [PreserveSig]
        int UnregisterEndpointNotificationCallback(nint pClient);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(ref Guid iid, int dwClsCtx, nint pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [ComImport]
    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig]
        int RegisterControlChangeNotify(nint pNotify);

        [PreserveSig]
        int UnregisterControlChangeNotify(nint pNotify);

        [PreserveSig]
        int GetChannelCount(out uint pnChannelCount);

        [PreserveSig]
        int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);

        [PreserveSig]
        int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);

        [PreserveSig]
        int GetMasterVolumeLevel(out float pfLevelDB);

        [PreserveSig]
        int GetMasterVolumeLevelScalar(out float pfLevel);

        [PreserveSig]
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);

        [PreserveSig]
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);

        [PreserveSig]
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);

        [PreserveSig]
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);

        [PreserveSig]
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);

        [PreserveSig]
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }
}
