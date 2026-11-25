using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WzComparerR2.WzLib;
using System.Runtime.InteropServices;
using ManagedBass;

namespace WzComparerR2.MapRender
{
    class Music : IDisposable
    {
        public Music(Wz_Sound sound)
        {
            try
            {
                this.soundData = sound.ExtractSound();
                this.pData = GCHandle.Alloc(this.soundData, GCHandleType.Pinned);
                this.hStream = Bass.CreateStream(pData.AddrOfPinnedObject(), 0, this.soundData.Length, BassFlags.Default);
                if (this.hStream == 0)
                {
                    throw new InvalidOperationException($"Unable to create sound stream: {Bass.LastError}.");
                }
                this.Volume = 1f;
                Music.GlobalVolumeChanged += this.OnGlobalVolumeChanged;
            }
            catch
            {
                this.Dispose();
                throw;
            }
        }

        private byte[] soundData;
        private GCHandle pData;
        private int hStream;
        private float vol = 1f;
        private bool muted;
        public bool IsDisposed { get; private set; }

        public bool IsLoop
        {
            get { return !IsDisposed && (Bass.ChannelFlags(hStream, 0, 0) & BassFlags.Loop) != 0; }
            set
            {
                if (!IsDisposed)
                {
                    Bass.ChannelFlags(hStream, value ? BassFlags.Loop : BassFlags.Default, BassFlags.Loop);
                }
            }
        }

        public PlayState State
        {
            get
            {
                if (IsDisposed)
                {
                    return PlayState.Stopped;
                }
                var active = Bass.ChannelIsActive(hStream);
                switch (active)
                {
                    case PlaybackState.Stopped: return PlayState.Stopped;
                    case PlaybackState.Playing: return PlayState.Playing;
                    case PlaybackState.Paused: return PlayState.Paused;
                    case PlaybackState.Stalled: return PlayState.Stalled;
                    default: return PlayState.Unknown;
                }
            }
        }

        public float Volume
        {
            get { return vol; }
            set
            {
                vol = value;
                ApplyVolume();
            }
        }

        public bool Muted
        {
            get { return muted; }
            set
            {
                if (muted != value)
                {
                    muted = value;
                    ApplyVolume();
                }
            }
        }

        private void ApplyVolume()
        {
            if (!IsDisposed)
            {
                Bass.ChannelSetAttribute(hStream, ChannelAttribute.Volume, muted ? 0f : vol * globalVol);
            }
        }

        public bool Play()
        {
            return !IsDisposed && Bass.ChannelPlay(hStream, false);
        }

        public void Pause()
        {
            if (!IsDisposed)
            {
                Bass.ChannelPause(hStream);
            }
        }

        public void Stop()
        {
            if (!IsDisposed)
            {
                Bass.ChannelStop(hStream);
            }
        }

        public void Dispose()
        {
            if (IsDisposed)
            {
                return;
            }
            IsDisposed = true;

            Music.GlobalVolumeChanged -= this.OnGlobalVolumeChanged;
            if (hStream != 0)
            {
                Bass.StreamFree(hStream);
                hStream = 0;
            }
            if (pData.IsAllocated)
            {
                pData.Free();
            }
            soundData = null;
        }

        public enum PlayState
        {
            Stopped = 0,
            Playing = 1,
            Paused = 2,
            Stalled = 3,

            Unknown = -1,
        }

        private void OnGlobalVolumeChanged(object sender, EventArgs e)
        {
            ApplyVolume();
        }

        #region Global Volume
        private static float globalVol = 1f;
        private static event EventHandler GlobalVolumeChanged;
        public static float GlobalVolume
        {
            get { return globalVol; }
            set
            {
                globalVol = value;
                GlobalVolumeChanged?.Invoke(null, EventArgs.Empty);
            }
        }
        #endregion
    }
}
