using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using WzComparerR2.WzLib;
using WzComparerR2.PluginBase;
using WzComparerR2.Common;
using WzComparerR2.MapRender.Patches2;
using WzComparerR2.MapRender.UI;
using Microsoft.Xna.Framework;
using IE = System.Collections.IEnumerator;
using WzComparerR2.Rendering;

namespace WzComparerR2.MapRender
{
    public partial class FrmMapRender2
    {
        enum SceneManagerState
        {
            Starting = 0,
            Loading,
            Entering,
            Running,
            Exiting,
        }

        #region private fields
        MapViewData viewData;
        LinkedList<MapViewData> viewHistory;
        SceneManagerState sceneManagerState;
        Wz_Image mapImgLoading;
        #endregion

        public void LoadMap(Wz_Image mapImg)
        {
            if (this.sceneManagerState == SceneManagerState.Starting || this.sceneManagerState == SceneManagerState.Running)
            {
                this.mapImgLoading = mapImg;
            }
        }

        /*
         * State machine transition table
         *
         * FromState |   condition  | ToState
         * ----------|--------------|-----------
         * Starting  | mapImg != null | Loading
         * Starting  | mapImg == null | Running (empty scene)
         * Loading   | mapData != null | Entering
         * Loading   | mapData == null | Running (empty scene)
         * Entering  | global_light >= 1.0 | Running
         * Running   | viewData.toMap != null | Exiting
         * Exiting  | viewData.toMap != null | Loading
         * 
         */

        private IE OnStart()
        {
            // initialize
            this.viewHistory = new LinkedList<MapViewData>();
            this.sceneManagerState = SceneManagerState.Starting;
            // add view state
            this.viewData = new MapViewData()
            {
                MapID = -1,
                ToMapID = null,
            };

            if (this.mapImgLoading != null)
            {
                this.viewData.ToPortal = "sp";
                yield return cm.Yield(OnMapLoading());
            }
            else
            {
                this.opacity = 1;
                yield return cm.Yield(OnSceneRunning());
            }
        }

        private IE OnMapLoading()
        {
            this.sceneManagerState = SceneManagerState.Loading;

            var loadMapTask = this.LoadMap();
            yield return new WaitTaskCompletedCoroutine(loadMapTask);
            if (loadMapTask.Exception != null)
            {
                this.ui.ChatBox.AppendTextSystem($"Failed to load map：{loadMapTask.Exception}");
                this.mapImgLoading = null;
                this.opacity = 1;
                if (this.bgm != null && !this.audioLifetime.IsCancellationRequested)
                {
                    _ = StartMapBgm(this.bgm, this.mapData);
                }
                yield return cm.Yield(OnSceneRunning());
                yield break;
            }

            // backfill toMapID 
            if (this.viewData.ToMapID == null && this.mapData?.ID != null)
            {
                this.viewData.ToMapID = this.mapData.ID;
            }

            //记录历史
            if (this.viewData.MapID > -1 && this.viewData.MapID != this.viewData.ToMapID && this.viewData.ToMapID != null)
            {
                if (this.viewData.IsMoveBack
                    && this.viewData.ToMapID == this.viewHistory.Last?.Value?.MapID)
                {
                    var last = this.viewHistory.Last.Value;
                    this.viewHistory.RemoveLast();
                    var toViewData = new MapViewData()
                    {
                        MapID = last.MapID,
                        Portal = last.Portal ?? "sp"
                    };
                    this.viewData = toViewData;
                }
                else
                {
                    viewHistory.AddLast(this.viewData);
                    var toViewData = new MapViewData()
                    {
                        MapID = this.viewData.ToMapID.Value,
                        Portal = this.viewData.ToPortal ?? "sp"
                    };
                    this.viewData = toViewData;
                }
            }
            else
            {
                this.viewData.MapID = this.viewData.ToMapID ?? -1;
                this.viewData.ToMapID = null;
                this.viewData.Portal = this.viewData.ToPortal;
                this.viewData.ToPortal = null;
            }

            this.viewData.IsMoveBack = false;
            yield return cm.Yield(OnSceneEnter());
        }

        private async Task<bool> LoadMap()
        {
            if (this.mapImgLoading == null)
            {
                return false;
            }

            //开始加载
            this.bgmTransition?.Cancel();
            this.resLoader.ClearAnimationCache();
            this.resLoader.BeginCounting();

            //加载地图数据
            var mapData = new MapData(this.Services.GetService<IRandom>());
            mapData.Load(this.mapImgLoading.Node, resLoader);
            mapData.Timer = this.Timer;
            mapData.ParticleLoadLogger = this.ui.ChatBox.AppendTextSystem;
            mapData.SoundEffPlayer = PlaySoundEff;
            mapData.LoadSceneItemResource = LoadSceneItemResource;

            //处理bgm
            Music newBgm = null;
            try
            {
                newBgm = LoadBgm(mapData.Bgm);
            }
            catch (InvalidOperationException)
            {
                this.ui.ChatBox.AppendTextSystem($"BGM 로드 실패: {mapData.Bgm}");
            }
            Task bgmTask = GetBgmFadeOutTask(newBgm, 1000);

            //加载资源
            try
            {
                mapData.PreloadResource(resLoader);

                //准备UI和初始化
                this.AfterLoadMap(mapData);
                if (bgmTask != null)
                {
                    await bgmTask;
                }
                this.audioLifetime.Token.ThrowIfCancellationRequested();
            }
            catch
            {
                mapData.DisposeParticleResources();
                throw;
            }

            //回收资源
            ClearSoundEffects();
            this.Timer.OnMapChange();
            this.mapData?.DisposeParticleResources();
            this.resLoader.EndCounting();
            this.resLoader.Recycle();

            //准备场景和bgm
            this.mapImg = this.mapImgLoading;
            this.mapImgLoading = null;
            this.mapData = mapData;
            this.mapData.EnableMobMovement = this.enableMobMovement;
            this.mapData.EnableMobDownJump = this.enableMobDownJump;
            this.requestedRegionBgm = mapData.Bgm;
            _ = StartMapBgm(newBgm, mapData);
            return true;
        }

        #region Music
        Music bgm;
        readonly List<Music.Handle> soundEffects = new List<Music.Handle>();
        CancellationTokenSource bgmTransition;
        Task bgmFadeOutTask;
        string requestedRegionBgm;
        bool audioMuted => this.muteOnLeaveFocus && !this.IsActive;

        private async Task FadeOut(Music music, int ms, CancellationToken token)
        {
            float vol = music.Volume;
            for (int i = 0; i < ms && !music.IsDisposed; i += 30)
            {
                token.ThrowIfCancellationRequested();
                music.Volume = vol * (ms - i) / ms;
                await Task.Delay(30, token);
            }
            token.ThrowIfCancellationRequested();
            music.Volume = 0f;
            music.Stop();
        }

        private async Task FadeIn(Music music, int ms, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (music.IsDisposed)
            {
                return;
            }
            music.Muted = this.audioMuted;
            if (!music.Play())
            {
                throw new InvalidOperationException("Unable to play BGM.");
            }
            float vol = music.Volume;
            if (vol == 1f)
            {
                return;
            }
            for (int i = 0; i < ms && !music.IsDisposed; i += 30)
            {
                token.ThrowIfCancellationRequested();
                music.Volume = vol + (1 - vol) * i / ms;
                await Task.Delay(30, token);
            }
            token.ThrowIfCancellationRequested();
            music.Volume = 1f;
        }

        private Task GetBgmFadeOutTask(Music next, int ms)
        {
            if (this.bgmFadeOutTask != null && !this.bgmFadeOutTask.IsCompleted)
            {
                return this.bgmFadeOutTask;
            }
            if (this.bgm != null && this.bgm != next && !this.bgm.IsDisposed && this.bgm.State != Music.PlayState.Stopped)
            {
                this.bgmFadeOutTask = FadeOut(this.bgm, ms, this.audioLifetime.Token);
                return this.bgmFadeOutTask;
            }
            return null;
        }

        private async Task<bool> SwitchBgm(Music next, MapData owner, int ms)
        {
            if (this.audioLifetime.IsCancellationRequested || this.mapData != owner || next?.IsDisposed == true)
            {
                return false;
            }
            this.bgmTransition?.Cancel();
            var transition = CancellationTokenSource.CreateLinkedTokenSource(this.audioLifetime.Token);
            this.bgmTransition = transition;
            try
            {
                var fadeOutTask = GetBgmFadeOutTask(next, ms);
                if (fadeOutTask != null)
                {
                    await fadeOutTask;
                }
                transition.Token.ThrowIfCancellationRequested();
                if (this.mapData != owner)
                {
                    return false;
                }
                if (this.bgm != next && next != null)
                {
                    next.Volume = 0f;
                }
                this.bgm = next;
                if (next != null)
                {
                    await FadeIn(next, ms, transition.Token);
                }
                transition.Token.ThrowIfCancellationRequested();
                return this.mapData == owner;
            }
            catch (OperationCanceledException) when (transition.IsCancellationRequested)
            {
                return false;
            }
            finally
            {
                if (this.bgmTransition == transition)
                {
                    this.bgmTransition = null;
                }
                transition.Dispose();
            }
        }

        private async Task SwitchRegionBgm(Music next, MapData owner, string path)
        {
            try
            {
                if (await SwitchBgm(next, owner, 500))
                {
                    owner.Bgm = path;
                }
            }
            catch (Exception)
            {
            }
        }

        private async Task StartMapBgm(Music next, MapData owner)
        {
            try
            {
                await SwitchBgm(next, owner, 1000);
            }
            catch (Exception)
            {
            }
        }

        private Music LoadBgm(string bgmPath, string multiBgmText = null)
        {
            if (!string.IsNullOrEmpty(bgmPath))
            {
                var path = new List<string>() { "Sound" };
                path.AddRange(bgmPath.Split('/'));
                path[1] += path[1].Contains(".img") ? "" : ".img";
                var bgmNode = PluginManager.FindWz(string.Join("\\", path));
                if (bgmNode != null)
                {
                    if (bgmNode.Value == null)
                    {
                        bgmNode = multiBgmText == null ? bgmNode.Nodes.FirstOrDefault(n => n.Value is Wz_Sound || n.Value is Wz_Uol) : bgmNode.Nodes[multiBgmText];
                        if (bgmNode == null)
                        {
                            return null;
                        }
                    }

                    var visited = new HashSet<Wz_Node>();
                    while (bgmNode?.Value is Wz_Uol uol)
                    {
                        if (!visited.Add(bgmNode))
                        {
                            return null;
                        }
                        bgmNode = uol.HandleUol(bgmNode);
                    }
                    if (!(bgmNode?.Value is Wz_Sound))
                    {
                        return null;
                    }

                    var bgm = resLoader.Load<Music>(bgmNode);
                    bgm.IsLoop = true;
                    return bgm;
                }
            }
            return null;
        }

        private Music LoadSoundEff(string path)
        {
            var bgmNode = PluginManager.FindWz(path);
            if (bgmNode != null)
            {
                if (bgmNode.Value == null)
                {
                    bgmNode = bgmNode.Nodes.FirstOrDefault(n => n.Value is Wz_Sound || n.Value is Wz_Uol);
                    if (bgmNode == null)
                    {
                        return null;
                    }
                }

                var visited = new HashSet<Wz_Node>();
                while (bgmNode?.Value is Wz_Uol uol)
                {
                    if (!visited.Add(bgmNode))
                    {
                        return null;
                    }
                    bgmNode = uol.HandleUol(bgmNode);
                }
                if (!(bgmNode?.Value is Wz_Sound sound))
                {
                    return null;
                }

                return this.resLoader.LoadSoundEffect(bgmNode);
            }
            return null;
        }

        private Music.Handle PlaySoundEff(params string[] paths)
        {
            if (this.isUnloaded || this.audioLifetime.IsCancellationRequested || this.audioMuted)
            {
                return null;
            }
            Music.Handle handle = null;
            try
            {
                foreach (var path in paths)
                {
                    var soundEff = LoadSoundEff(path);
                    if (soundEff != null)
                    {
                        handle = soundEff.PlayEffect();
                        if (handle != null)
                        {
                            this.soundEffects.Add(handle);
                        }
                        return handle;
                    }
                }
            }
            catch (Exception)
            {
                handle?.Dispose();
            }
            return null;
        }

        private void ApplyAudioMute(bool muted)
        {
            if (this.bgm != null)
            {
                this.bgm.Muted = muted;
            }
            foreach (var sound in this.soundEffects)
            {
                sound.Muted = muted;
            }
        }

        #endregion

        private void LoadSceneItemResource(SceneItem item)
        {
            this.mapData.LoadResource(resLoader, item);
        }

        private void AfterLoadMap(MapData mapData)
        {
            //同步可视化状态
            foreach (var portal in mapData.Scene.Portals)
            {
                portal.View.IsEditorMode = this.patchVisibility.PortalInEditMode;
            }

            //同步UI
            this.renderEnv.Camera.WorldRect = mapData.VRect;
            ResetCaptureRect();
            if (UIOptionsInstance != null) LoadCaptureRectOptionData(UIOptionsInstance.DataContext as UIOptionsDataModel);

            this.ui.MirrorFrame.Visibility = mapData.ID / 10000000 == 32 ? EmptyKeys.UserInterface.Visibility.Visible : EmptyKeys.UserInterface.Visibility.Collapsed;

            this.ui.Minimap.Mirror = mapData.ID / 10000000 == 32;
            this.ui.Minimap.CanReturnToTown = mapData.ReturnMap != null && mapData.ReturnMap != 999999999 && mapData.ReturnMap != mapData.ID;
            this.ui.Minimap.ReturnMapID = mapData.ReturnMap;

            StringResult sr;
            if (mapData.ID != null && this.StringLinker != null
                && StringLinker.StringMap.TryGetValue(mapData.ID.Value, out sr))
            {
                this.ui.Minimap.StreetName = sr["streetName"];
                this.ui.Minimap.MapName = sr["mapName"];
            }
            else
            {
                this.ui.Minimap.StreetName = null;
                this.ui.Minimap.MapName = null;
            }

            if (mapData.MiniMap.MapMark != null)
            {
                this.ui.Minimap.MapMark = engine.Renderer.CreateTexture(mapData.MiniMap.MapMark);
            }
            else
            {
                this.ui.Minimap.MapMark = null;
            }

            if (mapData.MiniMap.Canvas != null)
            {
                this.ui.Minimap.MinimapCanvas = engine.Renderer.CreateTexture(mapData.MiniMap.Canvas);
            }
            else
            {
                this.ui.Minimap.MinimapCanvas = null;
            }

            this.ui.Minimap.Icons.Clear();
            foreach (var portal in mapData.Scene.Portals)
            {
                switch (portal.Type)
                {
                    case 2:
                    case 7:
                        object tooltip = portal.Tooltip;
                        if (tooltip == null && portal.ToMap != null && portal.ToMap != 999999999
                            && StringLinker.StringMap.TryGetValue(portal.ToMap.Value, out sr))
                        {
                            var spot = new UIWorldMap2.MapSpot();
                            spot.Title = sr["mapName"];
                            spot.MapNo.Add(portal.ToMap ?? 0);
                            tooltip = new UIWorldMap2.MapSpotTooltip() { Spot = spot };
                        }
                        this.ui.Minimap.Icons.Add(new UIMinimap3.MapIcon()
                        {
                            IconType = portal.EnchantPortal ? UIMinimap3.IconType.EnchantPortal : UIMinimap3.IconType.Portal,
                            Tooltip = tooltip,
                            WorldPosition = new EmptyKeys.UserInterface.PointF(portal.X, portal.Y)
                        });
                        break;

                    case 8:
                        if (portal.ShownAtMinimap)
                        {
                            this.ui.Minimap.Icons.Add(new UIMinimap3.MapIcon()
                            {
                                IconType = UIMinimap3.IconType.HiddenPortal,
                                Tooltip = portal.Tooltip,
                                WorldPosition = new EmptyKeys.UserInterface.PointF(portal.X, portal.Y)
                            });
                        }
                        break;

                    case 10:
                        this.ui.Minimap.Icons.Add(new UIMinimap3.MapIcon()
                        {
                            IconType = (portal.ToMap == mapData.ID || (portal.ToMap == 999999999 && !string.IsNullOrEmpty(portal.ToName))) ? UIMinimap3.IconType.ArrowUp : UIMinimap3.IconType.HiddenPortal,
                            Tooltip = portal.Tooltip,
                            WorldPosition = new EmptyKeys.UserInterface.PointF(portal.X, portal.Y)
                        });
                        break;

                    case 11:
                        if (portal.ShownAtMinimap)
                        {
                            this.ui.Minimap.Icons.Add(new UIMinimap3.MapIcon()
                            {
                                IconType = UIMinimap3.IconType.HiddenPortal,
                                Tooltip = portal.Tooltip,
                                WorldPosition = new EmptyKeys.UserInterface.PointF(portal.X, portal.Y)
                            });
                        }
                        break;
                }
            }
            foreach (var illuminantCluster in mapData.Scene.IlluminantClusters)
            {
                this.ui.Minimap.Icons.Add(new UIMinimap3.MapIcon()
                {
                    IconType = UIMinimap3.IconType.HiddenPortal,
                    WorldPosition = new EmptyKeys.UserInterface.PointF(illuminantCluster.Start.X, illuminantCluster.Start.Y)
                });
            }

            foreach (var npc in mapData.Scene.Npcs)
            {
                object tooltip = null;
                var npcNode = PluginManager.FindWz(string.Format("Npc/{0:D7}.img/info", npc.ID));
                if ((npcNode?.Nodes["hide"].GetValueEx(0) ?? 0) != 0)
                {
                    continue;
                }
                if (StringLinker.StringNpc.TryGetValue(npc.ID, out sr))
                {
                    if (sr.Desc != null)
                    {
                        tooltip = new KeyValuePair<string, string>(sr.Name, sr.Desc);
                    }
                    else
                    {
                        tooltip = sr.Name;
                    }
                }
                if (npc.ID == 9010022 || (npcNode?.Nodes["miniMapType"].GetValueEx<int>(0) ?? 0) == 3)
                {
                    this.ui.Minimap.Icons.Add(new UIMinimap3.MapIcon()
                    {
                        IconType = UIMinimap3.IconType.Transport,
                        Tooltip = tooltip,
                        WorldPosition = new EmptyKeys.UserInterface.PointF(npc.X, npc.Y)
                    });
                }
                else if ((npcNode?.Nodes["shop"].GetValueEx(0) ?? 0) != 0 || (npcNode?.Nodes["miniMapType"].GetValueEx<int>(0) ?? 0) == 1)
                {
                    this.ui.Minimap.Icons.Add(new UIMinimap3.MapIcon()
                    {
                        IconType = UIMinimap3.IconType.Shop,
                        Tooltip = tooltip,
                        WorldPosition = new EmptyKeys.UserInterface.PointF(npc.X, npc.Y)
                    });
                }
                else if ((npcNode?.Nodes["miniMapType"].GetValueEx<int>(0) ?? 0) == 2)
                {
                    this.ui.Minimap.Icons.Add(new UIMinimap3.MapIcon()
                    {
                        IconType = UIMinimap3.IconType.EventNpc,
                        Tooltip = tooltip,
                        WorldPosition = new EmptyKeys.UserInterface.PointF(npc.X, npc.Y)
                    });
                }
                else if ((npcNode?.Nodes["trunkPut"].GetValueEx(-1) ?? -1) != -1)
                {
                    this.ui.Minimap.Icons.Add(new UIMinimap3.MapIcon()
                    {
                        IconType = UIMinimap3.IconType.Trunk,
                        Tooltip = tooltip,
                        WorldPosition = new EmptyKeys.UserInterface.PointF(npc.X, npc.Y)
                    });
                }
                else
                {
                    this.ui.Minimap.Icons.Add(new UIMinimap3.MapIcon()
                    {
                        IconType = UIMinimap3.IconType.Npc,
                        Tooltip = tooltip,
                        WorldPosition = new EmptyKeys.UserInterface.PointF(npc.X, npc.Y)
                    });
                }
            }
            foreach (var mob in mapData.Scene.Mobs)
            {
                var mobNode = PluginManager.FindWz(string.Format("Mob/{0:D7}.img/info", mob.ID));
                int minimapIconType;
                if ((minimapIconType = mobNode?.Nodes["minimap"].GetValueEx(0) ?? 0) != 0)
                {
                    this.ui.Minimap.Icons.Add(new UIMinimap3.MapIcon()
                    {
                        IconType = UIMinimap3.IconType.Mob,
                        WorldPosition = new EmptyKeys.UserInterface.PointF(mob.X, mob.Y),
                        Tag = "mob",
                        MobIconType = minimapIconType,
                    });
                }
            }

            if (mapData.MiniMap.Width > 0 && mapData.MiniMap.Height > 0)
            {
                this.ui.Minimap.MapRegion = new Rectangle(-mapData.MiniMap.CenterX, -mapData.MiniMap.CenterY, mapData.MiniMap.Width, mapData.MiniMap.Height).ToRect();
            }
            else
            {
                this.ui.Minimap.MapRegion = mapData.VRect.ToRect();
            }

            this.ui.WorldMap.CurrentMapID = mapData?.ID;
        }

        private IE OnSceneEnter()
        {
            this.sceneManagerState = SceneManagerState.Entering;

            //初始化指向传送门
            if (!string.IsNullOrEmpty(viewData.Portal))
            {
                var portal = this.mapData.Scene.FindPortal(viewData.Portal);
                var scale = this.renderEnv.Camera.Scale;
                if (portal != null)
                {
                    this.renderEnv.Camera.Center = new Vector2(portal.X * scale, portal.Y * scale);
                }
                else
                {
                    this.renderEnv.Camera.Center = Vector2.Zero;
                }
                this.renderEnv.Camera.AdjustToWorldRect();
            }
            viewData.Portal = null;

            //场景渐入
            this.opacity = 0;
            double time = 500;
            for (double i = 0; i < time; i += cm.GameTime.ElapsedGameTime.TotalMilliseconds)
            {
                this.opacity = (float)(i / time);
                SceneUpdate();
                yield return null;
            }
            this.opacity = 1;
            yield return cm.Yield(OnSceneRunning());
        }

        private IE OnSceneExit()
        {
            this.sceneManagerState = SceneManagerState.Exiting;

            //场景渐出
            this.opacity = 1;
            double time = 500;
            for (double i = 0; i < time; i += cm.GameTime.ElapsedGameTime.TotalMilliseconds)
            {
                this.opacity = 1f - (float)(i / time);
                yield return null;
            }
            this.opacity = 0;
            yield return null;
            yield return cm.Yield(OnMapLoading());
        }

        private IE OnSceneRunning()
        {
            this.sceneManagerState = SceneManagerState.Running;
            while (true)
            {
                SceneUpdate();
                if (this.mapImgLoading != null)
                {
                    break;
                }
                yield return null;
            }
            yield return cm.Yield(OnSceneExit());
        }

        private IE OnCameraMoving(Point toPos, int ms)
        {
            Vector2 cameraFrom = this.renderEnv.Camera.Center;
            Vector2 cameraTo = toPos.ToVector2() * this.renderEnv.Camera.Scale;
            for (double i = 0; i < ms; i += cm.GameTime.ElapsedGameTime.TotalMilliseconds)
            {
                var percent = (i / ms);
                this.renderEnv.Camera.Center = Vector2.Lerp(cameraFrom, cameraTo, (float)Math.Sqrt(percent));
                this.renderEnv.Camera.AdjustToWorldRect();
                yield return null;
            }
            this.renderEnv.Camera.Center = cameraTo;
            this.renderEnv.Camera.AdjustToWorldRect();
        }

        private void SetCameraChangedEffect(Vector2 pos)
        {
            if (this.mapData == null || this.mapData.BgmRegions.Count == 0 || this.sceneManagerState != SceneManagerState.Running || this.audioLifetime.IsCancellationRequested)
            {
                return;
            }

            var region = this.mapData.BgmRegions.FirstOrDefault(r => pos.X >= r.LT.X && pos.X <= r.RB.X && pos.Y >= r.LT.Y && pos.Y <= r.RB.Y);
            string path = region?.Bgm ?? "Bgm00/Silence";
            if (string.IsNullOrEmpty(path) || this.requestedRegionBgm == path)
            {
                return;
            }

            this.requestedRegionBgm = path;
            try
            {
                var next = LoadBgm(path);
                if (next != null)
                {
                    _ = SwitchRegionBgm(next, this.mapData, path);
                }
            }
            catch (Exception)
            {
            }
        }

        private void SceneUpdate()
        {
            var gameTime = cm.GameTime;
            var mapData = this.mapData;

            mapData?.UpdateProjectiles(gameTime.ElapsedGameTime);
            this.Timer.Update(gameTime.ElapsedGameTime);

            if (this.IsActive)
            {
                this.renderEnv.Input.Update(gameTime);
                this.ui.UpdateInput(gameTime.ElapsedGameTime.TotalMilliseconds);
            }

            //需要手动更新数据部分
            this.renderEnv.Camera.AdjustToWorldRect();
            {
                //var rect = this.renderEnv.Camera.ClipRect;
                var rect = this.renderEnv.Camera.ScaledClipRect;
                this.ui.Minimap.CameraViewPort = new EmptyKeys.UserInterface.Rect(rect.X, rect.Y, rect.Width, rect.Height);
            }
            //更新topbar
            UpdateTopBar();
            //更新ui
            this.ui.UpdateLayout(gameTime.ElapsedGameTime.TotalMilliseconds);
            //更新场景
            if (mapData != null)
            {
                UpdateAllItems(mapData.Scene, gameTime.ElapsedGameTime);
            }
            //更新tooltip
            UpdateTooltip();
            UpdateMinimapIcons();
        }

        private void MoveToPortal(int? toMap, string pName, string fromPName = null, bool isBack = false)
        {
            if (toMap != null && toMap != this.mapData?.ID) //跳转地图
            {
                //寻找地图数据
                Wz_Node node;
                if (MapData.FindMapByID(toMap.Value, out node))
                {
                    Wz_Image img = node.GetNodeWzImage();
                    if (img != null)
                    {
                        this.mapImgLoading = img;
                        viewData.ToMapID = toMap;
                        viewData.ToPortal = pName;
                        viewData.Portal = fromPName;
                        viewData.IsMoveBack = isBack;
                    }
                }
                else
                {
                    this.ui.ChatBox.AppendTextSystem($"{toMap.Value} 맵으로 이동할 수 없습니다.");
                }
            }
            else //当前地图
            {
                BlinkPortal(pName);
            }
        }

        private void BlinkPortal(string pName)
        {
            viewData.ToMapID = null;
            viewData.ToPortal = null;

            var portal = this.mapData.Scene.FindPortal(pName);
            if (portal != null)
            {
                this.cm.StartCoroutine(OnCameraMoving(new Point(portal.X, portal.Y), 500));
            }
        }

        private void MoveToLastMap()
        {
            if (viewHistory.Count > 0)
            {
                var last = viewHistory.Last.Value;
                if (last.MapID > -1)
                {
                    MoveToPortal(last.MapID, last.Portal, null, true);
                }
            }
        }

        class MapViewData
        {
            public int MapID { get; set; }
            public string Portal { get; set; }
            public int? ToMapID { get; set; }
            public string ToPortal { get; set; }
            public bool IsMoveBack { get; set; }
        }
    }
}
