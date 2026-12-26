using Microsoft.Xna.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WzComparerR2.MapRender.Patches2;

namespace WzComparerR2.MapRender
{
    public class FootholdManager
    {
        public List<FootholdGroup>[] FootholdGroups { get; set; } = Enumerable.Range(0, 8).Select(_ => new List<FootholdGroup>()).ToArray();
        public List<FootholdGroup> AllFootholdGroups { get; set; } = new();
        public Dictionary<int, FootholdGroup> AllFootholdGroupsByID { get; set; } = new();
        public Dictionary<int, FootholdItem> AllFootholdByID { get; set; } = new();
        public Rectangle Area { get; set; } = Rectangle.Empty;

        public void Build()
        {
            AllFootholdGroups = FootholdGroups.SelectMany(g => g).ToList();
            AllFootholdGroupsByID = AllFootholdGroups.ToDictionary(g => g.Index);
            AllFootholdByID.Clear();
            foreach (var fh in AllFootholdGroups.SelectMany(g => g.Footholds))
            {
                AllFootholdByID[fh.ID] = fh;
            }

            for (int i = 0; i <= 7; i++)
            {
                Dictionary<int, FootholdItem> fhRef = new();
                foreach (var fh in FootholdGroups[i].SelectMany(g => g.Footholds))
                {
                    fhRef[fh.ID] = fh;
                }
                foreach (var group in FootholdGroups[i])
                {
                    group.Build(fhRef, AllFootholdByID);
                }
            }
        }

        public void Add(FootholdGroup item, int layer)
        {
            FootholdGroups[layer].Add(item);
            if (this.Area == Rectangle.Empty)
            {
                this.Area = item.GroupArea;
            }
            else this.Area = Rectangle.Union(this.Area, item.GroupArea);
        }

        public int GetGroupIndexByFootholdIndex(int index)
        {
            if (GetFootholdByID(index, out var fh)) return GetGroupIndexByFoothold(fh);
            return -1;
        }

        public int GetGroupIndexByFoothold(FootholdItem item)
        {
            return item?.GroupIndex ?? -1;
        }

        public FootholdGroup GetGroupByIndex(int index)
        {
            AllFootholdGroupsByID.TryGetValue(index, out FootholdGroup group);
            return group;
        }

        public int GetLayerByFoothold(FootholdItem item)
        {
            return item?.LayerLevel ?? -1;
        }

        public bool GetFootholdByID(int index, out FootholdItem fh)
        {
            return AllFootholdByID.TryGetValue(index, out fh);
        }

        public bool TryGetY(FootholdGroup group, int x, out int y)
        {
            y = group.GroupArea.Bottom;
            if (x < group.GroupArea.Left || x > group.GroupArea.Right)
                return false;

            var fh = group.Footholds.FirstOrDefault(fh => fh.X1 <= x && fh.X2 >= x);
            if (fh != null)
            {
                y = (int)GetYOnFoothold(fh, x);
                return true;
            }
            return false;
        }

        public float GetYOnFoothold(FootholdItem fh, float x)
        {
            if (!fh.Vertical)
            {
                float dx = fh.X2 - fh.X1;
                float t = (x - fh.X1) / dx;
                return fh.Y1 + (fh.Y2 - fh.Y1) * t;
            }
            return Math.Min(fh.Y1, fh.Y2);
        }

        public FootholdItem FindNearestFoothold(int x, int y, int threshold = 20)
        {
            FootholdItem selectedBelow = null;
            FootholdItem selectedUpper = null;
            FootholdItem finalSelected = null;
            var belowY = float.MaxValue;
            var upperY = float.MinValue;
            foreach (var group in this.AllFootholdGroups.Where(g => x >= g.GroupArea.Left && x <= g.GroupArea.Right))
            {
                foreach (var fh in group.Footholds.Where(fh => !fh.IsWall && x >= fh.FootholdArea.Left && x <= fh.FootholdArea.Right).Select(fh =>
                {
                    return new
                    {
                        Foothold = fh,
                        Y = this.GetYOnFoothold(fh, x)
                    };
                }))
                {
                    if (fh.Y < belowY && fh.Y >= y)
                    {
                        selectedBelow = fh.Foothold;
                        belowY = fh.Y;
                    }
                    else if (fh.Y > upperY && fh.Y <= y)
                    {
                        selectedUpper = fh.Foothold;
                        upperY = fh.Y;
                    }
                }
            }

            var distanceBelow = selectedBelow != null ? belowY - y : float.MaxValue;
            var distanceUpper = selectedUpper != null ? y - upperY : float.MaxValue;
            var nearestDistance = Math.Min(distanceBelow, distanceUpper);
            if (nearestDistance <= threshold)
            {
                finalSelected = distanceBelow < distanceUpper ? selectedBelow : selectedUpper;
            }

            return finalSelected;
        }

        public static bool GetCandidateGroups(FootholdGroup group, Vector2 pos1, Vector2 pos2, int margin = 20)
        {
            var target = new Rectangle((int)Math.Min(pos1.X, pos2.X) - margin, (int)Math.Min(pos1.Y, pos2.Y) - margin,
                (int)Math.Abs(pos1.X - pos2.X) + 2 * margin, (int)Math.Abs(pos1.Y - pos2.Y) + 2 * margin);
            return group.GroupArea.Intersects(target);
        }

        public static bool GetCandidateFootholds(FootholdItem item, Vector2 pos1, Vector2 pos2, int margin = 20)
        {
            var target = new Rectangle((int)Math.Min(pos1.X, pos2.X) - margin, (int)Math.Min(pos1.Y, pos2.Y) - margin,
                (int)Math.Abs(pos1.X - pos2.X) + 2 * margin, (int)Math.Abs(pos1.Y - pos2.Y) + 2 * margin);
            return item.FootholdArea.Intersects(target);
        }

        public static bool TryGetIntersectionTime(FootholdItem item, Vector2 pos1, Vector2 pos2, out float time)
        {
            time = 0f;
            double dx = (double)pos2.X - pos1.X;
            double dy = (double)pos2.Y - pos1.Y;
            double ex = (double)item.X2 - item.X1;
            double ey = (double)item.Y2 - item.Y1;
            double denominator = dx * ey - dy * ex;
            if (denominator == 0d)
            {
                return false;
            }
            double ox = (double)item.X1 - pos1.X;
            double oy = (double)item.Y1 - pos1.Y;
            double t = (ox * ey - oy * ex) / denominator;
            double u = (ox * dy - oy * dx) / denominator;
            const double tolerance = 0.0000001d;
            if (t < -tolerance || t > 1d + tolerance || u < -tolerance || u > 1d + tolerance)
            {
                return false;
            }
            time = (float)Math.Max(0d, Math.Min(1d, t));
            return true;
        }

        public static bool Intersects(FootholdItem item, Vector2 pos1, Vector2 pos2, bool onSegment = true)
        {
            var fpos1 = new Vector2(item.X1, item.Y1);
            var fpos2 = new Vector2(item.X2, item.Y2);
            return intersects(fpos1, fpos2, pos1, pos2, onSegment);
        }

        public static bool intersects(Vector2 a, Vector2 b, Vector2 c, Vector2 d, bool onSegment = true)
        {
            int ab_c = CCW(a, b, c);
            int ab_d = CCW(a, b, d);
            int cd_a = CCW(c, d, a);
            int cd_b = CCW(c, d, b);

            if (ab_c * ab_d < 0 && cd_a * cd_b < 0) return true;
            if (!onSegment) return false;
            if (ab_c == 0 && OnSegment(a, b, c)) return true;
            if (ab_d == 0 && OnSegment(a, b, d)) return true;
            if (cd_a == 0 && OnSegment(c, d, a)) return true;
            if (cd_b == 0 && OnSegment(c, d, b)) return true;

            return false;
        }

        private static bool OnSegment(Vector2 a, Vector2 b, Vector2 c)
        {
            return Math.Min(a.X, b.X) <= c.X && c.X <= Math.Max(a.X, b.X) &&
                   Math.Min(a.Y, b.Y) <= c.Y && c.Y <= Math.Max(a.Y, b.Y);
        }

        private static int CCW(Vector2 a, Vector2 b, Vector2 c)
        {
            float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (area > 0) return 1;
            if (area < 0) return -1;
            return 0;
        }
    }

    public class FootholdGroup
    {
        public FootholdGroup(int index)
        {
            this.Footholds = new List<FootholdItem>();
            this.GroupArea = Rectangle.Empty;
            this.Index = index;
        }

        public List<FootholdItem> Footholds { get; set; }
        public Rectangle GroupArea { get; set; }
        public int Index { get; private set; }
        public Point[] Lines { get; private set; } = Array.Empty<Point>();
        public Point[] BoundaryLines { get; private set; } = Array.Empty<Point>();

        public void Add(FootholdItem item)
        {
            Footholds.Add(item);
            item.GroupIndex = this.Index;
            if (this.GroupArea == Rectangle.Empty)
            {
                this.GroupArea = item.FootholdArea;
            }
            else this.GroupArea = Rectangle.Union(this.GroupArea, item.FootholdArea);
        }

        private void CacheFootholdLines()
        {
            var lines = new Point[this.Footholds.Count * 2];
            var boundaryLines = new Point[this.Footholds.Count * 10];
            for (int i = 0; i < this.Footholds.Count; i++)
            {
                var fh = this.Footholds[i];
                int lineIndex = i * 2;
                int boundaryIndex = i * 10;
                lines[lineIndex] = new Point(fh.X1, fh.Y1);
                lines[lineIndex + 1] = new Point(fh.X2, fh.Y2);
                boundaryLines[boundaryIndex] = lines[lineIndex];
                boundaryLines[boundaryIndex + 1] = lines[lineIndex + 1];
                boundaryLines[boundaryIndex + 2] = new Point(fh.X1, fh.Y1);
                boundaryLines[boundaryIndex + 3] = new Point(fh.X1, fh.Y1 + 10);
                boundaryLines[boundaryIndex + 4] = new Point(fh.X1, fh.Y1 + 10);
                boundaryLines[boundaryIndex + 5] = new Point(fh.X1 - 5, fh.Y1 + 5);
                boundaryLines[boundaryIndex + 6] = new Point(fh.X2, fh.Y2);
                boundaryLines[boundaryIndex + 7] = new Point(fh.X2, fh.Y2 - 10);
                boundaryLines[boundaryIndex + 8] = new Point(fh.X2, fh.Y2 - 10);
                boundaryLines[boundaryIndex + 9] = new Point(fh.X2 + 5, fh.Y2 - 5);
            }
            this.Lines = lines;
            this.BoundaryLines = boundaryLines;
        }

        public void Build(Dictionary<int, FootholdItem> layerFootholdsByID, Dictionary<int, FootholdItem> allFootholdsByID)
        {
            foreach (var fh in Footholds)
            {
                FootholdItem prevFH = null;
                FootholdItem nextFH = null;
                if (fh.Prev != 0)
                {
                    if (layerFootholdsByID.TryGetValue(fh.Prev, out prevFH) || allFootholdsByID.TryGetValue(fh.Prev, out prevFH))
                        fh.PrevFH = prevFH;
                }
                if (fh.Next != 0)
                {
                    if (layerFootholdsByID.TryGetValue(fh.Next, out nextFH) || allFootholdsByID.TryGetValue(fh.Next, out nextFH))
                        fh.NextFH = nextFH;
                }
            }
            CacheFootholdLines();
        }
    }
}
