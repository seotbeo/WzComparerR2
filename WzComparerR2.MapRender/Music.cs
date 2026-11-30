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
    public class Music : IDisposable
    {
        public Music(Wz_Sound sound, bool isSample = false)
        {
            try
            {
                this.soundData = sound.ExtractSound();
                if (isSample)
                {
                    this.hSample = Bass.SampleLoad(this.soundData, 0, this.soundData.Length, 128, BassFlags.Default);
                    if (this.hSample == 0)
                    {
                        throw new InvalidOperationException($"Unable to create sound sample: {Bass.LastError}.");
                    }
                }
                else
                {
                    this.pData = GCHandle.Alloc(this.soundData, GCHandleType.Pinned);
                    this.hStream = Bass.CreateStream(pData.AddrOfPinnedObject(), 0, this.soundData.Length, BassFlags.Default);
                    if (this.hStream == 0)
                    {
                        throw new InvalidOperationException($"Unable to create sound stream: {Bass.LastError}.");
                    }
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
        private int hSample;
        private readonly List<Handle> handles = new List<Handle>();
        private static readonly Dictionary<int, Handle> channelHandles = new Dictionary<int, Handle>();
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
                if (this.hStream != 0)
                {
                    Bass.ChannelSetAttribute(hStream, ChannelAttribute.Volume, muted ? 0f : vol * globalVol);
                }
                foreach (var handle in this.handles)
                {
                    handle.ApplyVolume(muted ? 0f : vol * globalVol);
                }
            }
        }

        public bool Play()
        {
            return !IsDisposed && Bass.ChannelPlay(hStream, false);
        }

        public Handle PlayEffect()
        {
            if (this.IsDisposed || this.hSample == 0)
            {
                return null;
            }

            for (int i = this.handles.Count - 1; i >= 0; i--)
            {
                if (!this.handles[i].IsActive)
                {
                    this.handles[i].Invalidate();
                    this.handles.RemoveAt(i);
                }
            }

            var channel = Bass.SampleGetChannel(this.hSample, true);
            if (channel == 0)
            {
                return null;
            }

            if (channelHandles.TryGetValue(channel, out var previous))
            {
                previous.Invalidate();
            }

            var handle = new Handle(channel);
            channelHandles[channel] = handle;
            handle.ApplyVolume(this.muted ? 0f : this.vol * globalVol);
            if (!Bass.ChannelPlay(channel, false))
            {
                handle.Dispose();
                return null;
            }
            this.handles.Add(handle);
            return handle;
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
            foreach (var handle in this.handles)
            {
                handle.Invalidate();
            }
            this.handles.Clear();
            if (this.hSample != 0)
            {
                Bass.SampleFree(this.hSample);
                this.hSample = 0;
            }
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

        public sealed class Handle : IDisposable
        {
            internal Handle(int channel)
            {
                this.Channel = channel;
            }

            internal int Channel { get; private set; }
            private bool muted;
            private float volume = 1f;

            public bool IsActive
            {
                get
                {
                    var state = this.Channel != 0 ? Bass.ChannelIsActive(this.Channel) : PlaybackState.Stopped;
                    if (state == PlaybackState.Playing || state == PlaybackState.Paused || state == PlaybackState.Stalled)
                    {
                        return true;
                    }
                    this.Dispose();
                    return false;
                }
            }

            public bool Muted
            {
                get { return this.muted; }
                set
                {
                    this.muted = value;
                    this.ApplyVolume(this.volume);
                }
            }

            internal void ApplyVolume(float volume)
            {
                this.volume = volume;
                if (this.IsActive)
                {
                    Bass.ChannelSetAttribute(this.Channel, ChannelAttribute.Volume, this.muted ? 0f : volume);
                }
            }

            internal void Invalidate()
            {
                if (channelHandles.TryGetValue(this.Channel, out var current) && ReferenceEquals(current, this))
                {
                    channelHandles.Remove(this.Channel);
                }
                this.Channel = 0;
            }

            public void Dispose()
            {
                if (this.Channel != 0)
                {
                    Bass.ChannelStop(this.Channel);
                }
                this.Invalidate();
            }
        }
    }
}
