using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using WzComparerR2.UnityLib.Images;
using WzComparerR2.UnityLib.Unity;

namespace WzComparerR2.UnityLib.Classic
{
    /// <summary>catalog 內一個 bundle 的識別資料。</summary>
    public sealed class ClassicBundleMeta
    {
        public ClassicBundleMeta(string name, long size, long lastWriteTicks)
        {
            this.Name = name;
            this.Size = size;
            this.LastWriteTicks = lastWriteTicks;
        }

        /// <summary>bundle 檔名（去副檔名）。</summary>
        public string Name { get; private set; }

        public long Size { get; private set; }

        public long LastWriteTicks { get; private set; }
    }

    /// <summary>
    /// 資產索引：bundle → 邏輯路徑 → 物件位置。
    /// <para>
    /// 路徑協定：container 路徑
    /// <c>Assets/WzAssets/Json/Character/00002000.wzjson</c> → 索引鍵
    /// <c>Character/00002000</c>（去前綴、去副檔名）。樹上前幾段是「目錄」，
    /// 命中索引鍵的那個節點是「img」，img 之後的段落由 WZJS 樹導航
    /// （如 <c>Character/00020116/angry/0/face</c>）。
    /// </para>
    /// <para>
    /// 索引在 <see cref="Build"/> 時重建（與參考實作同樣掃描每個 bundle 的
    /// AssetBundle container）；磁碟快取尚未實作。
    /// </para>
    /// </summary>
    public sealed class ClassicCatalog
    {
        public const int CurrentVersion = 7;

        private const string JsonPrefix = "assets/wzassets/json/";
        private const string SoundPrefix = "assets/wzdata/sound/";
        private static readonly string[] SoundSuffixes = new[] { ".mp3", ".wav" };

        private ClassicCatalog(string rootPath)
        {
            this.RootPath = rootPath;
            this.Bundles = new List<ClassicBundleMeta>();
            this.Entries = new SortedDictionary<string, UnityEntryLocation>(StringComparer.Ordinal);
            this.Image = new UnityImageIndex();
        }

        public string RootPath { get; private set; }

        public List<ClassicBundleMeta> Bundles { get; private set; }

        /// <summary>邏輯路徑（如 <c>Character/00002000</c>）→ 物件位置。</summary>
        public SortedDictionary<string, UnityEntryLocation> Entries { get; private set; }
        internal SortedDictionary<string, UnityPrefab> Prefabs { get; } = new SortedDictionary<string, UnityPrefab>(StringComparer.Ordinal);

        public UnityImageIndex Image { get; private set; }

        /// <summary>掃描目錄下所有 .bundle，用每個 AssetBundle 物件的 m_Container 建索引。</summary>
        internal static ClassicCatalog Build(string rootDirectory, out List<UnityFsBundle> bundles)
        {
            if (rootDirectory == null)
            {
                throw new ArgumentNullException(nameof(rootDirectory));
            }
            if (!Directory.Exists(rootDirectory))
            {
                throw new DirectoryNotFoundException("데이터 폴더가 없습니다: " + rootDirectory);
            }

            List<string> files = new List<string>();
            foreach (string path in Directory.GetFiles(rootDirectory))
            {
                if (string.Equals(Path.GetExtension(path), ".bundle", StringComparison.OrdinalIgnoreCase))
                {
                    files.Add(path);
                }
            }
            files.Sort(StringComparer.Ordinal);

            ClassicCatalog catalog = new ClassicCatalog(rootDirectory);
            foreach (string path in files)
            {
                FileInfo info = new FileInfo(path);
                catalog.Bundles.Add(new ClassicBundleMeta(
                    Path.GetFileNameWithoutExtension(path), info.Length, info.LastWriteTimeUtc.Ticks));
            }

            bundles = new List<UnityFsBundle>(files.Count);
            catalog.indexingBundles = bundles;
            try
            {
                foreach (string path in files)
                {
                    bundles.Add(UnityFsBundle.Open(path));
                }
                for (int bundleIndex = 0; bundleIndex < bundles.Count; bundleIndex++)
                {
                    UnityFsBundle bundle = bundles[bundleIndex];
                    catalog.IndexBundle(bundle, bundleIndex, catalog.Bundles[bundleIndex].Name);
                    bundle.ClearBlockCache();
                }
                return catalog;
            }
            catch
            {
                foreach (UnityFsBundle bundle in bundles)
                {
                    bundle.Dispose();
                }
                throw;
            }
            finally
            {
                foreach (UnityFsBundle bundle in bundles)
                {
                    bundle.ClearBlockCache();
                }
                catalog.indexingBundles = null;
                catalog.serializedFilesByName = null;
                catalog.externalMetadata.Clear();
            }
        }

        public static string ResolveBundleDirectory(string rootDirectory)
        {
            if (rootDirectory == null)
            {
                throw new ArgumentNullException(nameof(rootDirectory));
            }
            rootDirectory = new DirectoryInfo(rootDirectory).FullName;
            if (HasBundles(rootDirectory))
            {
                return rootDirectory;
            }

            List<string> candidates = new List<string>();
            // クライアント直下・StreamingAssets・aa のいずれを選んでも開けるようにします。
            List<string> aaDirectories = new List<string>();
            aaDirectories.Add(rootDirectory);
            aaDirectories.Add(Path.Combine(rootDirectory, "StreamingAssets", "aa"));
            aaDirectories.Add(Path.Combine(rootDirectory, "aa"));
            aaDirectories.Add(Path.Combine(rootDirectory, "StreamingAssets"));

            foreach (string dataDirectory in SafeGetDirectories(rootDirectory))
            {
                if (dataDirectory.EndsWith("_Data", StringComparison.OrdinalIgnoreCase))
                    aaDirectories.Add(Path.Combine(dataDirectory, "StreamingAssets", "aa"));
            }

            foreach (string aaDirectory in aaDirectories)
            {
                // Addressables の 2 つの配置（リモートカタログ w / ローカル StandaloneWindows64）。
                candidates.Add(Path.Combine(aaDirectory, "w"));
                string buildTarget = ReadBuildTarget(Path.Combine(aaDirectory, "settings.json"));
                if (buildTarget != null)
                {
                    candidates.Add(Path.Combine(aaDirectory, buildTarget));
                }
                candidates.Add(Path.Combine(aaDirectory, "StandaloneWindows64"));

                // aa 直下のサブディレクトリも順に確認します。
                candidates.AddRange(SafeGetDirectories(aaDirectory));
                candidates.Add(aaDirectory);
            }

            // クライアント直下のサブディレクトリも確認します。
            candidates.AddRange(SafeGetDirectories(rootDirectory));

            foreach (string candidate in candidates)
            {
                if (Directory.Exists(candidate) && HasBundles(candidate))
                {
                    return candidate;
                }
            }

            throw new ClassicAssetException(
                "AssetBundle (.bundle) が見つかりません: " + rootDirectory + "\r\n"
                + "クライアントの StreamingAssets/aa フォルダー、または bundle が入っているサブフォルダーを選択してください。");
        }

        private static bool HasBundles(string directory)
        {
            return Directory.Exists(directory)
                && Directory.GetFiles(directory, "*.bundle").Length > 0;
        }

        private static IEnumerable<string> SafeGetDirectories(string directory)
        {
            try
            {
                return Directory.Exists(directory)
                    ? Directory.GetDirectories(directory)
                    : Enumerable.Empty<string>();
            }
            catch (IOException)
            {
                return Enumerable.Empty<string>();
            }
        }

        /// <summary>aa/settings.json からビルドターゲット名（例: <c>StandaloneWindows64</c>）を読みます。</summary>
        private static string ReadBuildTarget(string settingsPath)
        {
            try
            {
                if (!File.Exists(settingsPath))
                {
                    return null;
                }
                string text = File.ReadAllText(settingsPath);
                Match match = Regex.Match(text, "\"m_BuildTarget\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.CultureInvariant);
                return match.Success ? match.Groups[1].Value : null;
            }
            catch (IOException)
            {
                return null;
            }
        }

        /// <summary>把 path 拆成 (img_key, img 內部路徑)；找不到任何 img 前綴回 false。</summary>
        public bool TrySplitImagePrefix(string path, out string imageKey, out string inner)
        {
            imageKey = null;
            inner = null;
            if (path == null)
            {
                return false;
            }
            string current = path;
            while (true)
            {
                if (this.Entries.ContainsKey(current))
                {
                    imageKey = current;
                    string rest = path.Substring(current.Length);
                    if (rest.StartsWith("/", StringComparison.Ordinal))
                    {
                        rest = rest.Substring(1);
                    }
                    inner = rest;
                    return true;
                }
                int slash = current.LastIndexOf('/');
                if (slash < 0)
                {
                    return false;
                }
                current = current.Substring(0, slash);
            }
        }

        /// <summary>把 container 路徑正規化成索引鍵；不屬於 json / 聲音資產的回 null。</summary>
        public static string NormalizeContainerPath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }
            string lower = path.ToLowerInvariant();
            if (lower.StartsWith(JsonPrefix, StringComparison.Ordinal))
            {
                string stripped = path.Substring(JsonPrefix.Length);
                if (lower.EndsWith(".wzjson", StringComparison.Ordinal))
                {
                    return stripped.Substring(0, stripped.Length - ".wzjson".Length);
                }
                if (lower.EndsWith(".json", StringComparison.Ordinal))
                {
                    return stripped.Substring(0, stripped.Length - ".json".Length);
                }
                return null;
            }
            if (lower.StartsWith(SoundPrefix, StringComparison.Ordinal))
            {
                foreach (string suffix in SoundSuffixes)
                {
                    if (lower.EndsWith(suffix, StringComparison.Ordinal))
                    {
                        string stripped = path.Substring(SoundPrefix.Length);
                        return "Sound/" + stripped.Substring(0, stripped.Length - suffix.Length);
                    }
                }
            }
            return null;
        }

        private IReadOnlyList<UnityFsBundle> indexingBundles;
        private Dictionary<string, UnityEntryLocation> serializedFilesByName;
        private readonly Dictionary<string, UnitySerializedFile> externalMetadata =
            new Dictionary<string, UnitySerializedFile>(StringComparer.OrdinalIgnoreCase);

        private UnityFsBundle GetBundle(int index) => this.indexingBundles[index];

        private UnitySerializedFile FindExternalFile(UnitySerializedFile source, int fileId, out UnityEntryLocation fileLocation)
        {
            fileLocation = null;
            if (fileId <= 0 || fileId > source.Externals.Count)
                return null;

            string name = Path.GetFileName(source.Externals[fileId - 1].PathName);
            if (string.IsNullOrEmpty(name))
                return null;

            if (this.serializedFilesByName == null)
            {
                this.serializedFilesByName = new Dictionary<string, UnityEntryLocation>(StringComparer.OrdinalIgnoreCase);
                for (int index = 0; index < this.Bundles.Count; index++)
                {
                    var bundle = this.GetBundle(index);
                    for (int node = 0; node < bundle.Nodes.Count; node++)
                    {
                        var entry = bundle.Nodes[node];
                        if (!entry.IsSerializedFile)
                            continue;
                        if (this.serializedFilesByName.ContainsKey(entry.Name))
                        {
                            this.serializedFilesByName[entry.Name] = null;
                        }
                        else
                        {
                            this.serializedFilesByName.Add(entry.Name, new UnityEntryLocation(index, node, 0, 0, 0));
                        }
                    }
                }
            }
            if (!this.serializedFilesByName.TryGetValue(name, out fileLocation) || fileLocation == null)
                return null;

            if (!this.externalMetadata.TryGetValue(name, out var metadata))
            {
                try
                {
                    var bundle = this.GetBundle(fileLocation.BundleIndex);
                    byte[] header = bundle.ReadNodeRange(fileLocation.NodeIndex, 0, UnitySerializedFile.HeaderSize);
                    int length = UnitySerializedFile.GetMetadataLength(header);
                    metadata = UnitySerializedFile.Parse(bundle.ReadNodeRange(fileLocation.NodeIndex, 0, length));
                }
                catch (Exception ex) when (ex is UnityException || ex is ArgumentException || ex is OverflowException)
                {
                    metadata = null;
                }
                this.externalMetadata.Add(name, metadata);
            }
            return metadata;
        }

        private UnityEntryLocation ResolveExternal(UnitySerializedFile source, UnityPPtr pointer, out UnitySerializedFile target)
        {
            target = null;
            if (pointer.PathId == 0)
                return null;
            target = this.FindExternalFile(source, pointer.FileId, out var file);
            var obj = target?.Objects.FirstOrDefault(candidate => candidate.PathId == pointer.PathId);
            return obj == null ? null : new UnityEntryLocation(
                file.BundleIndex, file.NodeIndex, target.DataOffset + obj.ByteStart, obj.ByteSize, obj.ClassId);
        }

        internal delegate UnityEntryLocation ExternalResolver(
            UnitySerializedFile source, UnityPPtr pointer, out UnitySerializedFile target);

        private void IndexBundle(UnityFsBundle bundle, int bundleIndex, string bundleStem)
        {
            IReadOnlyList<UnityFsBundle.BundleNode> nodes = bundle.Nodes;
            for (int nodeIndex = 0; nodeIndex < nodes.Count; nodeIndex++)
            {
                if (!nodes[nodeIndex].IsSerializedFile)
                {
                    continue;
                }

                byte[] head;
                int metadataLength;
                try
                {
                    head = bundle.ReadNodeRange(nodeIndex, 0, UnitySerializedFile.HeaderSize);
                    metadataLength = UnitySerializedFile.GetMetadataLength(head);
                }
                catch (Exception ex) when (ex is UnityException || ex is ArgumentException || ex is OverflowException)
                {
                    continue;
                }

                UnitySerializedFile serializedFile;
                try
                {
                    head = bundle.ReadNodeRange(nodeIndex, 0, metadataLength);
                    serializedFile = UnitySerializedFile.Parse(head);
                }
                catch (Exception ex) when (ex is UnityException || ex is ArgumentException || ex is OverflowException)
                {
                    continue;
                }

                Dictionary<long, UnityObjectInfo> objectsByPathId =
                    new Dictionary<long, UnityObjectInfo>(serializedFile.Objects.Count);
                foreach (UnityObjectInfo obj in serializedFile.Objects)
                {
                    objectsByPathId[obj.PathId] = obj;
                }

                foreach (UnityObjectInfo assetBundleObject in serializedFile.ObjectsByClass(UnityClassIds.AssetBundle))
                {
                    long objectOffset = serializedFile.DataOffset + assetBundleObject.ByteStart;
                    if (objectOffset < serializedFile.DataOffset || assetBundleObject.ByteSize > int.MaxValue)
                    {
                        throw new UnityException(string.Format(
                            "AssetBundle 객체 offset 오류: bundle={0}, node={1}", bundleStem, nodeIndex));
                    }

                    UnityAssetBundleInfo assetBundle;
                    try
                    {
                        byte[] data = bundle.ReadNodeRange(
                            nodeIndex, objectOffset, (int)assetBundleObject.ByteSize);
                        assetBundle = UnityObjectParsers.ParseAssetBundle(data, serializedFile.IsLittleEndian);
                    }
                    catch (UnityException ex)
                    {
                        throw new UnityException(string.Format(
                            "AssetBundle 객체 해석 실패: bundle={0}, node={1}: {2}",
                            bundleStem, nodeIndex, ex.Message), ex);
                    }

                    this.Image.CollectFromContainer(
                        bundle, bundleIndex, bundleStem, nodeIndex,
                        serializedFile, assetBundle.Container, objectsByPathId, this.ResolveExternal, this.GetBundle);

                    foreach (UnityContainerEntry containerEntry in assetBundle.Container)
                    {
                        if (containerEntry.Path.StartsWith("Assets/Prefabs/", StringComparison.OrdinalIgnoreCase)
                            && containerEntry.Path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)
                            && containerEntry.Asset.FileId == 0
                            && objectsByPathId.TryGetValue(containerEntry.Asset.PathId, out var prefabRoot)
                            && prefabRoot.ClassId == 1)
                        {
                            string prefabPath = containerEntry.Path.Substring("Assets/Prefabs/".Length);
                            this.Prefabs[prefabPath] = new UnityPrefab(bundleIndex, nodeIndex, serializedFile,
                                objectsByPathId, prefabRoot.PathId);
                        }

                        string key = NormalizeContainerPath(containerEntry.Path);
                        if (key == null)
                        {
                            continue;
                        }
                        if (containerEntry.Asset.FileId != 0)
                        {
                            continue; // 外部參照不在此 bundle，略過
                        }
                        UnityObjectInfo obj;
                        if (!objectsByPathId.TryGetValue(containerEntry.Asset.PathId, out obj))
                        {
                            continue;
                        }
                        long absolute = serializedFile.DataOffset + obj.ByteStart;
                        if (absolute < serializedFile.DataOffset)
                        {
                            continue;
                        }
                        this.Entries[key] = new UnityEntryLocation(
                            bundleIndex, nodeIndex, absolute, obj.ByteSize, obj.ClassId);
                    }
                }
            }
        }
    }
}
