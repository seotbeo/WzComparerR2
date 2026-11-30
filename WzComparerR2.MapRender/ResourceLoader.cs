using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using WzComparerR2.Animation;
using WzComparerR2.Common;
using WzComparerR2.PluginBase;
using WzComparerR2.Rendering;
using WzComparerR2.WzLib;
using WzComparerR2.MapRender.Particles;
using WzComparerR2.AvatarCommon;

namespace WzComparerR2.MapRender
{
    public class ResourceLoader : IDisposable
    {
        public ResourceLoader(IServiceProvider serviceProvider)
        {
            this.Services = serviceProvider;
            this.loadedItems = new Dictionary<string, ResourceHolder>();
            this.loadedAnimationData = new Dictionary<string, object>();
        }

        public IServiceProvider Services { get; protected set; }
        public PatchVisibility PatchVisibility { get; set; }

        protected Dictionary<string, ResourceHolder> loadedItems;
        protected Dictionary<string, object> loadedAnimationData;
        private bool isCounting;

        internal GraphicsDevice GraphicsDevice
        {
            get
            {
                return this.Services.GetService<IGraphicsDeviceService>().GraphicsDevice;
            }
        }

        public virtual T Load<T>(string assetName)
        {
            return Load<T>(null, assetName);
        }

        public virtual T Load<T>(Wz_Node node)
        {
            return Load<T>(node, null);
        }

        private T Load<T>(Wz_Node node = null, string assetName = null)
        {
            if (node == null && assetName == null)
                throw new ArgumentNullException();

            assetName = assetName ?? node.FullPathToFile;

            ResourceHolder holder;
            if (!loadedItems.TryGetValue(assetName, out holder))
            {
                var res = InnerLoad(node ?? PluginManager.FindWz(assetName), typeof(T));
                if (res == null)
                {
                    return default(T);
                }

                holder = new ResourceHolder();
                holder.Resource = res;
                loadedItems[assetName] = holder;
            }

            //结算计数器
            if (isCounting)
            {
                holder.Count++;
            }

            //特殊处理
            return (T)holder.Resource;
        }

        public object LoadAnimationData(Wz_Node node, string forceAssetName = null)
        {
            object aniData;
            string assetName = forceAssetName ?? node.FullPathToFile;
            if (!loadedAnimationData.TryGetValue(assetName, out aniData))
            {
                aniData = InnerLoadAnimationData(node);
                if (aniData == null)
                {
                    return null;
                }
                loadedAnimationData[assetName] = aniData;
            }
            return aniData;
        }

        public object LoadAvatarAnimationData(Wz_Node node, string action)
        {
            object aniData;
            string assetName = string.Join("\\", new[] { node.FullPathToFile, action });
            if (!loadedAnimationData.TryGetValue(assetName, out aniData))
            {
                aniData = InnerLoadAvatarAnimationData(node, action);
                if (aniData == null)
                {
                    return null;
                }
                loadedAnimationData[assetName] = aniData;
            }
            return aniData;
        }

        public object LoadAnimationData(string assetName)
        {
            var node = PluginManager.FindWz(assetName);
            return node != null ? LoadAnimationData(node) : null;
        }

        public Music LoadSoundEffect(Wz_Node node)
        {
            var assetName = "SE_" + node.FullPathToFile;
            if (!this.loadedItems.TryGetValue(assetName, out var holder))
            {
                var sound = node.GetValue<Wz_Sound>();
                if (sound == null)
                {
                    return null;
                }
                holder = new ResourceHolder();
                holder.Resource = new Music(sound, isSample: true);
                this.loadedItems[assetName] = holder;
            }
            if (this.isCounting)
            {
                holder.Count++;
            }
            return (Music)holder.Resource;
        }

        public object LoadParticleDesc(Wz_Node node)
        {
            int dataType = node.Nodes["data_type"].GetValueEx<int>(0);
            switch (dataType)
            {
                case 0: return LoadParticleDesc0(node);
                case 1: return LoadParticleDesc1(node);
                case 2: return LoadModularParticle(node, true);
                case 3: return LoadParticleDesc3(node);
                case 4: // 맵에 사용안됨
                case 5: // 맵에 사용안됨
                default:
                    System.Diagnostics.Trace.TraceWarning($"Unsupported particle type {dataType}: {node.FullPathToFile}");
                    throw new NotSupportedException($"Unsupported particle type {dataType}: {node.FullPathToFile}");
            }
        }

        public ParticleDesc LoadParticleDesc0(Wz_Node node)
        {
            var desc = new ParticleDesc();
            desc.Name = node.Text;
            foreach (var pNode in node.Nodes)
            {
                switch (pNode.Text)
                {
                    case "totalParticle": desc.TotalParticle = pNode.GetValue<int>(); break;
                    case "angle": desc.Angle = pNode.GetValue<float>(); break;
                    case "angleVar": desc.AngleVar = pNode.GetValue<float>(); break;
                    case "duration": desc.Duration = pNode.GetValue<float>(); break;
                    case "blendFuncSrc": desc.BlendFuncSrc = (ParticleBlendFunc)pNode.GetValue<int>(); break;
                    case "blendFuncDst": desc.BlendFuncDst = (ParticleBlendFunc)pNode.GetValue<int>(); break;
                    case "startColor": desc.StartColor = pNode.GetXnaColor(); break;
                    case "startColorVar": desc.StartColorVar = pNode.GetXnaColor(); break;
                    case "endColor": desc.EndColor = pNode.GetXnaColor(); break;
                    case "endColorVar": desc.EndColorVar = pNode.GetXnaColor(); break;
                    case "MiddlePoint0": desc.MiddlePoint0 = pNode.GetValue<int>(); break;
                    case "MiddlePointAlpha0": desc.MiddlePointAlpha0 = pNode.GetValue<int>(); break;
                    case "MiddlePoint1": desc.MiddlePoint1 = pNode.GetValue<int>(); break;
                    case "MiddlePointAlpha1": desc.MiddlePointAlpha1 = pNode.GetValue<int>(); break;
                    case "startSize": desc.StartSize = pNode.GetValue<float>(); break;
                    case "startSizeVar": desc.StartSizeVar = pNode.GetValue<float>(); break;
                    case "endSize": desc.EndSize = pNode.GetValue<float>(); break;
                    case "endSizeVar": desc.EndSizeVar = pNode.GetValue<float>(); break;
                    case "posX": desc.PosX = pNode.GetValue<float>(); break;
                    case "posY": desc.PosY = pNode.GetValue<float>(); break;
                    case "posVarX": desc.PosVarX = pNode.GetValue<float>(); break;
                    case "posVarY": desc.PosVarY = pNode.GetValue<float>(); break;
                    case "startSpin": desc.StartSpin = pNode.GetValue<float>(); break;
                    case "startSpinVar": desc.StartSpinVar = pNode.GetValue<float>(); break;
                    case "endSpin": desc.EndSpin = pNode.GetValue<float>(); break;
                    case "endSpinVar": desc.EndSpinVar = pNode.GetValue<float>(); break;
                    case "GRAVITY":
                        {
                            var gravityDesc = new ParticleGravityDesc();
                            foreach (var pNode2 in pNode.Nodes)
                            {
                                switch (pNode2.Text)
                                {
                                    case "x": gravityDesc.X = pNode2.GetValue<float>(); break;
                                    case "y": gravityDesc.Y = pNode2.GetValue<float>(); break;
                                    case "speed": gravityDesc.Speed = pNode2.GetValue<float>(); break;
                                    case "speedVar": gravityDesc.SpeedVar = pNode2.GetValue<float>(); break;
                                    case "radialAccel": gravityDesc.RadialAccel = pNode2.GetValue<float>(); break;
                                    case "radialAccelVar": gravityDesc.RadialAccelVar = pNode2.GetValue<float>(); break;
                                    case "tangentialAccel": gravityDesc.TangentialAccel = pNode2.GetValue<float>(); break;
                                    case "tangentialAccelVar": gravityDesc.TangentialAccelVar = pNode2.GetValue<float>(); break;
                                    case "rotationIsDir": gravityDesc.RotationIsDir = pNode2.GetValue<int>() != 0; break;
                                }
                            }
                            desc.Gravity = gravityDesc;
                        }
                        break;
                    case "RADIUS":
                        {
                            var radiusDesc = new ParticleRadiusDesc();
                            foreach (var pNode2 in pNode.Nodes)
                            {
                                switch (pNode2.Text)
                                {
                                    case "startRadius": radiusDesc.StartRadius = pNode2.GetValue<float>(); break;
                                    case "startRadiusVar": radiusDesc.StartRadiusVar = pNode2.GetValue<float>(); break;
                                    case "endRadius": radiusDesc.EndRadius = pNode2.GetValue<float>(); break;
                                    case "endRadiusVar": radiusDesc.EndRadiusVar = pNode2.GetValue<float>(); break;
                                    case "rotatePerSecond": radiusDesc.RotatePerSecond = pNode2.GetValue<float>(); break;
                                    case "rotatePerSecondVar": radiusDesc.RotatePerSecondVar = pNode2.GetValue<float>(); break;
                                }
                            }
                            desc.Radius = radiusDesc;
                        }
                        break;
                    case "life": desc.Life = pNode.GetValue<float>(); break;
                    case "lifeVar": desc.LifeVar = pNode.GetValue<float>(); break;
                    case "opacityModifyRGB": desc.OpacityModifyRGB = pNode.GetValue<int>() != 0; break;
                    case "positionType": desc.PositionType = pNode.GetValue<int>(); break;
                    case "texture":
                        desc.Texture = this.LoadFrame(pNode);
                        if (pNode.Nodes["origin"] == null && desc.Texture.Texture != null)
                        {
                            var textureSize = desc.Texture.AtlasRect?.Size ?? new Point(desc.Texture.Texture.Width, desc.Texture.Texture.Height);
                            desc.Texture.Origin = new Point(textureSize.X / 2, textureSize.Y / 2);
                        }
                        break;
                }
            }
            return desc;
        }

        public ParticleDesc1 LoadParticleDesc1(Wz_Node node)
        {
            return this.LoadModularParticle(node, false);
        }

        private ParticleDesc1 LoadModularParticle(Wz_Node node, bool trail)
        {
            ParticleDesc1 desc = trail ? new ParticleDesc2() : new ParticleDesc1();
            desc.Name = node.FullPathToFile;
            desc.MaxParticleCount = Math.Max(0, (int)ParticleParameter.Number(node.Nodes["max_particle_count"]));
            desc.BurstCount = Math.Max(0, ParticleParameter.Number(node.Nodes["burst_count"], 1));
            desc.BurstRate = Math.Max(0, ParticleParameter.Number(node.Nodes["burst_rate"], 1));
            desc.EmitterLifeTime = ParticleParameter.Number(node.Nodes["emitter_life_time"]);
            desc.DesignedFps = ParticleParameter.Number(node.Nodes["designed_fps"], 60);
            desc.Loop = node.Nodes["loop"].GetValueEx(false);
            desc.Prewarm = node.Nodes["prewarm"].GetValueEx(false);
            desc.PrewarmTime = ParticleParameter.Number(node.Nodes["prewarm_time"]);
            desc.PrewarmFps = ParticleParameter.Number(node.Nodes["prewarm_fps"]);
            desc.LongestLifeTime = ParticleParameter.Number(node.Nodes["longest_lifetime"]);
            desc.UpdateProgram = ParticleProgramInfo.Decode(node.Nodes["update_cs5_bin"]);
            var shared = node.Nodes["value_objects"];
            ReadParticleModules(node.Nodes["init_modules"], shared, desc.Initializers);
            ReadParticleModules(node.Nodes["update_modules"], shared, desc.Updaters);
            if (desc.LongestLifeTime <= 0)
            {
                foreach (var module in desc.Initializers)
                {
                    if (module.Parameters.TryGetValue("life_time", out var life))
                    {
                        desc.LongestLifeTime = Math.Max(desc.LongestLifeTime, Math.Max(life.Lower.X, life.Upper.X));
                        for (int sample = 0; sample <= 64; sample++)
                        {
                            desc.LongestLifeTime = Math.Max(desc.LongestLifeTime, Math.Max(life.SampleCurve(0, sample / 64f).X, life.SampleCurve(1, sample / 64f).X));
                        }
                    }
                }
            }
            if (desc is ParticleDesc2 desc2)
            {
                desc2.LifeTime = Math.Max(0, ParticleParameter.Number(node.Nodes["particle_life_time"], 1));
                desc2.MinimumDistance = Math.Max(0, ParticleParameter.Number(node.Nodes["minimum_vertex_distance"], 1));
                desc2.ReceiveRate = Math.Max(0, ParticleParameter.Number(node.Nodes["receive_per_time"], 30));
                desc2.Probability = MathHelper.Clamp(ParticleParameter.Number(node.Nodes["probability"], 1), 0, 1);
                desc2.DieWithSource = node.Nodes["die_with_particles"].GetValueEx(false);
                desc2.SizeAffectsLife = node.Nodes["size_affects_lifetime"].GetValueEx(false);
                desc2.SizeAffectsWidth = node.Nodes["size_affects_width"].GetValueEx(false);
                desc2.StretchTexture = node.Nodes["texture_stretch"].GetValueEx(false);
            }
            var renderers = node.Nodes["renderers"];
            if (node.Nodes["output_cs5_bin"] != null || renderers == null || renderers.Nodes.Count == 0)
            {
                desc.Materials.Add(this.ReadParticleMaterial(node, node, shared));
            }
            else
            {
                foreach (var renderer in renderers.Nodes)
                {
                    desc.Materials.Add(this.ReadParticleMaterial(renderer, node, shared));
                }
            }
            int slots = CountParticleSlots(desc.Initializers) + CountParticleSlots(desc.Updaters);
            foreach (var material in desc.Materials)
            {
                slots += CountParticleSlots(material.Modules);
            }
            if (desc.UpdateProgram?.ParameterSlots > slots || desc.Materials.Any(material => material.OutputProgram?.ParameterSlots > slots))
            {
                System.Diagnostics.Trace.TraceWarning("Particle parameter layout needs review: {0}, packed slots {1}.", desc.Name, slots);
            }
            return desc;
        }

        private static int CountParticleSlots(List<ParticleModule> modules)
        {
            return modules.Sum(module => module.Parameters.Values.Sum(value => value.Components == 0 ? 0 : value.Components == 1 ? 1 : value.Components == 2 ? 2 : 3));
        }

        private static void ReadParticleModules(Wz_Node group, Wz_Node shared, List<ParticleModule> target)
        {
            if (group == null)
            {
                return;
            }
            foreach (var entry in group.Nodes)
            {
                string name = entry.Nodes["module_name"].GetValueEx(entry.Value as string);
                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }
                var module = new ParticleModule { Name = name };
                var values = entry.Nodes["value_objects"] ?? shared?.Nodes[name];
                if (values != null)
                {
                    foreach (var value in values.Nodes)
                    {
                        var parameter = ParticleParameter.Read(value);
                        module.Parameters[value.Text] = parameter;
                        module.OrderedParameters.Add(parameter);
                    }
                }
                target.Add(module);
            }
        }

        private ParticleMaterial ReadParticleMaterial(Wz_Node renderer, Wz_Node owner, Wz_Node shared)
        {
            Wz_Node Property(string key) => renderer.Nodes[key] ?? owner.Nodes[key];
            var grid = ParticleParameter.Vector(Property("sprite_grid_size"));
            var offset = ParticleParameter.Vector(Property("sprite_offset"));
            var uv = ParticleParameter.Vector(Property("sprite_uv_scale"));
            var material = new ParticleMaterial
            {
                Texture = this.LoadFrame(Property("texture")),
                Grid = new Vector2(Math.Max(1, grid.X), Math.Max(1, grid.Y)), Offset = new Vector2(offset.X, offset.Y),
                UvScale = Property("sprite_uv_scale") == null ? Vector2.One : new Vector2(uv.X, uv.Y),
                BlendEnabled = Property("blend").GetValueEx(true), SourceBlend = (ParticleBlendFunc)Property("blend_src").GetValueEx(5),
                DestinationBlend = (ParticleBlendFunc)Property("blend_dst").GetValueEx(6), PixelPerfect = Property("pixel_perfect").GetValueEx(false),
                OutputProgram = ParticleProgramInfo.Decode(Property("output_cs5_bin"))
            };
            ReadParticleModules(Property("output_modules"), shared, material.Modules);
            return material;
        }

        private static ParticleTrack ReadParticleTrack(Wz_Node node)
        {
            return new ParticleTrack
            {
                Index = int.TryParse(node.Text, out int index) ? index : -1,
                LeaderIndex = node.Nodes["leader_emitter_index"].GetValueEx(-1),
                Position = ParticleParameter.Read(node.Nodes["position"]), Scale = ParticleParameter.Read(node.Nodes["scale"]),
                Rotation = ParticleParameter.Read(node.Nodes["rotation"]), Delay = ParticleParameter.Read(node.Nodes["delay"]),
                Duration = ParticleParameter.Read(node.Nodes["duration"]), Loop = node.Nodes["loop"].GetValueEx(false),
                LocalSpace = node.Nodes["local_space"].GetValueEx(false), AnimateProperties = node.Nodes["update_properties_every_tick"].GetValueEx(false)
            };
        }

        public ParticleDesc3 LoadParticleDesc3(Wz_Node node)
        {
            var desc = new ParticleDesc3 { Transform = ReadParticleTrack(node) };
            foreach (var child in node.Nodes)
            {
                if (int.TryParse(child.Text, out _) && child.Nodes["item"] is Wz_Node item)
                {
                    var track = ReadParticleTrack(child);
                    track.Item = this.LoadParticleDesc(item);
                    desc.Tracks.Add(track);
                }
            }
            return desc;
        }

        public void BeginCounting()
        {
            foreach (var kv in this.loadedItems)
            {
                kv.Value.Count = 0;
            }
            isCounting = true;
        }

        public void EndCounting()
        {
            isCounting = false;
        }

        public void ClearAnimationCache()
        {
            this.loadedAnimationData.Clear();
        }

        public void Recycle()
        {
            var preRemoved = this.loadedItems
                .Where(kv => kv.Value.Count <= 0)
                .ToList();

            foreach (var kv in preRemoved)
            {
                this.loadedItems.Remove(kv.Key);
                UnloadResource(kv.Value.Resource);
            }
        }

        public void Unload()
        {
            foreach (var kv in this.loadedItems)
            {
                UnloadResource(kv.Value.Resource);
            }

            this.loadedItems.Clear();
            this.loadedAnimationData.Clear();
        }

        public void Dispose()
        {
            this.Dispose(true);
            GC.SuppressFinalize(this);
        }

        private void UnloadResource(object resource)
        {
            if (resource is Texture2D)
            {
                ((Texture2D)resource).Dispose();
            }
            else if (resource is TextureAtlas) //回头再考虑回收策略
            {
                ((TextureAtlas)resource).Texture.Dispose();
            }
            else if (resource is Music)
            {
                ((Music)resource).Dispose();
            }
            else
            {
                (resource as IDisposable)?.Dispose();
            }
        }

        private object InnerLoad(Wz_Node node, Type assetType)
        {
            if (assetType == typeof(TextureAtlas)) //回头再说
            {
                var png = node.GetValue<Wz_Png>();
                if (png != null)
                {
                    return new TextureAtlas(png.ToTexture(this.GraphicsDevice));
                }
            }
            else if (assetType == typeof(Texture2D))
            {
                var png = node.GetValue<Wz_Png>();
                if (png != null)
                {
                    return png.ToTexture(this.GraphicsDevice);
                }
            }
            else if (assetType == typeof(Music))
            {
                var sound = node.GetValue<Wz_Sound>();
                if (sound != null)
                {
                    return new Music(sound);
                }
            }
            else if (assetType == typeof(MsShader))
            {
                return this.LoadMsShader(node);
            }
            return null;
        }

        private object InnerLoadAnimationData(Wz_Node node)
        {
            if (node != null && (node = node.ResolveUol()) != null)
            {
                SpineDetectionResult detectionResult;

                if (node.Value is Wz_Png) //单帧动画
                {
                    var aniData = new FrameAnimationData();
                    var frame = LoadFrame(node);
                    aniData.Frames.Add(frame);
                    return aniData;
                }
                else if ((detectionResult = SpineLoader.Detect(node)).Success)
                {
                    return this.LoadSpineAnimationData(detectionResult);
                }
                else if (node.Value == null && node.Nodes.Count > 0) //分析目录
                {
                    if (node.Nodes["type"]?.Value is string type)
                    {
                        switch (type)
                        {
                            case "sprite":
                                var msSprite = this.LoadMsSpriteData(node);
                                return msSprite;
                        }
                    }
                    else if (node.Nodes["spine"]?.Value is string spine)
                    {
                        var textureLoader = new SpineTextureLoader(this, node);
                        textureLoader.EnableTextureMissingFallback = true;
                        var atlasNode = node.Nodes[spine + ".atlas"];

                        detectionResult = SpineLoader.Detect(atlasNode);
                        if (detectionResult.Success)
                        {
                            return this.LoadSpineAnimationData(detectionResult);
                        }
                    }
                    else //读取序列帧动画
                    {
                        var frames = new List<Frame>();
                        /*
                        Wz_Node frameNode;
                        for (int i = 0; (frameNode = node.Nodes[i.ToString()]) != null; i++)
                        {
                            if (i == 0 && frameNode?.Value == null)
                            {
                                return InnerLoadAnimationData(frameNode);
                            }
                        }
                        */
                        Wz_Node frameNode = node.Nodes["0"];
                        if (frameNode != null && frameNode.Value == null)
                        {
                            return InnerLoadAnimationData(frameNode);
                        }
                        var frame0 = LoadFrame(frameNode);
                        frames.Add(frame0);
                        for (int i = 1; (frameNode = node.Nodes[i.ToString()]) != null; i++)
                        {
                            var frame = LoadFrame(frameNode);
                            frames.Add(frame);
                        }
                        if (node.FindNodeByPath("zigzag").GetValueEx<int>(0) != 0) // zigzag
                        {
                            int frameCount = frames.Count;
                            for (int i = frameCount - 2; i > 0; i--)
                            {
                                frames.Add(frames[i]);
                            }
                        }
                        var repeat = node.Nodes["repeat"].GetValueEx<bool>();
                        return new RepeatableFrameAnimationData(frames) { Repeat = repeat };
                    }
                }
            }
            return null;
        }

        private object InnerLoadAvatarAnimationData(Wz_Node node, string action)
        {
            if (node != null && (node = node.ResolveUol()) != null)
            {
                var frames = new List<Frame>();

                var avatar = new AvatarCanvasManager();

                foreach (var component in node.Nodes)
                {
                    switch (component.Text)
                    {
                        case "skin":
                            var skin = component.GetValueEx<int>(0);
                            avatar.AddBodyFromSkin(skin);
                            break;

                        case "ear":
                            var type = component.GetValueEx<int>(0);
                            avatar.SetEarType(type);
                            break;

                        default:
                            var gearID = component.GetValueEx<int>(0);
                            avatar.AddGear(gearID);
                            break;
                    }
                }

                for (int i = 0; i < avatar.GetActionFrameCount(action + "1"); i++)
                {
                    var frame = avatar.GetTexture2DFrame(action + "1", avatar.GetStandardEmotion(), i, 0, 0, this.GraphicsDevice);
                    frames.Add(frame);
                }

                avatar.ClearCanvas();

                return new RepeatableFrameAnimationData(frames) { Repeat = true };
            }
            return null;
        }

        private Frame LoadFrame(Wz_Node node)
        {
            //处理uol
            while (node?.Value is Wz_Uol uol)
            {
                node = uol.HandleUol(node);
            }
            if (node == null)
            {
                return new Frame();
            }
            //寻找link
            var linkNode = node.GetLinkedSourceNode(PluginManager.FindWz);
            //加载资源
            var atlas = Load<TextureAtlas>(linkNode);
            //读取其他信息
            var frame = new Frame()
            {
                Texture = atlas.Texture,
                AtlasRect = atlas.SrcRect,
                Z = node.Nodes["z"].GetValueEx(0),
                Delay = node.Nodes["delay"].GetValueEx(120),
                Blend = node.Nodes["blend"].GetValueEx(0) != 0,
                Origin = (node.Nodes["origin"]?.Value as Wz_Vector)?.ToPoint() ?? Point.Zero,
                LT = (node.Nodes["lt"]?.Value as Wz_Vector)?.ToPoint() ?? Point.Zero,
                RB = (node.Nodes["rb"]?.Value as Wz_Vector)?.ToPoint() ?? Point.Zero,
            };
            frame.A0 = node.Nodes["a0"].GetValueEx(255);
            frame.A1 = node.Nodes["a1"].GetValueEx(frame.A0);
            return frame;
        }

        private ISpineAnimationData LoadSpineAnimationData(SpineDetectionResult detectionResult)
        {
            if (detectionResult.Success)
            {
                var textureLoader = new SpineTextureLoader(this, detectionResult.SourceNode.ParentNode);
                textureLoader.EnableTextureMissingFallback = true;
                if (detectionResult.Version == SpineVersion.V2)
                {
                    return SpineAnimationDataV2.Create(detectionResult, textureLoader);
                }
                else if (detectionResult.Version == SpineVersion.V4)
                {
                    return SpineAnimationDataV4.Create(detectionResult, textureLoader);
                }
            }
            
            return null;
        }

        private Texture2D CreateEmptyTexture(string path, int width, int height)
        {
            if (!loadedItems.TryGetValue(path, out ResourceHolder holder))
            {
                holder = new ResourceHolder();
                var texture = new Texture2D(this.GraphicsDevice, width, height, false, SurfaceFormat.Alpha8);
                texture.SetData(new byte[width * height]);
                holder.Resource = texture;
                loadedItems[path] = holder;
            }

            //结算计数器
            if (isCounting)
            {
                holder.Count++;
            }

            //特殊处理
            return (Texture2D)holder.Resource;
        }

        private MsCustomSpriteData LoadMsSpriteData(Wz_Node node)
        {
            var textures = new List<MsCustomTexture>();
            // load textures
            for (int i = 0; ; i++)
            {
                Wz_Node textureNode = node.Nodes[i.ToString()];
                if (textureNode == null)
                {
                    break;
                }
                var textureArray = new List<Texture2D>();
                for (int j = 0; ; j++)
                {
                    Wz_Node textureIndexNode = textureNode.Nodes[j.ToString()];
                    if (textureIndexNode == null)
                    {
                        break;
                    }
                    var linkNode = textureIndexNode.GetLinkedSourceNode(PluginManager.FindWz);
                    textureArray.Add(this.Load<Texture2D>(linkNode));
                }
                var addressU = textureNode.Nodes["address_u"].GetValueEx<int>(0);
                var addressV = textureNode.Nodes["address_v"].GetValueEx<int>(0);
                textures.Add(new MsCustomTexture
                {
                    Texture = textureArray.FirstOrDefault(),
                    Textures = textureArray.ToArray(),
                    AddressU = addressU,
                    AddressV = addressV,
                });
            }
            // load shader
            string shaderName = node.Nodes["shader"].GetValueEx<string>(null);
            MsShader shader = null;
            if (shaderName != null)
            {
                Wz_Node shaderNode = node.GetNodeWzImage()?.Node.FindNodeByPath(false, shaderName.Split('/'));
                if (shaderNode != null)
                {
                    shader = this.Load<MsShader>(shaderNode);
                }
            }

            var msSprite = new MsCustomSpriteData()
            {
                Textures = textures.ToArray(),
                Shader = shader,
            };
            return msSprite;
        }

        private MsShader LoadMsShader(Wz_Node node)
        {
            var shader = new MsShader();
            shader.ID = node.Nodes["id"]?.GetValueEx<string>(null);
            if (node.Nodes["constant"] is Wz_Node constantRoot)
            {
                foreach (var constantNode in constantRoot.Nodes)
                {
                    if (constantNode.Nodes.Count > 0) // read as vector
                    {
                        if (constantNode.Nodes["x"]?.Value is float x)
                        {
                            if (constantNode.Nodes["y"]?.Value is float y)
                            {
                                if (constantNode.Nodes["z"]?.Value is float z)
                                {
                                    shader.Constants.Add(constantNode.Text, new MsShaderConstant(x, y, z));
                                }
                                else
                                {
                                    shader.Constants.Add(constantNode.Text, new MsShaderConstant(x, y));
                                }
                            }
                            else
                            {
                                shader.Constants.Add(constantNode.Text, new MsShaderConstant(x));
                            }
                        }
                    }
                    else if (constantNode.Value is float x) // read as scalar
                    {
                        shader.Constants.Add(constantNode.Text, new MsShaderConstant(x));
                    }
                }
            }
            return shader;
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                Unload();
            }
        }

        ~ResourceLoader()
        {
            this.Dispose(false);
        }

        protected class ResourceHolder
        {
            public object Resource { get; set; }
            public int Count { get; set; }
        }

        private class SpineTextureLoader : Spine.TextureLoader, Spine.V2.TextureLoader
        {
            public SpineTextureLoader(ResourceLoader resLoader, Wz_Node topNode)
            {
                this.BaseLoader = resLoader;
                this.TopNode = topNode;
            }

            public ResourceLoader BaseLoader { get; set; }
            public Wz_Node TopNode { get; set; }
            public bool EnableTextureMissingFallback { get; set; }

            public void Load(Spine.AtlasPage page, string path)
            {
                if (this.TryLoadTexture(path, out var texture))
                {
                    page.rendererObject = texture;
                    page.width = texture.Width;
                    page.height = texture.Height;
                }
                else if (this.EnableTextureMissingFallback && page.width > 0 && page.height > 0)
                {
                    page.rendererObject = this.CreateEmptyTexture(path, page.width, page.height);
                }
            }

            public void Load(Spine.V2.AtlasPage page, string path)
            {
                if (this.TryLoadTexture(path, out var texture))
                {
                    page.rendererObject = texture;
                    page.width = texture.Width;
                    page.height = texture.Height;
                }
                else if (this.EnableTextureMissingFallback && page.width > 0 && page.height > 0)
                {
                    page.rendererObject = this.CreateEmptyTexture(path, page.width, page.height);
                }
            }

            public void Unload(object texture)
            {
                //什么都不做
            }

            private bool TryLoadTexture(string path, out Texture2D texture)
            {
                texture = null;
                var frameNode = this.TopNode.FindNodeByPath(path);
                frameNode = frameNode?.ResolveUol();

                if (frameNode?.Value is Wz_Png)
                {
                    var linkNode = frameNode.GetLinkedSourceNode(PluginManager.FindWz);
                    // workaround for KMST 1172, skeleton atlas and other obj may link to the same png node.
                    // TODO: add options to always load into a standalone texture, disable dynamic atlas on this resource, 
                    texture = BaseLoader.Load<TextureAtlas>(linkNode).Texture;
                    return true;
                }
                return false;
            }

            private Texture2D CreateEmptyTexture(string path, int width, int height) => this.BaseLoader.CreateEmptyTexture(path, width, height);
        }
    }
}
