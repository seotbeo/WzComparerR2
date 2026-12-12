using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Net;
using System.Drawing;
using System.Linq;
using System.Security.Cryptography;
using WzComparerR2.WzLib;
using WzComparerR2.Common;
using WzComparerR2.PluginBase;
using WzComparerR2.CharaSimControl;
using WzComparerR2.CharaSim;
using System.Text.RegularExpressions;
using WzComparerR2.Config;
using WzComparerR2.UnityLib.Wzjs;

namespace WzComparerR2.Comparer
{
    public partial class EasyComparer
    {
        private readonly WzFileComparer wzComparer = new WzFileComparer();
        private readonly UnityFileComparer unityComparer = new UnityFileComparer { ResolvePngLink = false };

        private Wz_Node[] WzNewOld { get; set; } = new Wz_Node[2];
        private Wz_File[] WzFileNewOld { get; set; } = new Wz_File[2];
        private StringLinker[] StringLinkerNewOld { get; set; } = new StringLinker[2];
        private SortedSet<int> OutputGearTooltipIDs { get; set; } = new SortedSet<int>();
        private SortedSet<int> OutputItemTooltipIDs { get; set; } = new SortedSet<int>();
        private SortedSet<int> OutputMapTooltipIDs { get; set; } = new SortedSet<int>();
        private SortedSet<int> OutputMobTooltipIDs { get; set; } = new SortedSet<int>();
        private SortedSet<int> OutputNpcTooltipIDs { get; set; } = new SortedSet<int>();
        private SortedSet<int> OutputQuestTooltipIDs { get; set; } = new SortedSet<int>();
        private SortedSet<int> OutputAchvTooltipIDs { get; set; } = new SortedSet<int>();
        private SortedSet<int> OutputSkillTooltipIDs { get; set; } = new SortedSet<int>();
        private List<int> ExceptionTooltipIDs { get; set; } = new List<int>();
        private Dictionary<int, HashSet<string>> DiffSkillTags { get; set; } = new Dictionary<int, HashSet<string>>();
        private Dictionary<int, HashSet<string>> DiffMobTags { get; set; } = new Dictionary<int, HashSet<string>>();
        private Dictionary<string, HashSet<int>> ChangedActions { get; set; } = new Dictionary<string, HashSet<int>>();

        private WzFileComparer Comparer => this.isUnityClient ? this.unityComparer : this.wzComparer;

        public WzPngComparison PngComparison
        {
            get => this.wzComparer.PngComparison;
            set
            {
                this.wzComparer.PngComparison = value;
                this.unityComparer.PngComparison = value;
            }
        }

        public bool ResolvePngLink
        {
            get => this.wzComparer.ResolvePngLink;
            set => this.wzComparer.ResolvePngLink = value;
        }

        private string stateInfo;
        private string stateDetail;
        public bool OutputPng { get; set; }
        public bool OutputAddedImg { get; set; }
        public bool OutputRemovedImg { get; set; }
        public List<Color> ColorTable { get; set; }
        public bool OutputGearTooltip { get; set; }
        public bool OutputItemTooltip { get; set; }
        public bool OutputMapTooltip { get; set; }
        public bool OutputMobTooltip { get; set; }
        public bool OutputNpcTooltip { get; set; }
        public bool OutputQuestTooltip { get; set; }
        public bool OutputAchvTooltip { get; set; }
        public bool OutputSkillTooltip { get; set; }
        public bool OutputWorldArchives { get; set; }
        public bool HashPngFileName { get; set; }
        public Dictionary<string, bool> SelectedNodes { get; set; } = new();

        public bool OutputTooltips
        {
            get
            {
                return OutputSkillTooltip || OutputItemTooltip || OutputGearTooltip || OutputMapTooltip || OutputMobTooltip || OutputNpcTooltip || OutputQuestTooltip || OutputAchvTooltip;
            }
            set
            {
                OutputSkillTooltip = OutputItemTooltip = OutputGearTooltip = OutputMapTooltip = OutputMobTooltip = OutputNpcTooltip = OutputQuestTooltip = OutputAchvTooltip = value;
            }
        }

        public string StateInfo
        {
            get { return stateInfo; }
            set
            {
                stateInfo = value;
                this.OnStateInfoChanged(EventArgs.Empty);
            }
        }

        public string StateDetail
        {
            get { return stateDetail; }
            set
            {
                stateDetail = value;
                this.OnStateDetailChanged(EventArgs.Empty);
            }
        }

        public event EventHandler StateInfoChanged;
        public event EventHandler StateDetailChanged;
        public event EventHandler<Patcher.PatchingEventArgs> PatchingStateChanged;

        protected virtual void OnStateInfoChanged(EventArgs e)
        {
            if (this.StateInfoChanged != null)
                this.StateInfoChanged(this, e);
        }

        protected virtual void OnStateDetailChanged(EventArgs e)
        {
            if (this.StateDetailChanged != null)
                this.StateDetailChanged(this, e);
        }

        protected virtual void OnPatchingStateChanged(Patcher.PatchingEventArgs e)
        {
            if (this.PatchingStateChanged != null)
                this.PatchingStateChanged(this, e);
        }

        private bool isUnityClient;

        public void EasyCompareWzFiles(Wz_File fileNew, Wz_File fileOld, string outputDir, StreamWriter index = null)
        {
            if (fileNew == null)
            {
                throw new ArgumentNullException(nameof(fileNew));
            }
            if (fileOld == null)
            {
                throw new ArgumentNullException(nameof(fileOld));
            }

            bool unity = fileNew is Wzjs_File;
            if (unity != (fileOld is Wzjs_File))
            {
                throw new NotSupportedException("WZ/Unity cross comparison is not supported.");
            }

            this.isUnityClient = unity;

            try
            {
                this.EasyCompareWzFilesCore(fileNew, fileOld, outputDir, index);
            }
            finally
            {
                for (int i = 0; i < 2; i++)
                {
                    this.WzNewOld[i] = null;
                    this.WzFileNewOld[i] = null;
                    this.StringLinkerNewOld[i] = null;
                    this.unityTooltipStringRegexes[i] = null;
                    this.unityTooltipRegexLanguages[i] = null;
                }
                if (this.OutputTooltips)
                {
                    CharaSimLoader.ClearAll();
                }
                this.isUnityClient = false;
            }
        }

        private WzFileComparer GetFileComparer(bool ignoreWzFile)
        {
            this.Comparer.IgnoreWzFile = ignoreWzFile;
            return this.Comparer;
        }

        private void EasyCompareWzFilesCore(Wz_File fileNew, Wz_File fileOld, string outputDir, StreamWriter index = null)
        {
            StateInfo = this.isUnityClient ? "Unity 비교중..." : "Wz 비교중...";

            if ((fileNew.Type == Wz_Type.Base || fileOld.Type == Wz_Type.Base) && index == null) //至少有一个base 拆分对比
            {
                var virtualNodeNew = RebuildWzFile(fileNew);
                var virtualNodeOld = RebuildWzFile(fileOld);
                WzFileComparer comparer = GetFileComparer(ignoreWzFile: true);

                if (SelectedNodes.TryGetValue("String", out bool s) && !s)
                {
                    OutputTooltips = false; 
                }
                if (OutputTooltips)
                {
                    StateInfo = "StringLinker 생성 중";
                    if (this.isUnityClient)
                    {
                        Wz_Node GetUnityRoot(Wz_File file)
                        {
                            Wz_Node root = file.Node;
                            while (root.ParentNode != null)
                            {
                                root = root.ParentNode;
                            }
                            return root;
                        }

                        this.WzNewOld[0] = GetUnityRoot(fileNew);
                        this.WzNewOld[1] = GetUnityRoot(fileOld);
                        this.WzFileNewOld[0] = fileNew;
                        this.WzFileNewOld[1] = fileOld;
                    }
                    else
                    {
                        this.WzNewOld[0] = fileNew.Node;
                        this.WzNewOld[1] = fileOld.Node;
                        this.WzFileNewOld[0] = fileNew.Node.GetNodeWzFile();
                        this.WzFileNewOld[1] = fileOld.Node.GetNodeWzFile();
                    }

                    for (int i = 0; i < 2; i++)
                    {
                        Wz_Node root = this.WzNewOld[i];
                        Wz_File stringFile = root?.FindNodeByPath("String").GetNodeWzFile();
                        string language = this.isUnityClient ? this.GetUnityTooltipLanguage(stringFile) : null;
                        this.StringLinkerNewOld[i] = new StringLinker();
                        this.StringLinkerNewOld[i].Load(stringFile,
                            root?.FindNodeByPath("Item").GetNodeWzFile(),
                            root?.FindNodeByPath("Etc").GetNodeWzFile(),
                            root?.FindNodeByPath("Quest").GetNodeWzFile(),
                            root?.FindNodeByPath("Reactor").GetNodeWzFile(), language);
                        if (this.isUnityClient)
                        {
                            this.InitializeUnityTooltipRegexes(i, language);
                        }
                    }

                    this.OutputWorldArchives = CharaSimConfig.Default.Misc.EnableWorldArchive;
                }
                if (OutputItemTooltip || OutputGearTooltip) // Check commodity differences
                {
                    StateInfo = "캐시 아이템 정리중";
                    CharaSimLoader.ClearAll();
                    CharaSimLoader.LoadSetItemsIfEmpty(fileNew);
                    CharaSimLoader.LoadAstraSubWeaponsIfEmpty(fileNew);
                    CharaSimLoader.LoadDestinyWeaponsIfEmpty(fileNew);
                    CharaSimLoader.LoadExclusiveEquipsIfEmpty(fileNew);
                    CharaSimLoader.LoadCommodities(fileOld, slotIdx: 1);
                    CharaSimLoader.LoadCommodities(fileNew, slotIdx: 0);
                    CompareCommodities();
                    StateInfo = "캐시 아이템 정리 완료";
                }

                var dictNew = SplitVirtualNode(virtualNodeNew);
                var dictOld = SplitVirtualNode(virtualNodeOld);

                //寻找共同wzType
                var wzTypeList = dictNew.Select(kv => kv.Key)
                    .Where(wzType => dictOld.ContainsKey(wzType));

                CreateStyleSheet(outputDir);

                string htmlFilePath = Path.Combine(outputDir, "index.html");

                FileStream htmlFile = null;
                StreamWriter sw = null;
                StateInfo = "Index 문서 작성중...";
                StateDetail = "문서 구조 생성중";
                try
                {
                    htmlFile = new FileStream(htmlFilePath, FileMode.Create, FileAccess.Write);
                    sw = new StreamWriter(htmlFile, Encoding.UTF8);
                    sw.WriteLine("<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Transitional//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-transitional.dtd\">");
                    sw.WriteLine("<html>");
                    sw.WriteLine("<head>");
                    sw.WriteLine("<meta http-equiv=\"content-type\" content=\"text/html;charset=utf-8\">");
                    sw.WriteLine("<title>Index {0}←{1}</title>", GetCompareVersion(fileNew, merged: false), GetCompareVersion(fileOld, merged: false));
                    sw.WriteLine("<link type=\"text/css\" rel=\"stylesheet\" href=\"style.css\" />");
                    sw.WriteLine("</head>");
                    sw.WriteLine("<body>");
                    //输出概况
                    sw.WriteLine("<p class=\"wzf\">");
                    sw.WriteLine("<table>");
                    sw.WriteLine("<tr><th>파일명</th><th>신버전 용량</th><th>구버전 용량</th><th>변경</th><th>추가</th><th>제거</th></tr>");
                    foreach (var wzType in wzTypeList)
                    {
                        if (SelectedNodes.TryGetValue(wzType.ToString(), out bool select) && !select) continue;
                        StateInfo = wzType + " 비교 중...";
                        StateDetail = string.Empty;
                        var vNodeNew = dictNew[wzType];
                        var vNodeOld = dictOld[wzType];
                        var cmp = comparer.Compare(vNodeNew, vNodeOld);
                        OutputFile(vNodeNew.LinkNodes.Select(node => node.Value).OfType<Wz_File>().ToList(),
                            vNodeOld.LinkNodes.Select(node => node.Value).OfType<Wz_File>().ToList(),
                            wzType,
                            cmp.ToList(),
                            outputDir,
                            sw);
                    }
                    sw.WriteLine("</table>");
                    sw.WriteLine("</p>");

                    //html结束
                    sw.WriteLine("</body>");
                    sw.WriteLine("</html>");
                }
                finally
                {
                    try
                    {
                        if (sw != null)
                        {
                            sw.Flush();
                            sw.Close();
                        }
                    }
                    catch
                    {
                    }
                }
            }
            else //执行传统对比
            {
                WzFileComparer comparer = GetFileComparer(ignoreWzFile: false);
                var cmp = comparer.Compare(fileNew.Node, fileOld.Node);
                CreateStyleSheet(outputDir);
                OutputFile(fileNew, fileOld, fileNew.Type, cmp.ToList(), outputDir, index);
            }

            GC.Collect();
        }

        public void EasyCompareWzStructures(Wz_Structure structureNew, Wz_Structure structureOld, string outputDir, StreamWriter index)
        {
            var virtualNodeNew = RebuildWzStructure(structureNew);
            var virtualNodeOld = RebuildWzStructure(structureOld);
            WzFileComparer comparer = GetFileComparer(ignoreWzFile: true);

            var dictNew = SplitVirtualNode(virtualNodeNew);
            var dictOld = SplitVirtualNode(virtualNodeOld);

            //寻找共同wzType
            var wzTypeList = dictNew.Select(kv => kv.Key)
                .Where(wzType => dictOld.ContainsKey(wzType));

            CreateStyleSheet(outputDir);

            foreach (var wzType in wzTypeList)
            {
                if (SelectedNodes.TryGetValue(wzType.ToString(), out bool select) && !select) continue;
                var vNodeNew = dictNew[wzType];
                var vNodeOld = dictOld[wzType];
                var cmp = comparer.Compare(vNodeNew, vNodeOld);
                OutputFile(vNodeNew.LinkNodes.Select(node => node.Value).OfType<Wz_File>().ToList(),
                    vNodeOld.LinkNodes.Select(node => node.Value).OfType<Wz_File>().ToList(),
                    wzType,
                    cmp.ToList(),
                    outputDir,
                    index);
            }
        }

        public void EasyCompareWzStructuresToWzFiles(Wz_File fileNew, Wz_Structure structureOld, string outputDir, StreamWriter index)
        {
            var virtualNodeOld = RebuildWzStructure(structureOld);
            WzFileComparer comparer = GetFileComparer(ignoreWzFile: true);

            var dictOld = SplitVirtualNode(virtualNodeOld);

            //寻找共同wzType
            var wzTypeList = dictOld.Select(kv => kv.Key)
                .Where(wzType => dictOld.ContainsKey(wzType));

            CreateStyleSheet(outputDir);

            foreach (var wzType in wzTypeList)
            {
                var vNodeOld = dictOld[wzType];
                var cmp = comparer.Compare(fileNew.Node, vNodeOld);
                OutputFile(new List<Wz_File>() { fileNew },
                    vNodeOld.LinkNodes.Select(node => node.Value).OfType<Wz_File>().ToList(),
                    wzType,
                    cmp.ToList(),
                    outputDir,
                    index);
            }
        }

        private WzVirtualNode RebuildWzFile(Wz_File wzFile)
        {
            //分组
            List<Wz_File> subFiles = new List<Wz_File>();
            WzVirtualNode topNode = new WzVirtualNode(wzFile.Node);

            foreach (var childNode in wzFile.Node.Nodes)
            {
                var subFile = childNode.GetValue<Wz_File>();
                if (subFile != null && !subFile.IsSubDir) //wz子文件
                {
                    subFiles.Add(subFile);
                }
                else //其他
                {
                    topNode.AddChild(childNode, true);
                }
            }

            if (wzFile.Type == Wz_Type.Base)
            {
                foreach (var grp in subFiles.GroupBy(f => f.Type))
                {
                    WzVirtualNode fileNode = new WzVirtualNode();
                    fileNode.Name = grp.Key.ToString();
                    foreach (var file in grp)
                    {
                        fileNode.Combine(file.Node);
                    }
                    topNode.AddChild(fileNode);
                }
            }
            return topNode;
        }

        private WzVirtualNode RebuildWzStructure(Wz_Structure wzStructure)
        {
            //分组
            List<Wz_File> subFiles = wzStructure.wz_files.Where(wz_file => wz_file != null).ToList();
            WzVirtualNode topNode = new WzVirtualNode();

            foreach (var grp in subFiles.GroupBy(f => f.Type))
            {
                WzVirtualNode fileNode = new WzVirtualNode();
                fileNode.Name = grp.Key.ToString();
                foreach (var file in grp)
                {
                    fileNode.Combine(file.Node);
                }
                topNode.AddChild(fileNode);
            }
            return topNode;
        }

        private Dictionary<Wz_Type, WzVirtualNode> SplitVirtualNode(WzVirtualNode node)
        {
            var dict = new Dictionary<Wz_Type, WzVirtualNode>();
            Wz_File wzFile = null;
            if (node.LinkNodes.Count > 0)
            {
                wzFile = node.LinkNodes[0].Value as Wz_File;
                dict[wzFile.Type] = node;
            }

            if (wzFile?.Type == Wz_Type.Base || node.LinkNodes.Count == 0) //额外处理
            {
                var wzFileList = node.ChildNodes
                    .Select(child => new { Node = child, WzFile = child.LinkNodes[0].Value as Wz_File })
                    .Where(item => item.WzFile != null);

                foreach (var item in wzFileList)
                {
                    dict[item.WzFile.Type] = item.Node;
                }
            }

            return dict;
        }

        private static string GetCompareVersion(Wz_File file) => GetCompareVersion(file, merged: true);
        private static string GetCompareVersion(Wz_File file, bool merged)
        {
            if (file is Wzjs_File unity)
            {
                return WebUtility.HtmlEncode(unity.Version ?? string.Empty);
            }
            return merged ? file.GetMergedVersion().ToString() : file.Header.WzVersion.ToString();
        }

        private static string GetCompareFileName(Wz_File file)
        {
            if (file is Wzjs_File)
            {
                string name = file.Node.Text;
                return WebUtility.HtmlEncode(name.EndsWith(".wz", StringComparison.OrdinalIgnoreCase) ? name : name + ".wz");
            }
            return file.Header.FileName;
        }

        private static string GetCompareFileSize(Wz_File file) => file is Wzjs_File ? "-" : file.Header.FileSize.ToString("N0");

        private IEnumerable<string> GetFileInfo(Wz_File wzf, Func<Wz_File, string> extractor)
        {
            IEnumerable<string> result = new[] { extractor.Invoke(wzf) }
                .Concat(wzf.MergedWzFiles.Select(extractor.Invoke));

            if (wzf.Type != Wz_Type.Base)
            {
                result = result.Concat(wzf.Node.Nodes.Where(n => n.Value is Wz_File).SelectMany(nwzf => GetFileInfo((Wz_File)nwzf.Value, extractor)));
            }

            return result;
        }

        private void OutputFile(Wz_File fileNew, Wz_File fileOld, Wz_Type type, List<CompareDifference> diffLst, string outputDir, StreamWriter index)
        {
            OutputFile(new List<Wz_File>() { fileNew },
                new List<Wz_File>() { fileOld },
                type,
                diffLst,
                outputDir,
                index);
        }
        private void OutputFile(List<Wz_File> fileNew, List<Wz_File> fileOld, Wz_Type type, List<CompareDifference> diffLst, string outputDir, StreamWriter index = null)
        {
            string htmlFilePath = Path.Combine(outputDir, type.ToString() + ".html");
            for (int i = 1; File.Exists(htmlFilePath); i++)
            {
                htmlFilePath = Path.Combine(outputDir, string.Format("{0}_{1}.html", type, i));
            }
            string srcDirPath = Path.Combine(outputDir, Path.GetFileNameWithoutExtension(htmlFilePath) + "_files");
            if (OutputPng && !Directory.Exists(srcDirPath))
            {
                Directory.CreateDirectory(srcDirPath);
            }

            FileStream htmlFile = null;
            StreamWriter sw = null;
            StateInfo = type + " 문서 작성중...";
            StateDetail = "문서 구조 생성중";
            try
            {
                htmlFile = new FileStream(htmlFilePath, FileMode.Create, FileAccess.Write);
                sw = new StreamWriter(htmlFile, Encoding.UTF8);
                sw.WriteLine("<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Transitional//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-transitional.dtd\">");
                sw.WriteLine("<html>");
                sw.WriteLine("<head>");
                sw.WriteLine("<meta http-equiv=\"content-type\" content=\"text/html;charset=utf-8\">");
                sw.WriteLine("<title>{0} {1}←{2}</title>", type, GetCompareVersion(fileNew[0]), GetCompareVersion(fileOld[0]));
                sw.WriteLine("<link type=\"text/css\" rel=\"stylesheet\" href=\"style.css\" />");
                sw.WriteLine("</head>");
                sw.WriteLine("<body>");
                //输出概况
                sw.WriteLine("<p class=\"wzf\">");
                sw.WriteLine("<table>");
                sw.WriteLine("<tr><th>&nbsp;</th><th>파일명</th><th>용량</th><th>버전</th></tr>");
                sw.WriteLine("<tr><td>신버전</td><td>{0}</td><td>{1}</td><td>{2}</td></tr>",
                    string.Join("<br/>", fileNew.SelectMany(wzf => GetFileInfo(wzf, GetCompareFileName))),
                    string.Join("<br/>", fileNew.SelectMany(wzf => GetFileInfo(wzf, GetCompareFileSize))),
                    string.Join("<br/>", fileNew.Select(GetCompareVersion))
                    );
                sw.WriteLine("<tr><td>구버전</td><td>{0}</td><td>{1}</td><td>{2}</td></tr>",
                    string.Join("<br/>", fileOld.SelectMany(wzf => GetFileInfo(wzf, GetCompareFileName))),
                    string.Join("<br/>", fileOld.SelectMany(wzf => GetFileInfo(wzf, GetCompareFileSize))),
                    string.Join("<br/>", fileOld.Select(GetCompareVersion))
                    );
                sw.WriteLine("<tr><td>현재시각</td><td colspan='3'>{0:yyyy-MM-dd HH:mm:ss.fff}</td></tr>", DateTime.Now);
                sw.WriteLine("<tr><td>옵션</td><td colspan='3'>{0}</td></tr>", string.Join("<br/>", new[] {
                    this.OutputPng ? "-OutputPng" : null,
                    this.OutputAddedImg ? "-OutputAddedImg" : null,
                    this.OutputRemovedImg ? "-OutputRemovedImg" : null,
                    "-PngComparison " + this.Comparer.PngComparison,
                    this.Comparer.ResolvePngLink ? "-ResolvePngLink" : null,
                }.Where(p => p != null)));
                sw.WriteLine("</table>");
                sw.WriteLine("</p>");

                //输出目录
                StringBuilder[] sb = { new StringBuilder(), new StringBuilder(), new StringBuilder() };
                int[] count = new int[6];
                string[] diffStr = { "변경", "추가", "제거" };
                foreach (CompareDifference diff in diffLst)
                {
                    int idx = -1;
                    string detail = null;
                    switch (diff.DifferenceType)
                    {
                        case DifferenceType.Changed:
                            idx = 0;
                            detail = string.Format("<a name=\"m_{1}_{2}\" href=\"#a_{1}_{2}\">{0}</a>", diff.NodeNew.FullPathToFile, idx, count[idx]);
                            break;
                        case DifferenceType.Append:
                            idx = 1;
                            if (this.OutputAddedImg)
                            {
                                detail = string.Format("<a name=\"m_{1}_{2}\" href=\"#a_{1}_{2}\">{0}</a>", diff.NodeNew.FullPathToFile, idx, count[idx]);
                            }
                            else
                            {
                                detail = diff.NodeNew.FullPathToFile;
                            }
                            break;
                        case DifferenceType.Remove:
                            idx = 2;
                            if (this.OutputRemovedImg)
                            {
                                detail = string.Format("<a name=\"m_{1}_{2}\" href=\"#a_{1}_{2}\">{0}</a>", diff.NodeOld.FullPathToFile, idx, count[idx]);
                            }
                            else
                            {
                                detail = diff.NodeOld.FullPathToFile;
                            }
                            break;
                        default:
                            continue;
                    }
                    sb[idx].Append("<tr><td>");
                    sb[idx].Append(detail);
                    sb[idx].AppendLine("</td></tr>");
                    count[idx]++;
                }
                StateDetail = "목차 출력중";
                Array.Copy(count, 0, count, 3, 3);
                for (int i = 0; i < sb.Length; i++)
                {
                    sw.WriteLine("<table class=\"lst{0}\">", i);
                    sw.WriteLine("<tr><th><a name=\"m_{0}\">{1}:{2}</a></th></tr>", i, diffStr[i], count[i]);
                    sw.Write(sb[i].ToString());
                    sw.WriteLine("</table>");
                    sb[i] = null;
                    count[i] = 0;
                }

                Patcher.PatchPartContext part = new Patcher.PatchPartContext("", 0, 0);
                part.NewFileLength = count[3] + (this.OutputAddedImg ? count[4] : 0) + (this.OutputRemovedImg ? count[5] : 0);

                OnPatchingStateChanged(new Patcher.PatchingEventArgs(part, Patcher.PatchingState.CompareStarted));

                foreach (CompareDifference diff in diffLst)
                {
                    OnPatchingStateChanged(new Patcher.PatchingEventArgs(part, Patcher.PatchingState.TempFileBuildProcessChanged, count[0] + count[1] + count[2]));
                    switch (diff.DifferenceType)
                    {
                        case DifferenceType.Changed:
                            {
                                StateInfo = string.Format("{0}/{1} 변경: {2}", count[0], count[3], diff.NodeNew.FullPath);
                                Wz_Image imgNew, imgOld;
                                if ((imgNew = diff.ValueNew as Wz_Image) != null
                                    && ((imgOld = diff.ValueOld as Wz_Image) != null))
                                {
                                    string anchorName = "a_0_" + count[0];
                                    string menuAnchorName = "m_0_" + count[0];
                                    CompareImg(imgNew, imgOld, diff.NodeNew.FullPathToFile, anchorName, menuAnchorName, srcDirPath, sw);
                                }
                                count[0]++;
                            }
                            break;

                        case DifferenceType.Append:
                            if (this.OutputAddedImg)
                            {
                                StateInfo = string.Format("{0}/{1} 추가: {2}", count[1], count[4], diff.NodeNew.FullPath);
                                Wz_Image imgNew = diff.ValueNew as Wz_Image;
                                if (imgNew != null)
                                {
                                    string anchorName = "a_1_" + count[1];
                                    string menuAnchorName = "m_1_" + count[1];
                                    OutputImg(imgNew, diff.DifferenceType, diff.NodeNew.FullPathToFile, anchorName, menuAnchorName, srcDirPath, sw);
                                }
                                count[1]++;
                            }
                            break;

                        case DifferenceType.Remove:
                            if (this.OutputRemovedImg)
                            {
                                StateInfo = string.Format("{0}/{1} 제거: {2}", count[2], count[5], diff.NodeOld.FullPath);
                                Wz_Image imgOld = diff.ValueOld as Wz_Image;
                                if (imgOld != null)
                                {
                                    string anchorName = "a_2_" + count[2];
                                    string menuAnchorName = "m_2_" + count[2];
                                    OutputImg(imgOld, diff.DifferenceType, diff.NodeOld.FullPathToFile, anchorName, menuAnchorName, srcDirPath, sw);
                                }
                                count[2]++;
                            }
                            break;

                        case DifferenceType.NotChanged:
                            break;
                    }

                }
                //html结束
                sw.WriteLine("</body>");
                sw.WriteLine("</html>");

                if (index != null)
                {
                    index.WriteLine("<tr><td><a href=\"{0}.html\">{0}.wz</a></td><td>{1}</td><td>{2}</td><td><a href=\"{0}.html#m_0\">{3}</a></td><td><a href=\"{0}.html#m_1\">{4}</a></td><td><a href=\"{0}.html#m_2\">{5}</a></td></tr>",
                        type.ToString(),
                        string.Join("<br/>", fileNew.SelectMany(wzf => GetFileInfo(wzf, GetCompareFileSize))),
                        string.Join("<br/>", fileOld.SelectMany(wzf => GetFileInfo(wzf, GetCompareFileSize))),
                        count[3],
                        count[4],
                        count[5]
                        );
                    index.Flush();
                }
            }
            finally
            {
                try
                {
                    if (sw != null)
                    {
                        sw.Flush();
                        sw.Close();
                    }
                }
                catch
                {
                }
                OnPatchingStateChanged(new Patcher.PatchingEventArgs(null, Patcher.PatchingState.CompareFinished));
            }

            if (type.ToString() == "String")
            {
                this.SaveTooltips(outputDir);
            }
        }

        private void SaveTooltips(string outputDir)
        {
            if (OutputSkillTooltip && OutputSkillTooltipIDs != null && (!this.isUnityClient || OutputSkillTooltipIDs.Count > 0 || ChangedActions.Count > 0))
            {
                string tooltipPath = Path.Combine(outputDir, "스킬 툴팁");
                if (!Directory.Exists(tooltipPath))
                {
                    Directory.CreateDirectory(tooltipPath);
                }
                SaveSkillTooltip(tooltipPath);
                HandleSaveTooltipException("스킬");
            }
            if (OutputItemTooltip && OutputItemTooltipIDs != null && (!this.isUnityClient || OutputItemTooltipIDs.Count > 0))
            {
                string tooltipPath = Path.Combine(outputDir, "아이템 툴팁");
                if (!Directory.Exists(tooltipPath))
                {
                    Directory.CreateDirectory(tooltipPath);
                }
                SaveItemTooltip(tooltipPath);
                HandleSaveTooltipException("아이템");
            }
            if (OutputGearTooltip && OutputGearTooltipIDs != null && (!this.isUnityClient || OutputGearTooltipIDs.Count > 0))
            {
                string tooltipPath = Path.Combine(outputDir, "장비 툴팁");
                if (!Directory.Exists(tooltipPath))
                {
                    Directory.CreateDirectory(tooltipPath);
                }
                SaveGearTooltip(tooltipPath);
                HandleSaveTooltipException("장비");
            }
            if (OutputMapTooltip && OutputMapTooltipIDs != null && (!this.isUnityClient || OutputMapTooltipIDs.Count > 0))
            {
                string tooltipPath = Path.Combine(outputDir, "맵 툴팁");
                if (!Directory.Exists(tooltipPath))
                {
                    Directory.CreateDirectory(tooltipPath);
                }
                SaveMapTooltip(tooltipPath);
                HandleSaveTooltipException("맵");
            }
            if (OutputMobTooltip && OutputMobTooltipIDs != null && (!this.isUnityClient || OutputMobTooltipIDs.Count > 0))
            {
                string tooltipPath = Path.Combine(outputDir, "몬스터 툴팁");
                if (!Directory.Exists(tooltipPath))
                {
                    Directory.CreateDirectory(tooltipPath);
                }
                SaveMobTooltip(tooltipPath);
                HandleSaveTooltipException("몬스터");
            }
            if (OutputNpcTooltip && OutputNpcTooltipIDs != null && (!this.isUnityClient || OutputNpcTooltipIDs.Count > 0))
            {
                string tooltipPath = Path.Combine(outputDir, "NPC 툴팁");
                if (!Directory.Exists(tooltipPath))
                {
                    Directory.CreateDirectory(tooltipPath);
                }
                SaveNpcTooltip(tooltipPath);
                HandleSaveTooltipException("NPC");
            }
            if (OutputQuestTooltip && OutputQuestTooltipIDs != null && (!this.isUnityClient || OutputQuestTooltipIDs.Count > 0))
            {
                string tooltipPath = Path.Combine(outputDir, "퀘스트 툴팁");
                if (!Directory.Exists(tooltipPath))
                {
                    Directory.CreateDirectory(tooltipPath);
                }
                SaveQuestTooltip(tooltipPath);
                HandleSaveTooltipException("퀘스트");
            }
            if (OutputAchvTooltip && OutputAchvTooltipIDs != null && (!this.isUnityClient || OutputAchvTooltipIDs.Count > 0))
            {
                string tooltipPath = Path.Combine(outputDir, "업적 툴팁");
                if (!Directory.Exists(tooltipPath))
                {
                    Directory.CreateDirectory(tooltipPath);
                }
                SaveAchvTooltip(tooltipPath);
                HandleSaveTooltipException("업적");
            }

            for (var i = 0; i < 2; i++)
            {
                this.WzNewOld[i] = null;
                this.WzFileNewOld[i] = null;
                this.StringLinkerNewOld[i] = null;
            }
        }

        // 변경된 스킬 툴팁 출력
        private void UpdateActionChanges()
        {
            if (ChangedActions.Count <= 0) return;

            StateInfo = $"딜레이 변경점 {ChangedActions.Count}개 정리중...";
            StateDetail = "스킬 변경점을 툴팁 이미지로 출력중...";

            for (int i = 0; i < 2; i++) // 0: New, 1: Old
            {
                var skill_wz = PluginManager.FindWz(Wz_Type.Skill, WzFileNewOld[i]);
                foreach (var skill_img in skill_wz?.Nodes ?? new Wz_Node.WzNodeCollection(null))
                {
                    if (!Regex.Match(skill_img.Text, @"^\d+[.]img$").Success) continue;

                    var skill_node = skill_img.FindNodeByPath("skill", true);
                    foreach (var skill in skill_node?.Nodes ?? new Wz_Node.WzNodeCollection(null))
                    {
                        if (!int.TryParse(skill.Text, out int skill_id)) continue;

                        var action_node = skill.FindNodeByPath("action");
                        foreach (var action in action_node?.Nodes ?? new Wz_Node.WzNodeCollection(null))
                        {
                            var action_str = action.GetValueEx<string>(null);
                            if (!string.IsNullOrEmpty(action_str) && ChangedActions.ContainsKey(action_str))
                            {
                                ChangedActions[action_str].Add(skill_id);
                            }
                        }
                    }
                }
            }
            foreach (var kv in ChangedActions)
            {
                var action = kv.Key;
                var ids = kv.Value;
                foreach (var id in ids)
                {
                    if (!OutputSkillTooltipIDs.Contains(id))
                    {
                        OutputSkillTooltipIDs.Add(id);
                        DiffSkillTags[id] = new HashSet<string>();
                    }

                    if (!DiffSkillTags[id].Contains(action))
                    {
                        DiffSkillTags[id].Add(action);
                    }
                }
            }
            ChangedActions.Clear();
        }

        private void SaveSkillTooltip(string tooltipPath)
        {
            UpdateActionChanges();
            SkillTooltipRender2[] tooltipRenderNewOld = new SkillTooltipRender2[2];
            int count = 0;
            int allCount = OutputSkillTooltipIDs.Count;

            for (int i = 0; i < 2; i++) // 0: New, 1: Old
            {
                tooltipRenderNewOld[i] = new SkillTooltipRender2();
                tooltipRenderNewOld[i].StringLinker = this.StringLinkerNewOld[i];
                tooltipRenderNewOld[i].ShowObjectID = true;
                tooltipRenderNewOld[i].ShowDelay = true;
                tooltipRenderNewOld[i].ShowArea = true;
                tooltipRenderNewOld[i].ShowReqSkill = CharaSimConfig.Default.Skill.ShowReqSkill;
                tooltipRenderNewOld[i].SourceWzNode = WzNewOld[i];
                tooltipRenderNewOld[i].SourceWzFile = WzFileNewOld[i];
                tooltipRenderNewOld[i].DiffSkillTags = this.DiffSkillTags;
                tooltipRenderNewOld[i].IgnoreEvalError = true;
                tooltipRenderNewOld[i].LevelViewMode = SkillLevelViewMode.CurrentAndNext;
                tooltipRenderNewOld[i].Enable22AniStyle = CharaSimConfig.Default.Misc.Enable22AniStyle;
                tooltipRenderNewOld[i].ShowSkillValuesByJob = true;
                tooltipRenderNewOld[i].CompareMode = true;
            }

            foreach (var skillID in OutputSkillTooltipIDs)
            {
                try
                {
                    StateInfo = string.Format("{0}/{1} 스킬: {2}", ++count, allCount, skillID);
                    StateDetail = "스킬 변경점을 툴팁 이미지로 출력중...";

                    string nodePath = skillID / 10000000 == 8 ? $@"{(skillID / 100):D3}.img\skill\{skillID:D7}"
                        : $@"{(skillID / 10000):D3}.img\skill\{skillID:D7}";
                    int nullIdx = 0;

                    // 변경 전후 툴팁 이미지 생성
                    for (int i = 0; i < 2; i++) // 0: New, 1: Old
                    {
                        Skill skill = Skill.CreateFromNode(PluginManager.FindWz($@"Skill\{nodePath}", WzFileNewOld[i]), PluginManager.FindWz, WzFileNewOld[i]) ??
                            (Skill.CreateFromNode(PluginManager.FindWz($@"Skill001\{nodePath}", WzFileNewOld[i]), PluginManager.FindWz, WzFileNewOld[i]) ??
                            (Skill.CreateFromNode(PluginManager.FindWz($@"Skill002\{nodePath}", WzFileNewOld[i]), PluginManager.FindWz, WzFileNewOld[i]) ??
                            Skill.CreateFromNode(PluginManager.FindWz($@"Skill003\{nodePath}", WzFileNewOld[i]), PluginManager.FindWz, WzFileNewOld[i])));

                        if (skill != null)
                        {
                            skill.Level = skill.MaxLevel;
                        }
                        else
                        {
                            nullIdx |= i + 1;
                        }
                        tooltipRenderNewOld[i].Skill = skill;
                    }

                    SaveTooltip(tooltipRenderNewOld[0], tooltipRenderNewOld[1], nullIdx, tooltipPath, skillID, "스킬");
                }
                catch
                {
                    ExceptionTooltipIDs.Add(skillID);
                    continue;
                }
            }
            OutputSkillTooltipIDs.Clear();
            DiffSkillTags.Clear();
        }

        // 변경된 아이템 툴팁 출력
        private void SaveItemTooltip(string tooltipPath)
        {
            TooltipRender[] tooltipRenderNewOld = new TooltipRender[2];
            int count = 0;
            int allCount = OutputItemTooltipIDs.Count;

            for (int i = 0; i < 2; i++) // 0: New, 1: Old
            {
                if (CharaSimConfig.Default.Misc.Enable22AniStyle)
                {
                    tooltipRenderNewOld[i] = new ItemTooltipRender22();
                    tooltipRenderNewOld[i].StringLinker = this.StringLinkerNewOld[i];
                    tooltipRenderNewOld[i].ShowObjectID = true;
                    (tooltipRenderNewOld[i] as ItemTooltipRender22).LinkRecipeInfo = true;
                    (tooltipRenderNewOld[i] as ItemTooltipRender22).LinkRecipeItem = true;
                    (tooltipRenderNewOld[i] as ItemTooltipRender22).ShowLevelOrSealed = true;
                    (tooltipRenderNewOld[i] as ItemTooltipRender22).CompareMode = true;
                    tooltipRenderNewOld[i].SourceWzFile = WzFileNewOld[i];
                    (tooltipRenderNewOld[i] as ItemTooltipRender22).CosmeticHairColor = CharaSimConfig.Default.Item.CosmeticHairColor;
                    (tooltipRenderNewOld[i] as ItemTooltipRender22).CosmeticFaceColor = CharaSimConfig.Default.Item.CosmeticFaceColor;
                    (tooltipRenderNewOld[i] as ItemTooltipRender22).ShowDamageSkin = CharaSimConfig.Default.DamageSkin.ShowDamageSkin;
                    (tooltipRenderNewOld[i] as ItemTooltipRender22).ShowDamageSkinID = CharaSimConfig.Default.DamageSkin.ShowDamageSkinID;
                    (tooltipRenderNewOld[i] as ItemTooltipRender22).UseMiniSizeDamageSkin = CharaSimConfig.Default.DamageSkin.UseMiniSize;
                    (tooltipRenderNewOld[i] as ItemTooltipRender22).AlwaysUseMseaFormatDamageSkin = CharaSimConfig.Default.DamageSkin.AlwaysUseMseaFormat;
                    (tooltipRenderNewOld[i] as ItemTooltipRender22).DisplayUnitOnSingleLine = CharaSimConfig.Default.DamageSkin.DisplayUnitOnSingleLine;
                    (tooltipRenderNewOld[i] as ItemTooltipRender22).DamageSkinNumber = CharaSimConfig.Default.DamageSkin.DamageSkinNumber;
                    (tooltipRenderNewOld[i] as ItemTooltipRender22).ShowCashPurchasePrice = CharaSimConfig.Default.Item.ShowPurchasePrice;
                    (tooltipRenderNewOld[i] as ItemTooltipRender22).LoadedCommoditiesSlot = i;
                }
                else
                {
                    tooltipRenderNewOld[i] = new ItemTooltipRender2();
                    tooltipRenderNewOld[i].StringLinker = this.StringLinkerNewOld[i];
                    tooltipRenderNewOld[i].ShowObjectID = true;
                    (tooltipRenderNewOld[i] as ItemTooltipRender2).LinkRecipeInfo = true;
                    (tooltipRenderNewOld[i] as ItemTooltipRender2).LinkRecipeItem = true;
                    (tooltipRenderNewOld[i] as ItemTooltipRender2).ShowLevelOrSealed = true;
                    (tooltipRenderNewOld[i] as ItemTooltipRender2).CompareMode = true;
                    tooltipRenderNewOld[i].SourceWzFile = WzFileNewOld[i];
                    (tooltipRenderNewOld[i] as ItemTooltipRender2).CosmeticHairColor = CharaSimConfig.Default.Item.CosmeticHairColor;
                    (tooltipRenderNewOld[i] as ItemTooltipRender2).CosmeticFaceColor = CharaSimConfig.Default.Item.CosmeticFaceColor;
                    (tooltipRenderNewOld[i] as ItemTooltipRender2).ShowDamageSkin = CharaSimConfig.Default.DamageSkin.ShowDamageSkin;
                    (tooltipRenderNewOld[i] as ItemTooltipRender2).ShowDamageSkinID = CharaSimConfig.Default.DamageSkin.ShowDamageSkinID;
                    (tooltipRenderNewOld[i] as ItemTooltipRender2).UseMiniSizeDamageSkin = CharaSimConfig.Default.DamageSkin.UseMiniSize;
                    (tooltipRenderNewOld[i] as ItemTooltipRender2).AlwaysUseMseaFormatDamageSkin = CharaSimConfig.Default.DamageSkin.AlwaysUseMseaFormat;
                    (tooltipRenderNewOld[i] as ItemTooltipRender2).DisplayUnitOnSingleLine = CharaSimConfig.Default.DamageSkin.DisplayUnitOnSingleLine;
                    (tooltipRenderNewOld[i] as ItemTooltipRender2).DamageSkinNumber = CharaSimConfig.Default.DamageSkin.DamageSkinNumber;
                    (tooltipRenderNewOld[i] as ItemTooltipRender2).ShowCashPurchasePrice = CharaSimConfig.Default.Item.ShowPurchasePrice;
                    (tooltipRenderNewOld[i] as ItemTooltipRender2).LoadedCommoditiesSlot = i;
                }
            }

            foreach (var itemID in OutputItemTooltipIDs)
            {
                try
                {
                    StateInfo = string.Format("{0}/{1} 아이템: {2}", ++count, allCount, itemID);
                    StateDetail = "아이템 변경점을 툴팁 이미지로 출력중...";

                    string itemType = Item.GetItemType(itemID).ToString();
                    string nodePath = (itemID / 10000 == 500) ? $@"{itemID:D7}.img"
                        : (itemID / 1000 == 3015) ? $@"{(itemID / 100):D6}.img\{itemID:D8}"
                        : (itemID / 10000 == 301) ? $@"{(itemID / 1000):D5}.img\{itemID:D8}"
                        : $@"{(itemID / 10000):D4}.img\{itemID:D8}";
                    int nullIdx = 0;

                    // 변경 전후 툴팁 이미지 생성
                    for (int i = 0; i < 2; i++) // 0: New, 1: Old
                    {
                        Item item = Item.CreateFromNode(PluginManager.FindWz($@"Item\{itemType}\{nodePath}", WzFileNewOld[i]), PluginManager.FindWz, WzFileNewOld[i]);

                        if (item == null)
                        {
                            nullIdx |= i + 1;
                        }
                        if (tooltipRenderNewOld[i] is ItemTooltipRender22)
                            (tooltipRenderNewOld[i] as ItemTooltipRender22).Item = item;
                        else
                            (tooltipRenderNewOld[i] as ItemTooltipRender2).Item = item;
                    }

                    SaveTooltip(tooltipRenderNewOld[0], tooltipRenderNewOld[1], nullIdx, tooltipPath, itemID, "아이템");
                }
                catch
                {
                    ExceptionTooltipIDs.Add(itemID);
                    continue;
                }
            }
            OutputItemTooltipIDs.Clear();
        }

        // 변경된 장비 툴팁 출력
        private void SaveGearTooltip(string tooltipPath)
        {
            TooltipRender[] tooltipRenderNewOld = new TooltipRender[2];
            Wz_Node[] CharaWzNodeNewOld = new Wz_Node[2];
            int count = 0;
            int allCount = OutputGearTooltipIDs.Count;

            for (int i = 0; i < 2; i++) // 0: New, 1: Old
            {
                if (CharaSimConfig.Default.Misc.Enable22AniStyle)
                {
                    tooltipRenderNewOld[i] = new GearTooltipRender22();
                    tooltipRenderNewOld[i].StringLinker = this.StringLinkerNewOld[i];
                    tooltipRenderNewOld[i].ShowObjectID = true;
                    tooltipRenderNewOld[i].SourceWzFile = WzFileNewOld[i];
                    (tooltipRenderNewOld[i] as GearTooltipRender22).ShowLevelOrSealed = true;
                    (tooltipRenderNewOld[i] as GearTooltipRender22).CompareMode = true;
                    (tooltipRenderNewOld[i] as GearTooltipRender22).MaxStar25 = CharaSimConfig.Default.Gear.MaxStar25;
                    (tooltipRenderNewOld[i] as GearTooltipRender22).ShowCosmetic = CharaSimConfig.Default.Gear.ShowCosmetic;
                    (tooltipRenderNewOld[i] as GearTooltipRender22).ShowCashPurchasePrice = CharaSimConfig.Default.Gear.ShowPurchasePrice;
                    (tooltipRenderNewOld[i] as GearTooltipRender22).LoadedCommoditiesSlot = i;
                }
                else
                {
                    tooltipRenderNewOld[i] = new GearTooltipRender2();
                    tooltipRenderNewOld[i].StringLinker = this.StringLinkerNewOld[i];
                    tooltipRenderNewOld[i].ShowObjectID = true;
                    tooltipRenderNewOld[i].SourceWzFile = WzFileNewOld[i];
                    (tooltipRenderNewOld[i] as GearTooltipRender2).ShowLevelOrSealed = true;
                    (tooltipRenderNewOld[i] as GearTooltipRender2).CompareMode = true;
                    (tooltipRenderNewOld[i] as GearTooltipRender2).MaxStar25 = CharaSimConfig.Default.Gear.MaxStar25;
                    (tooltipRenderNewOld[i] as GearTooltipRender2).ShowCosmetic = CharaSimConfig.Default.Gear.ShowCosmetic;
                    (tooltipRenderNewOld[i] as GearTooltipRender2).ShowCashPurchasePrice = CharaSimConfig.Default.Gear.ShowPurchasePrice;
                    (tooltipRenderNewOld[i] as GearTooltipRender2).LoadedCommoditiesSlot = i;
                }
                CharaWzNodeNewOld[i] = PluginManager.FindWz(Wz_Type.Character, WzFileNewOld[i]);
            }

            foreach (var gearID in OutputGearTooltipIDs)
            {
                try
                {
                    StateInfo = string.Format("{0}/{1} 장비: {2}", ++count, allCount, gearID);
                    StateDetail = "장비 변경점을 툴팁 이미지로 출력중...";

                    string nodePath = $@"{gearID:D8}.img";
                    int nullIdx = 0;

                    // 변경 전후 툴팁 이미지 생성
                    for (int i = 0; i < 2; i++) // 0: New, 1: Old
                    {
                        Gear gear = null;
                        foreach (var category in CharaWzNodeNewOld[i]?.Nodes ?? Enumerable.Empty<Wz_Node>())
                        {
                            if (category.Text.ToLower().Contains("canvas")) continue;

                            Wz_Node gearNode = null;
                            if (category.Text.Contains(".img") && category.Text == nodePath)
                            {
                                var img = category.GetValueEx<Wz_Image>(null);
                                if (img != null)
                                {
                                    gearNode = img.TryExtract() ? img.Node : null;
                                }

                                gear = Gear.CreateFromNode(gearNode, PluginManager.FindWz, WzFileNewOld[i]);
                                break;
                            }

                            gearNode = category.FindNodeByPath(nodePath);
                            if (gearNode != null)
                            {
                                var img = gearNode.GetValueEx<Wz_Image>(null);
                                if (img != null)
                                {
                                    gearNode = img.TryExtract() ? img.Node : null;
                                }

                                gear = Gear.CreateFromNode(gearNode, PluginManager.FindWz, WzFileNewOld[i]);
                                break;
                            }
                        }

                        if (gear == null)
                        {
                            nullIdx |= i + 1;
                        }
                        if (tooltipRenderNewOld[i] is GearTooltipRender22)
                            (tooltipRenderNewOld[i] as GearTooltipRender22).Gear = gear;
                        else
                            (tooltipRenderNewOld[i] as GearTooltipRender2).Gear = gear;
                    }

                    SaveTooltip(tooltipRenderNewOld[0], tooltipRenderNewOld[1], nullIdx, tooltipPath, gearID, "장비");
                }
                catch
                {
                    ExceptionTooltipIDs.Add(gearID);
                    continue;
                }
            }
            OutputGearTooltipIDs.Clear();
        }

        // 변경된 맵 툴팁 출력
        private void SaveMapTooltip(string tooltipPath)
        {
            MapTooltipRenderer[] tooltipRenderNewOld = new MapTooltipRenderer[2];
            int count = 0;
            int allCount = OutputMapTooltipIDs.Count;

            for (int i = 0; i < 2; i++) // 0: New, 1: Old
            {
                tooltipRenderNewOld[i] = new MapTooltipRenderer();
                tooltipRenderNewOld[i].StringLinker = this.StringLinkerNewOld[i];
                tooltipRenderNewOld[i].ShowObjectID = true;
                tooltipRenderNewOld[i].ShowMiniMap = true;
                tooltipRenderNewOld[i].ShowMiniMapMob = CharaSimConfig.Default.Map.ShowMiniMapMob;
                tooltipRenderNewOld[i].ShowMiniMapNpc = true;
                tooltipRenderNewOld[i].ShowMiniMapPortal = true;
                tooltipRenderNewOld[i].SourceWzFile = WzFileNewOld[i];
            }

            foreach (var mapID in OutputMapTooltipIDs)
            {
                try
                {
                    StateInfo = string.Format("{0}/{1} 맵: {2}", ++count, allCount, mapID);
                    StateDetail = "맵 변경점을 툴팁 이미지로 출력중...";

                    string nodePath = $@"{mapID:D9}.img";
                    int nullIdx = 0;

                    // 변경 전후 툴팁 이미지 생성
                    for (int i = 0; i < 2; i++) // 0: New, 1: Old
                    {
                        Map map = Map.CreateFromNode(PluginManager.FindWz($@"Map\Map\Map{mapID / 100000000}\{nodePath}", WzFileNewOld[i]), PluginManager.FindWz, WzFileNewOld[i]);

                        if (map == null)
                        {
                            nullIdx |= i + 1;
                        }
                        tooltipRenderNewOld[i].Map = map;
                    }

                    SaveTooltip(tooltipRenderNewOld[0], tooltipRenderNewOld[1], nullIdx, tooltipPath, mapID, "맵", typePicH: 1);
                }
                catch
                {
                    ExceptionTooltipIDs.Add(mapID);
                    continue;
                }
            }
            OutputMapTooltipIDs.Clear();
        }

        // 변경된 몬스터 툴팁 출력
        private void SaveMobTooltip(string tooltipPath)
        {
            MobTooltipRenderer[] tooltipRenderNewOld = new MobTooltipRenderer[2];
            int count = 0;
            int allCount = OutputMobTooltipIDs.Count;

            for (int i = 0; i < 2; i++) // 0: New, 1: Old
            {
                tooltipRenderNewOld[i] = new MobTooltipRenderer();
                tooltipRenderNewOld[i].StringLinker = this.StringLinkerNewOld[i];
                tooltipRenderNewOld[i].ShowObjectID = true;
                tooltipRenderNewOld[i].SourceWzFile = WzFileNewOld[i];
                tooltipRenderNewOld[i].DiffMobTags = this.DiffMobTags;
                tooltipRenderNewOld[i].EnableWorldArchive = this.OutputWorldArchives;
            }

            foreach (var mobID in OutputMobTooltipIDs)
            {
                try
                {
                    StateInfo = string.Format("{0}/{1} 몬스터: {2}", ++count, allCount, mobID);
                    StateDetail = "몬스터 변경점을 툴팁 이미지로 출력중...";

                    string nodePath = $@"{mobID:D7}.img";
                    int nullIdx = 0;

                    // 변경 전후 툴팁 이미지 생성
                    for (int i = 0; i < 2; i++) // 0: New, 1: Old
                    {
                        Mob mob = Mob.CreateFromNode(PluginManager.FindWz($@"Mob\{nodePath}", WzFileNewOld[i]), PluginManager.FindWz, WzFileNewOld[i]);

                        if (mob == null)
                        {
                            nullIdx |= i + 1;
                        }
                        tooltipRenderNewOld[i].MobInfo = mob;
                    }

                    SaveTooltip(tooltipRenderNewOld[0], tooltipRenderNewOld[1], nullIdx, tooltipPath, mobID, "몬스터", typePicH: 3);
                }
                catch
                {
                    ExceptionTooltipIDs.Add(mobID);
                    continue;
                }
            }
            OutputMobTooltipIDs.Clear();
            DiffMobTags.Clear();
        }

        // 변경된 NPC 툴팁 출력
        private void SaveNpcTooltip(string tooltipPath)
        {
            NpcTooltipRenderer[] tooltipRenderNewOld = new NpcTooltipRenderer[2];
            int count = 0;
            int allCount = OutputNpcTooltipIDs.Count;

            for (int i = 0; i < 2; i++) // 0: New, 1: Old
            {
                tooltipRenderNewOld[i] = new NpcTooltipRenderer();
                tooltipRenderNewOld[i].StringLinker = this.StringLinkerNewOld[i];
                tooltipRenderNewOld[i].ShowObjectID = true;
                tooltipRenderNewOld[i].ShowAllIllustAtOnce = CharaSimConfig.Default.Npc.ShowAllIllustAtOnce;
                tooltipRenderNewOld[i].SourceWzFile = WzFileNewOld[i];
                tooltipRenderNewOld[i].EnableWorldArchive = this.OutputWorldArchives;
                tooltipRenderNewOld[i].ShowNpcQuotes = CharaSimConfig.Default.Npc.ShowNpcQuotes;
            }

            foreach (var npcID in OutputNpcTooltipIDs)
            {
                try
                {
                    StateInfo = string.Format("{0}/{1} NPC: {2}", ++count, allCount, npcID);
                    StateDetail = "NPC 변경점을 툴팁 이미지로 출력중...";

                    string nodePath = $@"{npcID:D7}.img";
                    int nullIdx = 0;

                    // 변경 전후 툴팁 이미지 생성
                    for (int i = 0; i < 2; i++) // 0: New, 1: Old
                    {
                        Npc npc = Npc.CreateFromNode(PluginManager.FindWz($@"Npc\{nodePath}", WzFileNewOld[i]), PluginManager.FindWz, WzFileNewOld[i]);

                        if (npc == null)
                        {
                            nullIdx |= i + 1;
                        }
                        tooltipRenderNewOld[i].NpcInfo = npc;
                    }

                    SaveTooltip(tooltipRenderNewOld[0], tooltipRenderNewOld[1], nullIdx, tooltipPath, npcID, "NPC", typePicH: 3);
                }
                catch
                {
                    ExceptionTooltipIDs.Add(npcID);
                    continue;
                }
            }
            OutputNpcTooltipIDs.Clear();
        }

        // 변경된 퀘스트 툴팁 출력
        private void SaveQuestTooltip(string tooltipPath)
        {
            QuestTooltipRenderer[] tooltipRenderNewOld = new QuestTooltipRenderer[2];
            int count = 0;
            int allCount = OutputQuestTooltipIDs.Count;

            for (int i = 0; i < 2; i++) // 0: New, 1: Old
            {
                tooltipRenderNewOld[i] = new QuestTooltipRenderer();
                tooltipRenderNewOld[i].StringLinker = this.StringLinkerNewOld[i];
                tooltipRenderNewOld[i].ShowObjectID = true;
                tooltipRenderNewOld[i].SourceWzFile = WzFileNewOld[i];
                tooltipRenderNewOld[i].CompareMode = true;
                tooltipRenderNewOld[i].ShowAllStates = true;
            }

            foreach (var questID in OutputQuestTooltipIDs)
            {
                try
                {
                    StateInfo = string.Format("{0}/{1} 퀘스트: {2}", ++count, allCount, questID);
                    StateDetail = "퀘스트 변경점을 툴팁 이미지로 출력중...";

                    string nodePath = $@"{questID}";
                    int nullIdx = 0;

                    // 변경 전후 툴팁 이미지 생성
                    for (int i = 0; i < 2; i++) // 0: New, 1: Old
                    {
                        Quest quest = Quest.CreateFromNode(PluginManager.FindWz($@"Quest\QuestData\{nodePath}.img", WzFileNewOld[i]), PluginManager.FindWz, WzFileNewOld[i])
                            ?? Quest.CreateFromNode(PluginManager.FindWz($@"Quest\QuestInfo.img\{nodePath}", WzFileNewOld[i]), PluginManager.FindWz, WzFileNewOld[i], questID);

                        if (quest == null)
                        {
                            nullIdx |= i + 1;
                        }
                        tooltipRenderNewOld[i].Quest = quest;
                    }

                    SaveTooltip(tooltipRenderNewOld[0], tooltipRenderNewOld[1], nullIdx, tooltipPath, questID, "퀘스트");
                }
                catch
                {
                    ExceptionTooltipIDs.Add(questID);
                    continue;
                }
            }
            OutputQuestTooltipIDs.Clear();
        }

        // 변경된 업적 툴팁 출력
        private void SaveAchvTooltip(string tooltipPath)
        {
            AchievementTooltipRenderer[] tooltipRenderNewOld = new AchievementTooltipRenderer[2];
            int count = 0;
            int allCount = OutputAchvTooltipIDs.Count;

            for (int i = 0; i < 2; i++) // 0: New, 1: Old
            {
                tooltipRenderNewOld[i] = new AchievementTooltipRenderer();
                tooltipRenderNewOld[i].StringLinker = this.StringLinkerNewOld[i];
                tooltipRenderNewOld[i].ShowObjectID = true;
                tooltipRenderNewOld[i].SourceWzFile = WzFileNewOld[i];
                tooltipRenderNewOld[i].CompareMode = true;
            }

            foreach (var achvID in OutputAchvTooltipIDs)
            {
                try
                {
                    StateInfo = string.Format("{0}/{1} 업적: {2}", ++count, allCount, achvID);
                    StateDetail = "업적 변경점을 툴팁 이미지로 출력중...";

                    string nodePath = $@"{achvID}";
                    int nullIdx = 0;

                    // 변경 전후 툴팁 이미지 생성
                    for (int i = 0; i < 2; i++) // 0: New, 1: Old
                    {
                        Achievement achv = Achievement.CreateFromNode(PluginManager.FindWz($@"Etc\Achievement\AchievementData\{nodePath}.img", WzFileNewOld[i]), PluginManager.FindWz, WzFileNewOld[i]);

                        if (achv == null)
                        {
                            nullIdx |= i + 1;
                        }
                        tooltipRenderNewOld[i].Achievement = achv;
                    }

                    SaveTooltip(tooltipRenderNewOld[0], tooltipRenderNewOld[1], nullIdx, tooltipPath, achvID, "업적");
                }
                catch
                {
                    ExceptionTooltipIDs.Add(achvID);
                    continue;
                }
            }
            OutputAchvTooltipIDs.Clear();
        }

        // 툴팁 이미지 합치기
        private void SaveTooltip(TooltipRender RenderNew, TooltipRender RenderOld, int nullIdx, string tooltipPath, int ID, string tooltipType, string infoText = null, int typePicH = 13)
        {
            Bitmap resultImage = null;
            Graphics g = null;
            string type = "";

            switch (nullIdx)
            {
                case 0: // change
                    type = "변경";
                    Bitmap ImageNew = null;
                    Bitmap ImageOld = null;
                    if (RenderNew is SkillTooltipRender2)
                    {
                        ImageNew = (RenderNew as SkillTooltipRender2).Render(true);
                        ImageOld = (RenderOld as SkillTooltipRender2).Render(true);
                    }
                    else if (RenderNew is MobTooltipRenderer)
                    {
                        ImageNew = (RenderNew as MobTooltipRenderer).Render(true, (RenderOld as MobTooltipRenderer).MobInfo.ElemAttr);
                        ImageOld = (RenderOld as MobTooltipRenderer).Render(true, (RenderNew as MobTooltipRenderer).MobInfo.ElemAttr);
                    }
                    else
                    {
                        ImageNew = RenderNew.Render();
                        ImageOld = RenderOld.Render();
                    }
                    resultImage = new Bitmap(ImageNew.Width + ImageOld.Width, Math.Max(ImageNew.Height, ImageOld.Height));
                    g = Graphics.FromImage(resultImage);

                    g.DrawImage(ImageOld, 0, 0);
                    g.DrawImage(ImageNew, ImageOld.Width, 0);
                    ImageNew.Dispose();
                    ImageOld.Dispose();
                    break;

                case 1: // delete
                    type = "삭제";

                    resultImage = RenderOld.Render();
                    g = Graphics.FromImage(resultImage);
                    break;

                case 2: // add
                    type = "추가";

                    resultImage = RenderNew.Render();
                    g = Graphics.FromImage(resultImage);
                    break;

                default:
                    break;
            }

            if (resultImage == null || g == null)
            {
                return;
            }

            int picH = typePicH;
            if (RenderNew is QuestTooltipRenderer)
            {
                picH = Math.Max(picH, typePicH + (RenderNew as QuestTooltipRenderer).Margin_top);
            }
            if (RenderOld is QuestTooltipRenderer)
            {
                picH = Math.Max(picH, typePicH + (RenderOld as QuestTooltipRenderer).Margin_top);
            }
            GearGraphics.DrawPlainText(g, type, GearGraphics.EquipMDMoris9Font, Color.FromArgb(255, 255, 255), 2, 100, ref picH, 10);

            if (infoText == null)
            {
                infoText = tooltipType == "스킬" ? $"[{(ItemStringHelper.GetJobName(ID / 10000) ?? "기타")}]"
                    : tooltipType == "장비" ? $"[{(ItemStringHelper.GetGearTypeString(Gear.GetGearType(ID)) ?? (ID / 10000 == 170 ? "무기" : "기타"))}]"
                    : tooltipType == "아이템" ? $"[{ItemStringHelper.GetItemCategoryName(Item.GetItemType(ID)) ?? "?"}]" : "";
            }
            string imageName = Path.Combine(tooltipPath, $"{tooltipType}_{ID}{infoText}_{type}.png");
            if (!File.Exists(imageName))
            {
                resultImage.Save(imageName, System.Drawing.Imaging.ImageFormat.Png);
            }
            resultImage.Dispose();
            g.Dispose();
        }

        private static readonly object compareErrorLogLock = new object();

        private static void LogCompareError(string message, Exception error = null)
        {
            try
            {
                string logPath = Path.Combine(AppContext.BaseDirectory, "compare_error.log");
                string entry = $"[{DateTimeOffset.Now:O}] {message}{Environment.NewLine}";
                if (error != null)
                {
                    entry += error + Environment.NewLine;
                }
                lock (compareErrorLogLock)
                {
                    File.AppendAllText(logPath, entry + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            {
                System.Diagnostics.Trace.TraceError("Failed to write compare_error.log: {0}", ex);
            }
        }

        private void HandleSaveTooltipException(string type)
        {
            if (ExceptionTooltipIDs.Count > 0)
            {
                LogCompareError($"{type} 툴팁 생성 실패: {ExceptionTooltipIDs.Count}개. 실패 목록: {string.Join(", ", ExceptionTooltipIDs)}");
                ExceptionTooltipIDs.Clear();
            }
        }

        private void GetActionChanges(Wz_Node node, bool change)
        {
            if (node == null) return;

            Match match = ActionDelayRegex.Match(node.FullPathToFile);
            if (match.Success)
            {
                string action = match.Groups[1].ToString();

                if (!string.IsNullOrEmpty(action))
                {
                    if (!ChangedActions.ContainsKey(action))
                    {
                        ChangedActions[action] = new HashSet<int>();
                    }
                }
            }
        }

        // 노드에서 스킬 ID 얻기
        private void GetSkillID(Wz_Node node, bool change, bool isUnityClient = false, int sourceIndex = 0)
        {
            if (node == null) return;

            Match match = GetTooltipStringRegexes(isUnityClient, sourceIndex).Skill.Match(node.FullPathToFile); // 스트링 확인
            string tag = null;

            if (!match.Success)
            {
                match = SkillAttackInfoRegex.Match(node.FullPathToFile); // attackInfo 확인
                if (match.Success)
                {
                    tag = $"attackInfo/{match.Groups[2]}/{match.Groups[3]}";
                }
            }

            if (!match.Success)
            {
                match = SkillCommonRegex.Match(node.FullPathToFile); // 변경점 중 스킬 툴팁 출력할 것들
                if (!match.Success)
                {
                    match = SkillLevelRegex.Match(node.FullPathToFile);
                }
                tag = node.Text;
            }


            if (change && !match.Success)
            {
                match = SkillIconRegex.Match(node.FullPathToFile); // 스킬 아이콘 변경 체크
                tag = null;
            }

            if (!match.Success)
            {
                match = SkillEntryRegex.Match(node.FullPathToFile); // 추가/삭제 확인
                tag = null;
            }

            if (match.Success)
            {
                string skillID = match.Groups[1].ToString();

                if (skillID != null && int.TryParse(skillID, out var id))
                {
                    if (!OutputSkillTooltipIDs.Contains(id))
                    {
                        OutputSkillTooltipIDs.Add(id);
                        DiffSkillTags[id] = new HashSet<string>();
                    }

                    if (tag != null && !DiffSkillTags[id].Contains(tag))
                    {
                        DiffSkillTags[id].Add(tag);
                    }

                    if (match.Groups.Count > 2 && match.Groups[2].ToString() == "action")
                    {
                        var action_str = node.GetValueEx<string>(null);
                        if (!string.IsNullOrEmpty(action_str) && !DiffSkillTags[id].Contains(action_str))
                        {
                            DiffSkillTags[id].Add(action_str);
                        }
                    }
                }
            }
        }

        // 노드에서 아이템 ID 얻기
        private void GetItemID(Wz_Node node, bool change, bool isUnityClient = false, int sourceIndex = 0)
        {
            if (node == null) return;

            Match match = GetTooltipStringRegexes(isUnityClient, sourceIndex).Item.Match(node.FullPathToFile); // 스트링 확인
            bool isUnityItemString = isUnityClient && match.Groups["unityItem"].Success;

            if (!match.Success)
            {
                match = ItemEntryRegex.Match(node.FullPathToFile); // 추가/삭제 확인
                if (!match.Success)
                {
                    match = PetEntryRegex.Match(node.FullPathToFile);
                }
            }

            if (change && !match.Success)
            {
                match = ItemIconRegex.Match(node.FullPathToFile); // 아이콘 변경 체크
                if (!match.Success)
                {
                    match = PetIconRegex.Match(node.FullPathToFile);
                }
            }

            if (match.Success)
            {
                string itemID = match.Groups[1].ToString();

                if (itemID != null && int.TryParse(itemID, out var id)
                    && (!isUnityItemString || id >= 2000000))
                {
                    if (!OutputItemTooltipIDs.Contains(id))
                    {
                        OutputItemTooltipIDs.Add(id);
                    }
                }
            }
        }

        // 노드에서 장비 ID 얻기
        private void GetGearID(Wz_Node node, bool change, bool isUnityClient = false, int sourceIndex = 0)
        {
            if (node == null) return;

            Match match = GetTooltipStringRegexes(isUnityClient, sourceIndex).Gear.Match(node.FullPathToFile); // 스트링 확인
            bool isUnityItemString = isUnityClient && match.Groups["unityItem"].Success;

            if (!match.Success)
            {
                match = GearEntryRegex.Match(node.FullPathToFile); // 추가/삭제 확인
            }

            if (!match.Success)
            {
                match = GearInfoRegex.Match(node.FullPathToFile); // 변경점 중 장비 툴팁 출력할 것들
            }

            if (change && !match.Success)
            {
                match = GearIconRegex.Match(node.FullPathToFile); // 아이콘 변경 체크
            }

            if (match.Success)
            {
                string gearID = match.Groups[1].ToString();

                if (gearID != null && int.TryParse(gearID, out var id)
                    && (!isUnityItemString || id < 2000000))
                {
                    if (!OutputGearTooltipIDs.Contains(id))
                    {
                        OutputGearTooltipIDs.Add(id);
                    }
                }
            }
        }

        // 노드에서 맵 ID 얻기
        private void GetMapID(Wz_Node node, bool change, bool isUnityClient = false, int sourceIndex = 0)
        {
            if (node == null) return;

            Match match = GetTooltipStringRegexes(isUnityClient, sourceIndex).Map.Match(node.FullPathToFile); // 스트링 확인

            if (!match.Success)
            {
                match = MapInfoRegex.Match(node.FullPathToFile); // 변경점 중 툴팁 출력할 것들
            }

            if (change && !match.Success)
            {
                match = MapIconRegex.Match(node.FullPathToFile); // 아이콘 변경 체크
            }

            if (!match.Success)
            {
                match = MapEntryRegex.Match(node.FullPathToFile); // 추가/삭제 확인
            }

            if (!match.Success)
            {
                match = MapLocationRegex.Match(node.FullPathToFile); // 위치 확인
            }

            if (match.Success)
            {
                string mapID = match.Groups[1].ToString();

                if (mapID != null && int.TryParse(mapID, out var id))
                {
                    if (!OutputMapTooltipIDs.Contains(id))
                    {
                        OutputMapTooltipIDs.Add(id);
                    }
                }
            }
        }

        // 노드에서 몬스터 ID 얻기
        private void GetMobID(Wz_Node node, bool change, bool isUnityClient = false, int sourceIndex = 0)
        {
            if (node == null) return;

            Match match = GetTooltipStringRegexes(isUnityClient, sourceIndex).Mob.Match(node.FullPathToFile); // 스트링 확인
            string tag = null;

            if (!match.Success)
            {
                match = MobInfoRegex.Match(node.FullPathToFile); // 변경점 중 툴팁 출력할 것들
                tag = node.Text;
            }

            if (!match.Success)
            {
                match = MobEntryRegex.Match(node.FullPathToFile); // 추가/삭제 확인
                tag = null;
            }

            if (!match.Success)
            {
                match = MobLocationRegex.Match(node.FullPathToFile); // 위치 확인
                tag = null;
            }

            if (match.Success)
            {
                string mobID = match.Groups[1].ToString();

                if (mobID != null && int.TryParse(mobID, out var id))
                {
                    if (!OutputMobTooltipIDs.Contains(id))
                    {
                        OutputMobTooltipIDs.Add(id);
                        DiffMobTags[id] = new HashSet<string>();
                    }

                    if (tag != null && !DiffMobTags[id].Contains(tag))
                    {
                        DiffMobTags[id].Add(tag);
                    }
                }
            }

            if (!match.Success && this.OutputWorldArchives)
            {
                match = MobWorldArchiveRegex.Match(node.FullPathToFile); // 월드 아카이브 확인
                if (match.Success)
                {
                    IEnumerable<int> ids = (node.ParentNode?.FindNodeByPath("id")?.Nodes ?? new Wz_Node.WzNodeCollection(null)).Select(node => node.GetValueEx<int>(0)).Distinct();
                    foreach (var id in ids)
                    {
                        if (!OutputMobTooltipIDs.Contains(id))
                        {
                            OutputMobTooltipIDs.Add(id);
                            DiffMobTags[id] = new HashSet<string>();
                        }
                    }
                }
            }
        }

        // 노드에서 NPC ID 얻기
        private void GetNpcID(Wz_Node node, bool change, bool isUnityClient = false, int sourceIndex = 0)
        {
            if (node == null) return;

            Match match = GetTooltipStringRegexes(isUnityClient, sourceIndex).Npc.Match(node.FullPathToFile); // 스트링 확인

            if (!match.Success)
            {
                match = NpcEntryRegex.Match(node.FullPathToFile); // 추가/삭제 확인
            }

            if (!match.Success)
            {
                match = NpcLocationRegex.Match(node.FullPathToFile); // 위치 확인
            }

            if (match.Success)
            {
                string npcID = match.Groups[1].ToString();

                if (npcID != null && int.TryParse(npcID, out var id))
                {
                    if (!OutputNpcTooltipIDs.Contains(id))
                    {
                        OutputNpcTooltipIDs.Add(id);
                    }
                }
            }

            if (!match.Success && this.OutputWorldArchives)
            {
                match = NpcWorldArchiveRegex.Match(node.FullPathToFile); // 월드 아카이브 확인
                if (match.Success)
                {
                    IEnumerable<int> ids = (node.ParentNode?.FindNodeByPath("id")?.Nodes ?? new Wz_Node.WzNodeCollection(null)).Select(node => node.GetValueEx<int>(0)).Distinct();
                    foreach (var id in ids)
                    {
                        if (!OutputNpcTooltipIDs.Contains(id))
                        {
                            OutputNpcTooltipIDs.Add(id);
                        }
                    }
                }
            }
        }

        // 노드에서 퀘스트 ID 얻기
        private void GetQuestID(Wz_Node node, bool change, bool isUnityClient = false)
        {
            if (node == null || change) return; // 변경은 확인하지 않음 // 추가,삭제만 확인

            Match match = QuestInfoEntryRegex.Match(node.FullPathToFile);

            if (!match.Success)
            {
                match = QuestDataEntryRegex.Match(node.FullPathToFile);
            }

            if (match.Success)
            {
                var questID = match.Groups[1].Value;

                if (questID != null && int.TryParse(questID, out var id))
                {
                    if (!OutputQuestTooltipIDs.Contains(id))
                    {
                        OutputQuestTooltipIDs.Add(id);
                    }
                }
            }
        }

        // 노드에서 업적 ID 얻기
        private void GetAchvID(Wz_Node node, bool change, bool isUnityClient = false)
        {
            if (node == null) return;

            Match match = AchievementEntryRegex.Match(node.FullPathToFile);

            if (!match.Success)
            {
                match = AchievementInfoRegex.Match(node.FullPathToFile);
            }

            if (!match.Success)
            {
                match = AchievementMissionRegex.Match(node.FullPathToFile);
            }

            if (!match.Success)
            {
                match = AchievementRewardRegex.Match(node.FullPathToFile);
            }

            if (match.Success)
            {
                var achvID = match.Groups[1].Value;

                if (achvID != null && int.TryParse(achvID, out var id))
                {
                    if (!OutputAchvTooltipIDs.Contains(id))
                    {
                        OutputAchvTooltipIDs.Add(id);
                    }
                }
            }
        }

        // 캐시 아이템 가격 변경 확인
        private void CompareCommodities()
        {
            var commodities_new = CharaSimLoader.LoadedCommodityPricesByItemId[0];
            var commodities_old = CharaSimLoader.LoadedCommodityPricesByItemId[1];

            var key_new = commodities_new.Keys;
            var key_old = commodities_old.Keys;

            var added = key_new.Except(key_old).ToList();
            var removed = key_old.Except(key_new).ToList();
            List<int> ids = new List<int>();
            ids.AddRange(added);
            ids.AddRange(removed);

            var common = key_new.Intersect(key_old);
            foreach (var id in common)
            {
                if (commodities_new.TryGetValue(id, out var commodity_new) && commodities_old.TryGetValue(id, out var commodity_old) && CommodityPriceChanged(commodity_new, commodity_old))
                {
                    ids.Add(id);
                }
            }

            foreach (var id in ids)
            {
                if (id >= 2000000 && OutputItemTooltip) // item
                {
                    if (!OutputItemTooltipIDs.Contains(id))
                    {
                        OutputItemTooltipIDs.Add(id);
                    }
                }
                else if (OutputGearTooltip) // gear
                {
                    if (!OutputGearTooltipIDs.Contains(id))
                    {
                        OutputGearTooltipIDs.Add(id);
                    }
                }
            }
        }

        private bool CommodityPriceChanged(IReadOnlyList<CommodityPriceInfo> commodity_new, IReadOnlyList<CommodityPriceInfo> commodity_old)
        {
            if (commodity_new.Count != commodity_old.Count)
                return true;

            for (int i = 0; i < commodity_new.Count; i++) // Sorted in CharaSimLoader
            {
                if (commodity_new[i] != commodity_old[i])
                {
                    return true;
                }
            }
            return false;
        }

        private void CompareImg(Wz_Image imgNew, Wz_Image imgOld, string imgName, string anchorName, string menuAnchorName, string outputDir, StreamWriter writer)
        {
            if (this.isUnityClient)
            {
                this.OutputUnityImageAction(imgNew, imgOld, writer,
                    output => this.CompareImgCore(imgNew, imgOld, imgName, anchorName, menuAnchorName, outputDir, output));
                return;
            }
            this.CompareImgCore(imgNew, imgOld, imgName, anchorName, menuAnchorName, outputDir, writer);
        }

        private void CompareImgCore(Wz_Image imgNew, Wz_Image imgOld, string imgName, string anchorName, string menuAnchorName, string outputDir, StreamWriter sw)
        {
            StateDetail = "img 구조 분석중";
            if (!imgNew.TryExtract() || !imgOld.TryExtract())
                return;
            StateDetail = "img 비교중";
            List<CompareDifference> diffList = new List<CompareDifference>(Comparer.Compare(imgNew.Node, imgOld.Node));
            StringBuilder sb = new StringBuilder();
            int[] count = new int[3];
            StateDetail = "총 " + diffList.Count + "개의 변경사항 발견, 합산중";
            foreach (var diff in diffList)
            {
                int idx = -1;
                string fullPath = null;
                string fullPathToFile = null;
                switch (diff.DifferenceType)
                {
                    case DifferenceType.Changed:
                        idx = 0;
                        fullPath = diff.NodeNew.FullPath;
                        fullPathToFile = diff.NodeNew.FullPathToFile;
                        break;
                    case DifferenceType.Append:
                        idx = 1;
                        fullPath = diff.NodeNew.FullPath;
                        fullPathToFile = diff.NodeNew.FullPathToFile;
                        break;
                    case DifferenceType.Remove:
                        idx = 2;
                        fullPath = diff.NodeOld.FullPath;
                        fullPathToFile = diff.NodeOld.FullPathToFile;
                        break;
                }
                var pageDifferences = this.isUnityClient ? this.GetUnityCanvasPageDifferences(diff.NodeNew, diff.NodeOld) : null;
                sb.AppendFormat("<tr class=\"r{0}\">", idx);
                sb.AppendFormat("<td>{0}</td>", fullPath ?? " ");
                sb.AppendFormat("<td>{0}</td>", OutputCompareNodeValue(fullPathToFile, diff.NodeNew, 0, outputDir, pageDifferences) ?? " ");
                sb.AppendFormat("<td>{0}</td>", OutputCompareNodeValue(fullPathToFile, diff.NodeOld, 1, outputDir, pageDifferences) ?? " ");
                sb.AppendLine("</tr>");
                count[idx]++;

                if (this.isUnityClient)
                {
                    this.CollectUnityTooltipIDs(fullPathToFile, diff.NodeNew, diff.NodeOld, idx == 0);
                }
                else
                {
                    // 변경된 툴팁 출력
                    if (OutputSkillTooltip)
                    {
                        if (imgName.StartsWith("Skill") || imgName.StartsWith("String"))
                        {
                            GetSkillID(diff.NodeNew, idx == 0 ? true : false);
                            GetSkillID(diff.NodeOld, idx == 0 ? true : false);
                        }
                        if (imgName.StartsWith("Character\\00002000.img"))
                        {
                            GetActionChanges(diff.NodeNew, idx == 0 ? true : false);
                            GetActionChanges(diff.NodeOld, idx == 0 ? true : false);
                        }
                    }
                    if (OutputItemTooltip && (imgName.StartsWith("Item") || imgName.StartsWith("String")))
                    {
                        GetItemID(diff.NodeNew, idx == 0 ? true : false);
                        GetItemID(diff.NodeOld, idx == 0 ? true : false);
                    }
                    if (OutputGearTooltip && (imgName.StartsWith("Character") || imgName.StartsWith("String")))
                    {
                        GetGearID(diff.NodeNew, idx == 0 ? true : false);
                        GetGearID(diff.NodeOld, idx == 0 ? true : false);
                    }
                    if (OutputMapTooltip && (imgName.StartsWith("Etc") || imgName.StartsWith("Map") || imgName.StartsWith("String")))
                    {
                        GetMapID(diff.NodeNew, idx == 0 ? true : false);
                        GetMapID(diff.NodeOld, idx == 0 ? true : false);
                    }
                    if (OutputMobTooltip && (imgName.StartsWith("Etc") || imgName.StartsWith("Mob") || imgName.StartsWith("String")))
                    {
                        GetMobID(diff.NodeNew, idx == 0 ? true : false);
                        GetMobID(diff.NodeOld, idx == 0 ? true : false);
                    }
                    if (OutputNpcTooltip && (imgName.StartsWith("Etc") || imgName.StartsWith("Npc") || imgName.StartsWith("String")))
                    {
                        GetNpcID(diff.NodeNew, idx == 0 ? true : false);
                        GetNpcID(diff.NodeOld, idx == 0 ? true : false);
                    }
                    if (OutputQuestTooltip && (imgName.Contains("QuestInfo") || imgName.Contains("QuestData")))
                    {
                        GetQuestID(diff.NodeNew, idx == 0 ? true : false);
                        GetQuestID(diff.NodeOld, idx == 0 ? true : false);
                    }
                    if (OutputAchvTooltip && (imgName.StartsWith("Etc") && imgName.Contains("Achievement") && !imgName.Contains("_Canvas")))
                    {
                        GetAchvID(diff.NodeNew, idx == 0 ? true : false);
                        GetAchvID(diff.NodeOld, idx == 0 ? true : false);
                    }
                }
            }
            StateDetail = "문서 출력중";
            bool noChange = diffList.Count <= 0;
            sw.WriteLine("<table class=\"img{0}\">", noChange ? " noChange" : "");
            sw.WriteLine("<tr><th colspan=\"3\"><a name=\"{1}\">{0}</a> 변경:{2} 추가:{3} 제거:{4}</th></tr>",
                imgName, anchorName, count[0], count[1], count[2]);
            sw.WriteLine(sb.ToString());
            sw.WriteLine("<tr><td colspan=\"3\"><a href=\"#{1}\">{0}</a></td></tr>", "돌아가기", menuAnchorName);
            sw.WriteLine("</table>");
            if (!this.isUnityClient)
            {
                imgNew.Unextract();
                imgOld.Unextract();
            }
            sb = null;
        }

        private void OutputImg(Wz_Image image, DifferenceType type, string name, string anchor, string menu, string outputDir, StreamWriter writer)
        {
            if (this.isUnityClient)
            {
                this.OutputUnityImageAction(type == DifferenceType.Remove ? null : image, type == DifferenceType.Remove ? image : null,
                    writer, output => this.OutputImgCore(image, type, name, anchor, menu, outputDir, output));
                return;
            }
            this.OutputImgCore(image, type, name, anchor, menu, outputDir, writer);
        }

        private void OutputImgCore(Wz_Image img, DifferenceType diffType, string imgName, string anchorName, string menuAnchorName, string outputDir, StreamWriter sw)
        {
            StateDetail = "img 구조 분석중";
            if (!img.TryExtract())
                return;

            int idx = 0; ;
            switch (diffType)
            {
                case DifferenceType.Changed:
                    idx = 0;
                    break;
                case DifferenceType.Append:
                    idx = 1;
                    break;
                case DifferenceType.Remove:
                    idx = 2;
                    break;
            }
            Action<Wz_Node> fnOutput = null;
            fnOutput = node =>
            {
                if (node != null)
                {
                    string fullPath = node.FullPath;
                    string fullPathToFile = node.FullPathToFile;
                    sw.Write("<tr class=\"r{0}\">", idx);
                    sw.Write("<td>{0}</td>", fullPath ?? " ");
                    sw.Write("<td>{0}</td>", OutputCompareNodeValue(fullPathToFile, node, 0, outputDir) ?? " ");
                    sw.WriteLine("</tr>");

                    if (this.isUnityClient)
                    {
                        this.CollectUnityTooltipIDs(fullPathToFile, diffType == DifferenceType.Remove ? null : node, diffType == DifferenceType.Remove ? node : null, idx == 0);
                    }
                    else
                    {
                        // 변경된 툴팁 출력
                        if (OutputSkillTooltip)
                        {
                            if (imgName.StartsWith("Skill") || imgName.StartsWith("String"))
                            {
                                GetSkillID(node, idx == 0 ? true : false);
                            }
                            if (imgName.StartsWith("Character\\00002000.img"))
                            {
                                GetActionChanges(node, idx == 0 ? true : false);
                            }
                        }
                        if (OutputItemTooltip && (imgName.StartsWith("Item") || imgName.StartsWith("String")))
                        {
                            GetItemID(node, idx == 0 ? true : false);
                        }
                        if (OutputGearTooltip && (imgName.StartsWith("Character") || imgName.StartsWith("String")))
                        {
                            GetGearID(node, idx == 0 ? true : false);
                        }
                        if (OutputMapTooltip && (imgName.StartsWith("Etc") || imgName.StartsWith("Map") || imgName.StartsWith("String")))
                        {
                            GetMapID(node, idx == 0 ? true : false);
                        }
                        if (OutputMobTooltip && (imgName.StartsWith("Etc") || imgName.StartsWith("Mob") || imgName.StartsWith("String")))
                        {
                            GetMobID(node, idx == 0 ? true : false);
                        }
                        if (OutputNpcTooltip && (imgName.StartsWith("Etc") || imgName.StartsWith("Npc") || imgName.StartsWith("String")))
                        {
                            GetNpcID(node, idx == 0 ? true : false);
                        }
                        if (OutputQuestTooltip && (imgName.Contains("QuestInfo") || imgName.Contains("QuestData")))
                        {
                            GetQuestID(node, idx == 0 ? true : false);
                        }
                        if (OutputAchvTooltip && (imgName.StartsWith("Etc") && imgName.Contains("Achievement") && !imgName.Contains("_Canvas")))
                        {
                            GetAchvID(node, idx == 0 ? true : false);
                        }
                    }

                    if (node.Nodes.Count > 0)
                    {
                        foreach (Wz_Node child in node.Nodes)
                        {
                            fnOutput(child);
                        }
                    }
                }
            };

            StateDetail = "img 구조 출력중";
            sw.WriteLine("<table class=\"img\">");
            sw.WriteLine("<tr><th colspan=\"2\"><a name=\"{1}\">{0}</a></th></tr>", imgName, anchorName);
            fnOutput(img.Node);
            sw.WriteLine("<tr><td colspan=\"2\"><a href=\"#{1}\">{0}</a></td></tr>", "돌아가기", menuAnchorName);
            sw.WriteLine("</table>");
            if (!this.isUnityClient)
            {
                img.Unextract();
            }
        }

        private string OutputCompareNodeValue(string path, Wz_Node node, int column, string outputDir,
            IReadOnlyList<UnityFileComparer.CanvasPageDifference> pageDifferences = null)
        {
            if (this.isUnityClient && pageDifferences != null)
            {
                return this.OutputUnityCanvasPageDifferences(path, column, outputDir, pageDifferences);
            }
            return this.isUnityClient ? this.OutputUnityNodeValue(path, node, column, outputDir) : this.OutputNodeValue(path, node, column, outputDir);
        }

        protected virtual string OutputNodeValue(string fullPath, Wz_Node value, int col, string outputDir)
        {
            if (value == null)
                return null;

            Wz_Node linkNode;
            if ((linkNode = value.GetLinkedSourceNode(PluginBase.PluginManager.FindWz, value.GetNodeWzFile(), recursive: false)) != value)
            {
                return "(link) " + OutputNodeValue(fullPath, linkNode, col, outputDir);
            }

            switch (value.Value)
            {
                case Wz_Png png:
                    if (OutputPng)
                    {
                        char[] invalidChars = Path.GetInvalidFileNameChars();
                        string colName = col == 0 ? "new" : (col == 1 ? "old" : col.ToString());
                        string fileName = fullPath.Replace('\\', '.');
                        string suffix = "_" + colName + ".png";
                        string canvas = "_Canvas";

                        if (this.HashPngFileName)
                        {
                            fileName = ToHexString(MD5Hash(fileName));
                            // TODO: save file name mapping to another file? 
                        }
                        else if (Environment.OSVersion.Platform == PlatformID.Win32NT && fileName.Length + suffix.Length > 255)
                        {
                            // force hashing if the file name too long.
                            // TODO: also need to check full file path, we have tested that all existing browsers on Windows cannot load
                            //       local files with excessively long path.
                            fileName = ToHexString(MD5Hash(fileName));
                        }
                        else
                        {
                            for (int i = 0; i < invalidChars.Length; i++)
                            {
                                fileName = fileName.Replace(invalidChars[i], '_');
                            }
                        }

                        fileName = fileName + suffix;
                        string outputDirName = new DirectoryInfo(outputDir).Name;
                        bool isCanvas = fileName.Contains(canvas);
                        if (isCanvas)
                        {
                            outputDir = Path.Combine(outputDir, canvas);
                        }
                        try
                        {
                            if (isCanvas && !Directory.Exists(outputDir))
                            {
                                Directory.CreateDirectory(outputDir);
                            }
                            using (Bitmap bmp = png.ExtractPng())
                            {
                                try
                                {
                                    bmp.Save(Path.Combine(outputDir, fileName), System.Drawing.Imaging.ImageFormat.Png);
                                }
                                catch
                                {
                                    var fileName2 = ToHexString(MD5Hash(fileName)) + suffix;
                                    bmp.Save(Path.Combine(outputDir, fileName2), System.Drawing.Imaging.ImageFormat.Png);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            LogCompareError($"이미지 파일 출력 실패: {fileName}", ex);
                        }
                        return string.Format("<img src=\"{0}/{1}\" />", isCanvas ? Path.Combine(outputDirName, canvas) : outputDirName, Uri.EscapeDataString(fileName));
                    }
                    else
                    {
                        return string.Format("PNG {0}*{1} ({2}B)", png.Width, png.Height, png.DataLength);
                    }

                case Wz_Uol uol:
                    return "(uol) " + uol.Uol;

                case Wz_Vector vector:
                    return string.Format("({0}, {1})", vector.X, vector.Y);

                case Wz_Sound sound:
                    if (OutputPng)
                    {
                        char[] invalidChars = Path.GetInvalidFileNameChars();
                        string colName = col == 0 ? "new" : (col == 1 ? "old" : col.ToString());
                        string filePath = fullPath.Replace('\\', '.') + "_" + colName + ".mp3";

                        for (int i = 0; i < invalidChars.Length; i++)
                        {
                            filePath = filePath.Replace(invalidChars[i].ToString(), null);
                        }

                        byte[] mp3 = sound.ExtractSound();
                        if (mp3 != null)
                        {
                            FileStream fileStream = new FileStream(Path.Combine(outputDir, filePath), FileMode.Create, FileAccess.Write);
                            fileStream.Write(mp3, 0, mp3.Length);
                            fileStream.Close();
                        }
                        return string.Format("<audio controls src=\"{0}\" type=\"audio/mpeg\">오디오 {1}ms\n</audio>", Path.Combine(new DirectoryInfo(outputDir).Name, filePath), sound.Ms);
                    }
                    else
                    {
                        return string.Format("오디오 {0}ms", sound.Ms);
                    }

                case Wz_Convex convex:
                    return string.Format("convex {0}", string.Join(" ", convex.Points.Select(vec => $"({vec.X},{vec.Y})")));

                case Wz_RawData rawData:
                    return string.Format("rawdata {0} bytes", rawData.Length);

                case Wz_Video video:
                    return string.Format("video {0} bytes", video.Length);

                case Wz_Image _:
                    return "(img)";

                default:
                    return string.Format("<span title=\"{0}\">{1}</span>", value.Value?.GetType().Name, WebUtility.HtmlEncode(Convert.ToString(value.Value)));
            }
        }

        public virtual void CreateStyleSheet(string outputDir)
        {
            string path = Path.Combine(outputDir, "style.css");
            if (File.Exists(path))
                return;
            StringBuilder css = new StringBuilder();
            css.AppendLine($"body {{ font-size:12px; background-color:{ColorToHex(ColorTable[0])}; color:{ColorToHex(ColorTable[1])}; }}");
            css.AppendLine($"a {{ color:{ColorToHex(ColorTable[8])}; }}");
            css.AppendLine($"p.wzf {{ }}");
            css.AppendLine($"table, tr, th, td {{ border:1px solid #ff8000; border-collapse:collapse; }}");
            css.AppendLine($"table {{ margin-bottom:16px; }}");
            css.AppendLine($"th {{ text-align:left; }}");
            css.AppendLine($"table.lst0 {{ }}");
            css.AppendLine($"table.lst1 {{ }}");
            css.AppendLine($"table.lst2 {{ }}");
            css.AppendLine($"table.img {{ }}");
            css.AppendLine($"table.img tr.r0 {{ background-color:{ColorToHex(ColorTable[2])}; color:{ColorToHex(ColorTable[5])}; }}");
            css.AppendLine($"table.img tr.r1 {{ background-color:{ColorToHex(ColorTable[3])}; color:{ColorToHex(ColorTable[6])}; }}");
            css.AppendLine($"table.img tr.r2 {{ background-color:{ColorToHex(ColorTable[4])}; color:{ColorToHex(ColorTable[7])}; }}");
            css.AppendLine($"table.img.noChange {{ display:none; }}");
            FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write);
            StreamWriter sw = new StreamWriter(fs, Encoding.UTF8);
            sw.Write(css.ToString());
            sw.Flush();
            sw.Close();
        }

        private static byte[] MD5Hash(string text)
        {
            using (var md5 = MD5.Create())
            {
                return md5.ComputeHash(Encoding.UTF8.GetBytes(text));
            }
        }

        private static string ToHexString(byte[] inArray)
        {
            StringBuilder hex = new StringBuilder(inArray.Length * 2);
            foreach (byte b in inArray)
            {
                hex.AppendFormat("{0:x2}", b);
            }
            return hex.ToString();
        }
        
        private static string ColorToHex(Color color)
        {
            return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        }
    }
}
