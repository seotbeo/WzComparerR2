using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using WzComparerR2.Config;
using WzComparerR2.UnityLib.Classic;
using WzComparerR2.UnityLib.Unity;
using WzComparerR2.UnityLib.Wzjs;
using WzComparerR2.WzLib;

namespace WzComparerR2.Comparer
{
    public partial class EasyComparer
    {
        private static bool IsUnityReadError(Exception ex) => ex is UnityException || ex is WzjsException
            || ex is ClassicAssetException || ex is IOException || ex is InvalidDataException || ex is ArgumentException
            || ex is OverflowException || ex is NotSupportedException || ex is System.Runtime.InteropServices.ExternalException;

        private void OutputUnityImageAction(Wz_Image imageNew, Wz_Image imageOld, StreamWriter writer, Action<StreamWriter> output)
        {
            bool ownedNew = imageNew != null && !imageNew.IsExtracted;
            bool ownedOld = imageOld != null && !imageOld.IsExtracted;
            try
            {
                if ((imageNew != null && !imageNew.TryExtract(out _)) || (imageOld != null && !imageOld.TryExtract(out _)))
                {
                    return;
                }
                using (var buffer = new MemoryStream())
                using (var bufferedWriter = new StreamWriter(buffer, new UTF8Encoding(false)))
                {
                    output(bufferedWriter);
                    bufferedWriter.Flush();
                    writer.Write(Encoding.UTF8.GetString(buffer.ToArray()));
                }
            }
            catch (Exception ex) when (IsUnityReadError(ex))
            {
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

        private IReadOnlyList<UnityFileComparer.CanvasPageDifference> GetUnityCanvasPageDifferences(Wz_Node nodeNew, Wz_Node nodeOld)
        {
            if (nodeNew?.Value is UnityCanvas canvasNew && nodeOld?.Value is UnityCanvas canvasOld
                && (this.PngComparison == WzPngComparison.Pixel || (canvasNew.IsAssetImage && canvasOld.IsAssetImage)))
            {
                return this.unityComparer.GetCanvasPageDifferences(canvasNew, canvasOld).ToList();
            }
            return null;
        }

        private string OutputUnityCanvasPageDifferences(string path, int column, string outputDir,
            IReadOnlyList<UnityFileComparer.CanvasPageDifference> differences)
        {
            var output = new StringBuilder();
            foreach (var difference in differences)
            {
                string type = difference.Type == DifferenceType.Append ? "추가" : difference.Type == DifferenceType.Remove ? "제거" : "변경";
                output.Append("<div><b>");
                if (difference.Region != null)
                {
                    output.Append(WebUtility.HtmlEncode(difference.Region)).Append(" / ");
                }
                output.Append("Page ").Append(difference.Page).Append(" (").Append(type).Append("):</b> ");
                UnityCanvas canvas = column == 0 ? difference.CanvasNew : difference.CanvasOld;
                if (canvas == null)
                {
                    output.Append("없음");
                }
                else
                {
                    string pagePath = path + (difference.Region == null ? "" : "_" + difference.Region) + "_page_" + difference.Page;
                    var pageNode = new Wz_Node("Page " + difference.Page) { Value = canvas.GetPage(difference.Page) };
                    output.Append(this.OutputUnityNodeValue(pagePath, pageNode, column, outputDir));
                }
                output.Append("</div>");
            }
            return output.ToString();
        }

        private string OutputUnityNodeValue(string path, Wz_Node node, int column, string outputDir)
        {
            if (node?.Value is UnityPrefabNodeInfo prefabInfo)
            {
                return "<pre>" + WebUtility.HtmlEncode(prefabInfo.GetDetails()) + "</pre>";
            }

            if (node?.Value is UnityCanvas canvas)
            {
                if (this.PngComparison != WzPngComparison.Pixel && !canvas.IsAssetImage)
                {
                    return "Canvas " + WebUtility.HtmlEncode(canvas.Path);
                }
                var regions = canvas.Regions.ToArray();
                if (regions.Length > 0)
                {
                    var output = new StringBuilder();
                    foreach (string region in regions)
                    {
                        if (canvas.TryGetVariant(region, out var variant))
                        {
                            var variantNode = new Wz_Node(node.Text) { Value = variant };
                            output.Append("<div><b>").Append(WebUtility.HtmlEncode(region)).Append(":</b> ")
                                .Append(OutputUnityNodeValue(path + "_" + region, variantNode, column, outputDir)).Append("</div>");
                        }
                    }
                    return output.ToString();
                }
                if (canvas.ActualPages > 1)
                {
                    var output = new StringBuilder();
                    for (int page = 0; page < canvas.ActualPages; page++)
                    {
                        var pageNode = new Wz_Node(node.Text) { Value = canvas.GetPage(page) };
                        output.Append("<div><b>Page ").Append(page).Append(":</b> ")
                            .Append(this.OutputUnityNodeValue(path + "_page_" + page, pageNode, column, outputDir)).Append("</div>");
                    }
                    return output.ToString();
                }
                if (canvas.IsEmpty)
                {
                    return "빈 텍스처 (0×0)";
                }
                if (!this.OutputPng)
                {
                    return string.Format("PNG {0}*{1} ({2}B)", canvas.Width, canvas.Height, canvas.GetPng().Length);
                }
            }
            return OutputNodeValue(path, node, column, outputDir);
        }

        public string UnityTooltipLanguage { get; set; }

        private string GetUnityTooltipLanguage(Wz_File stringFile)
        {
            if (stringFile == null)
            {
                return null;
            }
            string preferred = this.UnityTooltipLanguage ?? WcR2Config.Default.PreferredLanguage;
            var languages = stringFile.Node.Nodes
                .Where(node => node.Value == null && node.Nodes.Any(child => child.Value is Wz_Image))
                .ToArray();
            return (languages.FirstOrDefault(node => string.Equals(node.Text, preferred, StringComparison.OrdinalIgnoreCase))
                ?? languages.FirstOrDefault())?.Text;
        }

        private void CollectUnityTooltipIDs(string path, Wz_Node nodeNew, Wz_Node nodeOld, bool changed)
        {
            if (!this.OutputTooltips || string.IsNullOrEmpty(path))
            {
                return;
            }

            for (int i = 0; i < 2; i++)
            {
                Wz_Node node = i == 0 ? nodeNew : nodeOld;
                if (this.OutputSkillTooltip)
                {
                    GetSkillID(node, changed, isUnityClient: true, sourceIndex: i);
                    GetActionChanges(node, changed);
                }
                if (this.OutputItemTooltip)
                {
                    GetItemID(node, changed, isUnityClient: true, sourceIndex: i);
                }
                if (this.OutputGearTooltip)
                {
                    GetGearID(node, changed, isUnityClient: true, sourceIndex: i);
                }
                if (this.OutputMapTooltip)
                {
                    GetMapID(node, changed, isUnityClient: true, sourceIndex: i);
                }
                if (this.OutputMobTooltip)
                {
                    GetMobID(node, changed, isUnityClient: true, sourceIndex: i);
                }
                if (this.OutputNpcTooltip)
                {
                    GetNpcID(node, changed, isUnityClient: true, sourceIndex: i);
                }
                if (this.OutputQuestTooltip)
                {
                    GetQuestID(node, changed, isUnityClient: true);
                }
                if (this.OutputAchvTooltip)
                {
                    GetAchvID(node, changed, isUnityClient: true);
                }
            }
        }
    }
}
