using WzComparerR2.WzLib;
using WzComparerR2.UnityLib.Classic;

namespace WzComparerR2.UnityLib.Wzjs
{
    public sealed class Wzjs_File : Wz_File
    {
        internal Wzjs_File(Wzjs_Structure owner, Wz_Node node, Wz_Type? type = null)
            : base(node, owner.WzStructure, type ?? WzjsTypeMap.GetWzType(node.Text), owner.ReadLock)
        {
            this.Owner = owner;
        }

        public string Version => this.Owner.ClientVersion;

        internal Wzjs_Structure Owner { get; }
        internal ClassicWzSource Source => this.Owner.Source;
    }
}
