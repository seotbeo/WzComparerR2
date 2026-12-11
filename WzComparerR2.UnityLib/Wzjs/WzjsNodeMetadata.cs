using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using WzComparerR2.WzLib;

namespace WzComparerR2.UnityLib.Wzjs
{
    internal sealed class WzjsNodeMetadata
    {
        private static readonly ConditionalWeakTable<Wz_Node, WzjsNodeMetadata> metadata = new ConditionalWeakTable<Wz_Node, WzjsNodeMetadata>();

        private WzjsNodeMetadata(string name, WzjsValue value, string path, int typeTag, int childCount)
        {
            this.Name = name;
            this.Value = value;
            this.Path = path;
            this.TypeTag = typeTag;
            this.ChildCount = childCount;
        }

        public string Name { get; }
        public WzjsValue Value { get; }
        public string Path { get; }
        public int TypeTag { get; }
        public int ChildCount { get; }
        internal int Order { get; set; }

        internal static void Set(Wz_Node node, string name, WzjsValue value, string path, int typeTag, int childCount)
        {
            metadata.Remove(node);
            metadata.Add(node, new WzjsNodeMetadata(name, value, path, typeTag, childCount));
        }

        internal static WzjsNodeMetadata Get(Wz_Node node)
        {
            metadata.TryGetValue(node, out var value);
            return value;
        }
    }

    internal static class WzjsNodeExtensions
    {
        internal static string GetWzjsName(this Wz_Node node) => WzjsNodeMetadata.Get(node)?.Name ?? node.Text;
        internal static WzjsValue GetWzjsValue(this Wz_Node node) => WzjsNodeMetadata.Get(node)?.Value ?? WzjsValue.SubTree;
        internal static int GetWzjsTypeTag(this Wz_Node node) => WzjsNodeMetadata.Get(node)?.TypeTag ?? 0;
        internal static bool IsWzjsCanvas(this Wz_Node node) => WzjsParser.IsCanvasTag(node.GetWzjsTypeTag());
        internal static bool IsWzjsImageCapable(this Wz_Node node) => node.IsWzjsCanvas() || node.GetWzjsTypeTag() == WzjsParser.TypeUol;

        internal static IEnumerable<Wz_Node> GetWzjsChildren(this Wz_Node node)
        {
            return node.Nodes.Where(child => WzjsNodeMetadata.Get(child) != null)
                .OrderBy(child => WzjsNodeMetadata.Get(child).Order);
        }

        internal static Wz_Node FindWzjsChild(this Wz_Node node, string name)
        {
            Wz_Node found = null;
            int order = int.MaxValue;
            foreach (Wz_Node child in node.Nodes)
            {
                var info = WzjsNodeMetadata.Get(child);
                if (info != null && info.Order < order && string.Equals(info.Name, name, StringComparison.Ordinal))
                {
                    found = child;
                    order = info.Order;
                }
            }
            return found;
        }

        internal static Wz_Node FindWzjsNode(this Wz_Node node, string path)
        {
            if (path == null)
            {
                throw new ArgumentNullException(nameof(path));
            }
            foreach (string part in path.Split('/'))
            {
                node = node.FindWzjsChild(part);
                if (node == null)
                    return null;
            }
            return node;
        }
    }
}
