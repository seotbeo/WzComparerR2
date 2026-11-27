using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using WzComparerR2.WzLib;

namespace WzComparerR2.MapRender.Patches2
{
    public class FootholdItem : SceneItem
    {
        public int ID { get; set; }
        public int X1 { get; set; }
        public int Y1 { get; set; }
        public int X2 { get; set; }
        public int Y2 { get; set; }
        public int Prev { get; set; }
        public int Next { get; set; }
        public int Piece { get; set; }

        #region for FootholdManager
        public bool IsWall => this.Vertical || this.Reversed;
        public bool LeftWall { get; private set; }
        public bool RightWall { get; private set; }
        public bool Vertical { get; private set; }
        public bool Flat { get; private set; }
        public bool Reversed { get; private set; }
        public float SlopeFactor { get; private set; }
        public float SlopeNormalFactor { get; private set; }
        public Rectangle FootholdArea { get; set; }
        public int GroupIndex { get; set; }
        public int LayerLevel { get; set; }
        public FootholdItem PrevFH { get; set; }
        public FootholdItem NextFH { get; set; }
        #endregion

        public static FootholdItem LoadFromNode(Wz_Node node)
        {
            var item = new FootholdItem()
            {
                X1 = node.Nodes["x1"].GetValueEx(0),
                Y1 = node.Nodes["y1"].GetValueEx(0),
                X2 = node.Nodes["x2"].GetValueEx(0),
                Y2 = node.Nodes["y2"].GetValueEx(0),
                Prev = node.Nodes["prev"].GetValueEx(0),
                Next = node.Nodes["next"].GetValueEx(0),
                Piece = node.Nodes["piece"].GetValueEx(0),
            };
            item.Vertical = item.X1 == item.X2;
            item.Flat = item.Y1 == item.Y2;
            item.Reversed = item.X1 > item.X2;
            if (item.IsWall)
            {
                item.LeftWall = item.Y1 <= item.Y2;
                item.RightWall = item.Y1 >= item.Y2;
            }
            float dx = item.X2 - (float)item.X1;
            float dy = item.Y2 - (float)item.Y1;
            float length = (float)Math.Sqrt(dx * dx + dy * dy);
            item.SlopeFactor = !item.IsWall && length > 0 ? dy / length : 0f;
            item.SlopeNormalFactor = !item.IsWall && length > 0 ? Math.Abs(dx) / length : 1f;
            item.FootholdArea = new Rectangle(Math.Min(item.X1, item.X2), Math.Min(item.Y1, item.Y2), Math.Abs(item.X2 - item.X1), Math.Abs(item.Y2 - item.Y1));
            return item;
        }
    }
}
