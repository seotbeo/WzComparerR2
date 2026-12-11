using System;
using System.Collections.Generic;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Linq;
using WzComparerR2.UnityLib.Classic;
using WzComparerR2.UnityLib.Wzjs;
using WzComparerR2.WzLib;
using WzComparerR2.UnityLib.Unity;

namespace WzComparerR2.Comparer
{
    /// <summary>
    /// Unity アセットノード（<see cref="WzComparerR2.WzLib.Wz_Node"/> 形式）専用のノード比較器。
    /// <para>
    /// Unity の画像／テキストアセットには従来の WZ のようなサイズやチェックサムがないため、実際の内容で差分を判定します:
    /// <see cref="UnityCanvas"/> は PNG の内容を比較し、JSON は Wzjs_Image のノードとして比較します。
    /// 配列値（例: <c>origin</c> の 2 要素座標）は項目ごとに比較します。
    /// </para>
    /// </summary>
    public class UnityFileComparer : WzFileComparer
    {
        public override bool CompareData(object dataNew, object dataOld)
        {
            if (dataNew is Wzjs_Image imageNew && dataOld is Wzjs_Image imageOld)
            {
                return this.CompareImageContents(imageNew, imageOld);
            }

            if (dataNew is UnityPrefabNodeInfo prefabNew && dataOld is UnityPrefabNodeInfo prefabOld)
            {
                return string.Equals(prefabNew.GetDetails(), prefabOld.GetDetails(), StringComparison.Ordinal);
            }

            if (dataNew is UnityCanvas canvasNew && dataOld is UnityCanvas canvasOld)
            {
                if (this.PngComparison != WzPngComparison.Pixel && (!canvasNew.IsAssetImage || !canvasOld.IsAssetImage))
                {
                    return CompareCanvasReferences(canvasNew, canvasOld);
                }
                var regions = canvasNew.Regions.Union(canvasOld.Regions, StringComparer.OrdinalIgnoreCase).ToArray();
                foreach (string region in regions)
                {
                    if (!canvasNew.TryGetVariant(region, out var variantNew) || !canvasOld.TryGetVariant(region, out var variantOld)
                        || !CompareCanvas(variantNew, variantOld))
                    {
                        return false;
                    }
                }
                return regions.Length > 0 || CompareCanvas(canvasNew, canvasOld);
            }

            if (dataNew is UnityAudioClipInfo clipNew && dataOld is UnityAudioClipInfo clipOld)
            {
                return clipNew.Channels == clipOld.Channels
                    && clipNew.Frequency == clipOld.Frequency
                    && clipNew.Length == clipOld.Length
                    && clipNew.ResourceOffset == clipOld.ResourceOffset
                    && clipNew.ResourceSize == clipOld.ResourceSize;
            }

            if (dataNew is Array arrayNew && dataOld is Array arrayOld)
            {
                return CompareArray(arrayNew, arrayOld);
            }

            return base.CompareData(dataNew, dataOld);
        }

        private bool CompareImageContents(Wzjs_Image imageNew, Wzjs_Image imageOld)
        {
            bool ownedNew = !imageNew.IsExtracted;
            bool ownedOld = !imageOld.IsExtracted;
            try
            {
                if (this.PngComparison != WzPngComparison.Pixel && imageNew.HasSameSpriteReferences(imageOld)
                    && UnityEntryPayloadEquals(imageNew, imageOld))
                {
                    return true;
                }

                bool extractedNew = imageNew.TryExtract(out _);
                bool extractedOld = imageOld.TryExtract(out _);
                if (!extractedNew || !extractedOld)
                {
                    return false;
                }
                return !this.Compare(imageNew.Node, imageOld.Node).Any();
            }
            catch (Exception ex) when (IsImageReadError(ex))
            {
                return false;
            }
            finally
            {
                if (ownedNew && imageNew.IsExtracted)
                {
                    imageNew.Unextract();
                }
                if (ownedOld && imageOld.IsExtracted)
                {
                    imageOld.Unextract();
                }
            }
        }

        private static bool UnityEntryPayloadEquals(Wzjs_Image imageNew, Wzjs_Image imageOld)
        {
            byte[] payloadNew = ReadUnityEntryPayload(imageNew);
            if (payloadNew == null)
            {
                return false;
            }
            byte[] payloadOld = ReadUnityEntryPayload(imageOld);
            if (payloadOld == null || payloadNew.Length != payloadOld.Length)
            {
                return false;
            }
            int length = payloadNew.Length;
            int offset = 0;
            for (; offset + sizeof(long) <= length; offset += sizeof(long))
            {
                if (BitConverter.ToInt64(payloadNew, offset) != BitConverter.ToInt64(payloadOld, offset))
                {
                    return false;
                }
            }
            for (; offset < length; offset++)
            {
                if (payloadNew[offset] != payloadOld[offset])
                {
                    return false;
                }
            }
            return true;
        }

        private static byte[] ReadUnityEntryPayload(Wzjs_Image image)
        {
            if (image.IsPrefab || image.IsAssetImage)
            {
                return null;
            }
            try
            {
                using (Stream stream = image.OpenRead())
                using (var output = new MemoryStream())
                {
                    stream.CopyTo(output);
                    return output.ToArray();
                }
            }
            catch (Exception ex) when (IsImageReadError(ex))
            {
                return null;
            }
        }

        private static bool IsImageReadError(Exception ex) => ex is UnityException || ex is WzjsException
            || ex is ClassicAssetException || ex is IOException || ex is InvalidDataException || ex is ArgumentException
            || ex is OverflowException || ex is NotSupportedException || ex is ExternalException;

        private bool CompareArray(Array arrayNew, Array arrayOld)
        {
            if (arrayNew.Length != arrayOld.Length || arrayNew.Rank != arrayOld.Rank)
            {
                return false;
            }

            if (arrayNew.Rank == 1)
            {
                for (int i = 0; i < arrayNew.Length; i++)
                {
                    if (!this.CompareData(arrayNew.GetValue(i), arrayOld.GetValue(i)))
                    {
                        return false;
                    }
                }
                return true;
            }

            return false;
        }

        private static bool CompareCanvasReferences(UnityCanvas canvasNew, UnityCanvas canvasOld)
        {
            if (!string.Equals(canvasNew.Path, canvasOld.Path, StringComparison.Ordinal))
            {
                return false;
            }
            foreach (string region in canvasNew.Regions.Union(canvasOld.Regions, StringComparer.OrdinalIgnoreCase))
            {
                if (!canvasNew.TryGetVariant(region, out var variantNew) || !canvasOld.TryGetVariant(region, out var variantOld)
                    || !string.Equals(variantNew.Path, variantOld.Path, StringComparison.Ordinal))
                {
                    return false;
                }
            }
            return true;
        }

        internal sealed class CanvasPageDifference
        {
            internal CanvasPageDifference(string region, int page, DifferenceType type, UnityCanvas canvasNew, UnityCanvas canvasOld)
            {
                this.Region = region;
                this.Page = page;
                this.Type = type;
                this.CanvasNew = canvasNew;
                this.CanvasOld = canvasOld;
            }

            internal string Region { get; }
            internal int Page { get; }
            internal DifferenceType Type { get; }
            internal UnityCanvas CanvasNew { get; }
            internal UnityCanvas CanvasOld { get; }
        }

        internal IEnumerable<CanvasPageDifference> GetCanvasPageDifferences(UnityCanvas canvasNew, UnityCanvas canvasOld)
        {
            string[] regionsNew = canvasNew.Regions.ToArray();
            string[] regionsOld = canvasOld.Regions.ToArray();
            var regions = regionsNew.Union(regionsOld, StringComparer.OrdinalIgnoreCase).ToList();
            if (regionsNew.Length == 0 || regionsOld.Length == 0)
            {
                regions.Insert(0, null);
            }
            foreach (string region in regions)
            {
                UnityCanvas variantNew = null;
                UnityCanvas variantOld = null;
                if (region == null)
                {
                    variantNew = regionsNew.Length == 0 ? canvasNew : null;
                    variantOld = regionsOld.Length == 0 ? canvasOld : null;
                }
                else
                {
                    canvasNew.TryGetVariant(region, out variantNew);
                    canvasOld.TryGetVariant(region, out variantOld);
                }
                int pagesNew = variantNew?.ActualPages ?? 0;
                int pagesOld = variantOld?.ActualPages ?? 0;
                for (int page = 0; page < Math.Max(pagesNew, pagesOld); page++)
                {
                    if (page >= pagesNew)
                    {
                        yield return new CanvasPageDifference(region, page, DifferenceType.Remove, null, variantOld);
                    }
                    else if (page >= pagesOld)
                    {
                        yield return new CanvasPageDifference(region, page, DifferenceType.Append, variantNew, null);
                    }
                    else if (!this.CompareCanvasPage(variantNew, variantOld, page))
                    {
                        yield return new CanvasPageDifference(region, page, DifferenceType.Changed, variantNew, variantOld);
                    }
                }
            }
        }

        private bool CompareCanvas(UnityCanvas canvasNew, UnityCanvas canvasOld)
        {
            if (canvasNew.ActualPages != canvasOld.ActualPages)
            {
                return false;
            }
            for (int page = 0; page < canvasNew.ActualPages; page++)
            {
                if (!this.CompareCanvasPage(canvasNew, canvasOld, page))
                {
                    return false;
                }
            }
            return true;
        }

        private bool CompareCanvasPage(UnityCanvas canvasNew, UnityCanvas canvasOld, int page)
        {
            byte[] dataNew = canvasNew.GetPng(page);
            byte[] dataOld = canvasOld.GetPng(page);
            if (dataNew.Length == 0 || dataOld.Length == 0)
            {
                return dataNew.Length == dataOld.Length;
            }
            if (this.PngComparison == WzPngComparison.Pixel)
            {
                return CompareCanvasPixels(dataNew, dataOld);
            }
            return ReadPngDimension(dataNew, 16) == ReadPngDimension(dataOld, 16)
                && ReadPngDimension(dataNew, 20) == ReadPngDimension(dataOld, 20)
                && (this.PngComparison == WzPngComparison.SizeOnly || dataNew.Length == dataOld.Length);
        }

        private static int ReadPngDimension(byte[] data, int offset)
        {
            if (data.Length < 24)
            {
                return 0;
            }
            return (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];
        }

        private static bool CompareCanvasPixels(byte[] dataNew, byte[] dataOld)
        {
            try
            {
                using (var streamNew = new MemoryStream(dataNew, false))
                using (var streamOld = new MemoryStream(dataOld, false))
                using (var bmpNew = new Bitmap(streamNew))
                using (var bmpOld = new Bitmap(streamOld))
                {
                    if (bmpNew.Width != bmpOld.Width || bmpNew.Height != bmpOld.Height)
                    {
                        return false;
                    }
                    return BytesEqual(GetPixelBytes(bmpNew), GetPixelBytes(bmpOld));
                }
            }
            catch (Exception)
            {
                return BytesEqual(dataNew, dataOld);
            }
        }

        private static bool BytesEqual(byte[] left, byte[] right)
        {
            if (left.Length != right.Length)
            {
                return false;
            }
            for (int i = 0; i < left.Length; i++)
            {
                if (left[i] != right[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static byte[] GetPixelBytes(Bitmap bitmap)
        {
            BitmapData data = bitmap.LockBits(
                new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);
            try
            {
                int rowBytes = checked(bitmap.Width * 4);
                byte[] pixels = new byte[checked(rowBytes * bitmap.Height)];
                for (int y = 0; y < bitmap.Height; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), pixels, y * rowBytes, rowBytes);
                }
                return pixels;
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }
    }
}
