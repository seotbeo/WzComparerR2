using System;
using System.Collections.Generic;
using System.Linq;
using WzComparerR2.UnityLib.Unity;
using WzComparerR2.WzLib;
using WzComparerR2.UnityLib.Classic;

namespace WzComparerR2.UnityLib.Wzjs
{
    /// <summary>
    /// Unity 資產樹 → WzComparerR2 <see cref="Wz_Node"/> 的橋接。
    /// </summary>
    public static class WzjsNodeBuilder
    {
        public const string SpriteSheetNodeName = "_SpriteSheet";
        public const string SpriteSetNodeName = "_SpriteSet";
        public const string PrefabNodeName = "_Prefab";
        public const string TextureNodeName = "_Texture2D";

        internal static Wz_Node Build(Wzjs_Structure owner)
        {
            if (owner == null)
            {
                throw new ArgumentNullException(nameof(owner));
            }
            ClassicWzSource source = owner.Source;
            Wz_Node root = new Wz_Node(nameof(Wz_Type.Base));
            Dictionary<string, Wz_Node> nodes = new Dictionary<string, Wz_Node>(StringComparer.Ordinal);
            nodes[string.Empty] = root;

            foreach (KeyValuePair<string, UnityEntryLocation> entry in source.Catalog.Entries)
            {
                if (entry.Value.ClassId == UnityClassIds.AudioClip)
                {
                    int separator = entry.Key.IndexOf('/', "Sound/".Length);
                    if (entry.Key.StartsWith("Sound/", StringComparison.OrdinalIgnoreCase) && separator >= 0
                        && owner.SoundImages.ContainsKey(entry.Key.Substring(0, separator)))
                        continue;
                }

                bool isImageEntry = entry.Value.ClassId == UnityClassIds.MonoBehaviour
                    || entry.Value.ClassId == UnityClassIds.TextAsset;
                string[] segments = entry.Key.Split('/');
                string currentPath = string.Empty;
                Wz_Node current = root;
                Wzjs_File categoryFile = null;
                for (int i = 0; i < segments.Length; i++)
                {
                    string name = segments[i];
                    if (i == segments.Length - 1 && isImageEntry
                        && !name.EndsWith(".img", StringComparison.OrdinalIgnoreCase))
                    {
                        name += ".img";
                    }
                    currentPath = currentPath.Length == 0 ? name : currentPath + "/" + name;
                    Wz_Node child;
                    if (!nodes.TryGetValue(currentPath, out child))
                    {
                        child = current.Nodes.Add(name);
                        nodes[currentPath] = child;
                    }
                    current = child;
                    if (i == 0 && (segments.Length > 1 || !isImageEntry))
                    {
                        categoryFile = owner.GetOrAddFile(child);
                    }
                }

                if (isImageEntry)
                {
                    current.Value = new Wzjs_Image(owner, categoryFile, current, entry.Key, checked((int)entry.Value.ByteSize));
                    continue;
                }

                if (entry.Value.ClassId == UnityClassIds.AudioClip)
                {
                    try
                    {
                        current.Value = source.CreateSound(entry.Key, null);
                    }
                    catch (Exception ex) when (ex is UnityException || ex is ClassicAssetException)
                    {
                        current.Value = null;
                    }
                }
            }
            foreach (var file in source.Catalog.Prefabs.Values.GroupBy(prefab => prefab.SerializedFile))
            {
                file.First().AppendImageAssets(root, source);
            }

            foreach (var prefab in source.Catalog.Prefabs)
            {
                Wz_Node node = root.Nodes[PrefabNodeName] ?? root.Nodes.Add(PrefabNodeName);
                foreach (string part in prefab.Key.Split('/'))
                {
                    node = node.Nodes[part] ?? node.Nodes.Add(part);
                }

                node.Value = new Wzjs_Image(owner, null, node, prefab.Key, 0) { Prefab = prefab.Value };
            }

            foreach (string key in owner.SoundImages.Keys)
            {
                string[] parts = key.Split('/');
                Wz_Node category = root.Nodes[parts[0]] ?? root.Nodes.Add(parts[0]);
                string name = parts[1].EndsWith(".img", StringComparison.OrdinalIgnoreCase)
                    ? parts[1] : parts[1] + ".img";
                Wz_Node image = category.Nodes[name] ?? category.Nodes.Add(name);
                image.Value = new Wzjs_Image(owner, owner.GetOrAddFile(category), image, key, 0);
            }

            foreach (var sheet in source.Catalog.Image.SheetsByPath.OrderBy(sheet => sheet.Key, StringComparer.Ordinal))
            {
                string[] parts = sheet.Key.Split('/');
                if (!sheet.Value.Values.Any(entry => entry.IndexLocation != null))
                {
                    continue;
                }

                Wz_Node category = parts.Length == 1 ? root : root.Nodes[parts[0]];
                if (category != root && !(category?.Value is Wzjs_File))
                {
                    continue;
                }

                foreach (var variant in sheet.Value.OrderBy(variant => variant.Key, StringComparer.Ordinal))
                {
                    if (variant.Value.IndexLocation == null || variant.Value.AtlasPages.Count == 0)
                        continue;

                    string folderName = SpriteSheetNodeName;
                    Wz_Node node = category.Nodes[folderName] ?? category.Nodes.Add(folderName);
                    for (int i = category == root ? 0 : 1; i < parts.Length; i++)
                    {
                        node = node.Nodes[parts[i]] ?? node.Nodes.Add(parts[i]);
                    }

                    string region = variant.Key == "COMMON" ? "Common" : variant.Key;
                    if (!(node.Value is UnityCanvas canvas))
                    {
                        node.Value = canvas = new UnityCanvas(source, sheet.Key);
                    }
                    canvas.AddVariant(region, new UnityCanvas(source, sheet.Key + "/" + region, variant.Value));
                }
            }

            foreach (var asset in source.Catalog.Image.SetAssets.OrderBy(asset => asset.Key, StringComparer.Ordinal))
            {
                string[] parts = asset.Key.Split('/');
                int categoryIndex = root.Nodes[parts[0]]?.Value is Wzjs_File ? 0 : 1;
                if (parts.Length <= categoryIndex + 1
                    || !(root.Nodes[parts[categoryIndex]]?.Value is Wzjs_File file))
                {
                    continue;
                }

                var texturePages = asset.Value.OrderBy(sprite => sprite.Key, StringComparer.Ordinal)
                    .Select(sprite => sprite.Value.TextureLocation)
                    .Where(location => location != null)
                    .GroupBy(location => new { location.BundleIndex, location.NodeIndex, location.AbsoluteOffset })
                    .Select(textureGroup => textureGroup.First()).ToArray();
                if (texturePages.Length > 0)
                {
                    Wz_Node setNode = file.Node.Nodes[SpriteSetNodeName] ?? file.Node.Nodes.Add(SpriteSetNodeName);
                    if (categoryIndex == 1)
                    {
                        setNode = setNode.Nodes[parts[0]] ?? setNode.Nodes.Add(parts[0]);
                    }
                    foreach (string part in parts.Skip(categoryIndex + 1))
                    {
                        setNode = setNode.Nodes[part] ?? setNode.Nodes.Add(part);
                    }
                    setNode.Value = new UnityCanvas(source, asset.Key, texturePages);
                }

                string group = parts[categoryIndex + 1];
                string imageKey = parts[categoryIndex] + "/" + group;
                string imageName = group.EndsWith(".img", StringComparison.OrdinalIgnoreCase)
                    ? group : group + ".img";
                Wz_Node imageNode = file.Node.Nodes[imageName] ?? file.Node.Nodes.Add(imageName);
                var image = imageNode.Value as Wzjs_Image;
                if (image == null)
                {
                    image = new Wzjs_Image(owner, file, imageNode, imageKey, 0);
                    imageNode.Value = image;
                }

                var relativeParts = parts.Skip(categoryIndex + 2).ToList();

                foreach (string sprite in asset.Value.Keys.OrderBy(key => key, StringComparer.Ordinal))
                {
                    string spritePath = sprite.Length == 0 ? asset.Key : asset.Key + "/" + sprite;
                    string relative = string.Join("/", relativeParts.Concat(
                        sprite.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries)));
                    image.AddSprite(relative, spritePath, asset.Value[sprite].Origin, asset.Value[sprite].Delay,
                        categoryIndex == 1 ? parts[0] : null);
                }
            }
            var categories = new[] { root }.Concat(root.Nodes.Where(node => node.Value is Wzjs_File)).ToArray();
            foreach (Wz_Node category in categories)
            {
                foreach (string name in new[] { SpriteSheetNodeName, SpriteSetNodeName })
                {
                    Wz_Node folder = category.Nodes[name];
                    if (folder == null)
                    {
                        continue;
                    }
                    string key = category == root ? name : category.Text + "/" + name;
                    Wzjs_Image.CreateAssetImage(owner, category.Value as Wzjs_File, folder, key);
                }
            }
            Wz_Node textures = root.Nodes[PrefabNodeName]?.Nodes[TextureNodeName];
            if (textures != null)
            {
                Wzjs_Image.CreateAssetImage(owner, null, textures, PrefabNodeName + "/" + TextureNodeName);
            }
            return root;
        }

        /// <summary>
        /// 把某個 catalog 資產的內容（WZJS 子樹或 JSON 屬性）附加到
        /// <paramref name="target"/> 底下。
        /// </summary>
        public static void AppendEntryContents(Wz_Node target, ClassicWzSource source, string imageKey)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }
            UnityEntryLocation location;
            if (!source.Catalog.Entries.TryGetValue(imageKey, out location))
            {
                return;
            }
            switch (location.ClassId)
            {
                case UnityClassIds.TextAsset:
                    UnityJson.Populate(target, source.ReadTextAsset(imageKey).Script);
                    break;

                case UnityClassIds.MonoBehaviour:
                    source.PopulateTree(target, imageKey);
                    break;
            }
        }
    }
}
