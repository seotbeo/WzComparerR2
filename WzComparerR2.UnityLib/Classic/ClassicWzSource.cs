using System;
using System.Collections.Generic;
using WzComparerR2.UnityLib.Unity;
using WzComparerR2.UnityLib.Wzjs;
using WzComparerR2.WzLib;
using WzComparerR2.UnityLib.Images;

namespace WzComparerR2.UnityLib.Classic
{
    /// <summary>
    /// 開啟的 Classic World 資料集：catalog + bundle 控制代碼 + 已解碼 WZJS 樹的快取。
    /// <para>
    /// 對外公開的邏輯路徑：img 之前是目錄（由索引鍵分組產生），命中索引鍵的那個
    /// 節點是 img，img 之後的段落由 WZJS 樹導航（如
    /// <c>Character/00020116/angry/0/face</c>）。
    /// </para>
    /// <para>
    /// 圖片來源（WZSS / SpriteSheet asset / spriteset）由 <c>unity::texture</c>
    /// 的管線解碼成 PNG；AudioClip 只解析中繼資料，FSB5 → Ogg 轉封裝不在本專案範圍。
    /// </para>
    /// </summary>
    public sealed class ClassicWzSource : IDisposable
    {
        private const int TreeCacheCapacity = 32;

        private readonly List<UnityFsBundle> bundles;
        private readonly object treeCacheLock = new object();
        private readonly Dictionary<string, Wz_Node> treeCache = new Dictionary<string, Wz_Node>(StringComparer.Ordinal);
        private readonly Dictionary<string, Wzjs_Image> registeredImages = new Dictionary<string, Wzjs_Image>(StringComparer.Ordinal);
        private readonly List<string> treeCacheOrder = new List<string>();
        private readonly UnityImageRenderer renderer;

        private ClassicWzSource(ClassicCatalog catalog, List<UnityFsBundle> bundles)
        {
            this.Catalog = catalog;
            this.bundles = bundles;
            this.renderer = new UnityImageRenderer(catalog, bundles, this.GetTree);
        }

        internal object ReadLock { get; } = new object();

        public ClassicCatalog Catalog { get; private set; }

        public IReadOnlyList<UnityFsBundle> Bundles
        {
            get { return this.bundles; }
        }

        public static ClassicWzSource Open(string rootDirectory)
        {
            ClassicCatalog catalog = ClassicCatalog.Build(rootDirectory, out var bundles);
            try
            {
                return new ClassicWzSource(catalog, bundles);
            }
            catch
            {
                foreach (UnityFsBundle bundle in bundles)
                {
                    bundle.Dispose();
                }
                throw;
            }
        }

        public void Dispose()
        {
            lock (this.ReadLock)
            {
                foreach (UnityFsBundle bundle in this.bundles)
                {
                    bundle.Dispose();
                }
            }
        }

        /// <summary>讀取 <see cref="UnityEntryLocation"/> 指向的物件 bytes。</summary>
        public byte[] ReadEntry(UnityEntryLocation location)
        {
            return this.renderer.ReadEntry(location);
        }

        internal WzLib.Wz_Sound CreateSound(string key, WzLib.Wz_Image image)
        {
            UnityEntryLocation location = this.Catalog.Entries[key];
            UnityAudioClipInfo clip = UnityObjectParsers.ParseAudioClip(this.ReadEntry(location), true);
            int duration = (int)Math.Round(clip.Length * 1000);
            return new WzLib.Wz_Sound(0, 0, duration, null, image)
            {
                ExternalChannels = clip.Channels,
                ExternalFrequency = clip.Frequency,
                ExternalSoundType = WzLib.Wz_SoundType.Ogg,
                DataProvider = () =>
                {
                    UnityFsBundle bundle = this.bundles[location.BundleIndex];
                    int node = bundle.FindNode(clip.ResourceNode);
                    if (node < 0)
                        throw new UnityException("오디오 리소스를 찾을 수 없습니다: " + clip.ResourceNode);
                    if (clip.ResourceSize <= 0 || clip.ResourceSize > int.MaxValue)
                        throw new UnityException("오디오 리소스 크기가 유효하지 않습니다: " + clip.ResourceSize);

                    byte[] fsb = bundle.ReadNodeRange(node, checked((long)clip.ResourceOffset), (int)clip.ResourceSize);
                    return Audio.Fsb5ToOgg.ToOgg(fsb);
                },
            };
        }

        /// <summary>讀 TextAsset（class 49）：直接回傳 JSON 明文。</summary>
        public UnityTextAsset ReadTextAsset(string imageKey)
        {
            UnityEntryLocation location;
            if (!this.Catalog.Entries.TryGetValue(imageKey, out location))
            {
                throw new ClassicAssetException("경로가 없거나 해석할 수 없습니다: " + imageKey);
            }
            byte[] data = this.ReadEntry(location);
            return UnityObjectParsers.ParseTextAsset(data, true);
        }

        /// <summary>取 canvas 或 uol 節點的圖片（PNG bytes）。查無圖時回 null。</summary>
        public byte[] GetImage(string path, string region = null)
        {
            lock (this.ReadLock)
            {
                return this.renderer.GetImage(path, region);
            }
        }

        /// <summary>精確 frame 無法解出時的整頁 atlas 預覽（PNG bytes）。</summary>
        internal byte[] RenderPrefabTexture(UnityEntryLocation location) => this.renderer.RenderAtlasPage(location);
        internal byte[] RenderPrefabSprite(UnityEntryLocation sprite, UnityEntryLocation texture)
            => this.renderer.RenderSetSprite(new Images.UnitySetSpriteEntry(sprite, texture));

        internal int GetSheetAtlasPageCount(string sheetKey) => this.renderer.GetSheetAtlasPageCount(sheetKey);

        internal byte[] GetSheetAtlas(string sheetKey, int page) => this.renderer.GetSheetAtlas(sheetKey, page);

        /// <summary>解碼（或從快取取）一個 img 的 WZJS 樹。</summary>
        public Wz_Node GetTree(string imageKey)
        {
            lock (this.ReadLock)
            {
                if (imageKey == null)
                {
                    throw new ArgumentNullException(nameof(imageKey));
                }
                Wzjs_Image image;
                lock (this.treeCacheLock)
                {
                    this.registeredImages.TryGetValue(imageKey, out image);
                }
                if (image != null)
                {
                    if (!image.TryExtract(out var error))
                    {
                        throw new ClassicAssetException("WZJS 추출 실패: " + imageKey, error);
                    }
                    return image.Node;
                }
                lock (this.treeCacheLock)
                {
                    Wz_Node cached;
                    if (this.treeCache.TryGetValue(imageKey, out cached))
                    {
                        this.treeCacheOrder.Remove(imageKey);
                        this.treeCacheOrder.Add(imageKey);
                        return cached;
                    }
                }

                Wz_Node tree = this.ReadTree(imageKey);

                lock (this.treeCacheLock)
                {
                    Wz_Node existing;
                    if (this.treeCache.TryGetValue(imageKey, out existing))
                    {
                        return existing;
                    }
                    if (this.treeCacheOrder.Count >= TreeCacheCapacity)
                    {
                        string evict = this.treeCacheOrder[0];
                        this.treeCacheOrder.RemoveAt(0);
                        this.treeCache.Remove(evict);
                    }
                    this.treeCacheOrder.Add(imageKey);
                    this.treeCache[imageKey] = tree;
                }
                return tree;
            }
        }

        internal void RegisterImage(Wzjs_Image image)
        {
            if (!this.Catalog.Entries.TryGetValue(image.CatalogKey, out var location)
                || location.ClassId != UnityClassIds.MonoBehaviour)
                return;

            lock (this.treeCacheLock)
            {
                this.registeredImages[image.CatalogKey] = image;
                this.treeCache.Remove(image.CatalogKey);
                this.treeCacheOrder.Remove(image.CatalogKey);
            }
        }

        internal void PopulateTree(Wz_Node target, string imageKey)
        {
            this.ReadTree(imageKey, target);
        }

        private UnityCanvas CreateCanvas(string path)
        {
            var canvas = new UnityCanvas(this, path);
            foreach (string region in this.renderer.GetImageRegions(path))
            {
                string label = string.Equals(region, "COMMON", StringComparison.OrdinalIgnoreCase) ? "Common" : region;
                canvas.AddVariant(label, new UnityCanvas(this, path, () => this.GetImage(path, region)));
            }
            return canvas;
        }

        private Wz_Node ReadTree(string imageKey, Wz_Node target = null)
        {
            UnityEntryLocation location;
            if (!this.Catalog.Entries.TryGetValue(imageKey, out location))
            {
                throw new ClassicAssetException("경로가 없거나 해석할 수 없습니다: " + imageKey);
            }
            if (location.ClassId != UnityClassIds.MonoBehaviour)
            {
                throw new ClassicAssetException(string.Format(
                    "{0} 不是 WZJS（class {1}），無法展開", imageKey, location.ClassId));
            }

            byte[] payload = this.ReadEntry(location);
            UnityMonoBehaviourInfo mono = UnityObjectParsers.ParseMonoBehaviour(payload, true);
            if (mono.HeaderLength > payload.Length)
            {
                throw new UnityException("MonoBehaviour Header 범위 초과: " + imageKey);
            }
            byte[] wzjsPayload = new byte[payload.Length - mono.HeaderLength];
            Buffer.BlockCopy(payload, mono.HeaderLength, wzjsPayload, 0, wzjsPayload.Length);
            return WzjsParser.Parse(wzjsPayload, path => this.CreateCanvas(
                path.Length == 0 ? imageKey : imageKey + "/" + path), target);
        }
    }
}
