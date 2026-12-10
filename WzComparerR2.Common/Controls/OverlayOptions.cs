using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;

namespace WzComparerR2.Controls
{
    public class OverlayOptions
    {
        public OverlayOptions()
        {
            this.Vertices = new List<Point>();
        }

        public OverlayOptions Clone()
        {
            var clone = (OverlayOptions)this.MemberwiseClone();
            clone.Vertices = new List<Point>(this.Vertices);
            return clone;
        }

        public int AniOffset { get; set; }
        public int AniStartIndex {  get; set; }
        public int AniEndIndex { get; set; }
        public int AniStartTime { get; set; }
        public int AniEndTime { get; set; }
        public int PosX { get; set; }
        public int PosY { get; set; }

        public int PngDelay { get; set; }

        public int MoveStartTime { get; set; }
        public bool FullMove { get; set; } = true;
        public int SpeedX { get; set; }
        public int SpeedY { get; set; }
        public int GoX { get; set; }
        public int GoY { get; set; }

        public bool FlipX { get; set; }
        public bool FlipY { get; set; }

        public int Angle { get; set; }
        public int RotationStartTime { get; set; }
        public int RotationSpeed { get; set; }
        public int RotationAmount { get; set; }
        public bool FullRotate { get; set; } = true;

        public int Scale { get; set; } = 100;
        public bool ScaleGradation { get; set; }
        public int ScaleDst { get; set; } = 100;
        public int ScaleStartTime { get; set; }
        public int ScaleEndTime { get; set; }
        public bool FullScale { get; set; } = true;

        public OverlayMaskingType MaskingType { get; set; }
        public bool MaskOutside { get; set; }

        public OverlayOutlineStyle OutlineStyle { get; set; }

        public bool RectAutoArea { get; set; }
        public Point RectLT { get; set; }
        public Point RectRB { get; set; }

        public OverlayShapeType ShapeType { get; set; }
        public int RectRadius { get; set; }

        public Color Color { get; set; }

        public int Alpha { get; set; }
        public bool AlphaGradation { get; set; }
        public int AlphaDst { get; set; }
        public int AlphaStart { get; set; }
        public int AlphaEnd { get; set; }

        public List<Point> Vertices { get; set; }
    }

    public enum OverlayMaskingType
    {
        None = 0,
        Erase,
        Keep
    }

    public enum OverlayOutlineStyle
    {
        Solid = 0,
        Dashed = 1
    }

    public enum OverlayShapeType
    {
        Rectangle = 0,
        Circle = 1,
        Polygon = 2,
    }
}
