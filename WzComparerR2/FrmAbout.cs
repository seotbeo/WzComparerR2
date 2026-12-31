using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DevComponents.AdvTree;

namespace WzComparerR2
{
    public partial class FrmAbout : DevComponents.DotNetBar.Office2007Form
    {
        public FrmAbout()
        {
            InitializeComponent();
#if NET6_0_OR_GREATER
            // https://learn.microsoft.com/en-us/dotnet/core/compatibility/fx-core#controldefaultfont-changed-to-segoe-ui-9pt
            this.Font = new Font("굴림", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(129)));
#endif

            this.lblClrVer.Text = string.Format("{0} ({1})", Environment.Version, RuntimeInformation.ProcessArchitecture);
            this.lblAsmVer.Text = GetAsmVersion().ToString();
            this.lblFileVer.Text = GetFileVersion().ToString();
            this.lblCopyright.Text = GetAsmCopyright().ToString();
            GetPluginInfo();
            using (var stream = typeof(FrmAbout).Assembly.GetManifestResourceStream("WzComparerR2.LICENSE"))
            using (var reader = new System.IO.StreamReader(stream, Encoding.UTF8))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    Node node = new Node(string.IsNullOrEmpty(line) ? " " : line);
                    node.Cells[0].StyleNormal = this.licenseStyle;
                    this.advTreeLicense.Nodes.Add(node);
                }
            }
        }

        private Version GetAsmVersion()
        {
            return this.GetType().Assembly.GetName().Version;
        }

        private string GetFileVersion()
        {
            return this.GetAsmAttr<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? this.GetAsmAttr<AssemblyFileVersionAttribute>()?.Version;
        }

        private string GetAsmCopyright()
        {
            return this.GetAsmAttr<AssemblyCopyrightAttribute>()?.Copyright;
        }

        private void GetPluginInfo()
        {
            this.advTree1.Nodes.Clear();

            this.advTree1.Nodes.Add(new Node("KMS <font color=\"#808080\">v6.0.0</font>"));

            foreach (var contribution in new[]
            {
                Tuple.Create("[KMS] 각종 기능 추가, 최종 번역", "@KENNYSOFT"),
                Tuple.Create("[KMS] 각종 기능 추가", "섣버@seotbeo"),
                Tuple.Create("[KMS] 각종 기능 추가(GMS)", "@PirateIzzy"),
                Tuple.Create("[KMS] 각종 기능 추가(JMS/TMS)", "@HikariCalyx"),
                Tuple.Create("[KMS] 문구 번역", "슈린냥"),
                Tuple.Create("[KMS] 문구 오류 제보", "인소야닷컴 실버"),
                Tuple.Create("[KMS] 문구 오류 제보", "jusir_@naver.com"),
                Tuple.Create("[KMS] 장비 툴팁 오류 제보", "@Sunaries"),
                Tuple.Create("[KMS] 중복 착용 불가 문구 오류 제보", "인소야닷컴 진류"),
                Tuple.Create("[KMS] 아바타 저장 기능 추가", "@craftingmod"),
                Tuple.Create("[KMS] 아바타 불러오기 오류 제보", "인소야닷컴 일감"),
                Tuple.Create("[KMS] 파일 저장시 이름 규칙 오류 제보", "@mabooky"),
                Tuple.Create("[KMS] 아바타 하이레프 귀 오류 제보", "메이플인벤 누리신드롬"),
                Tuple.Create("[KMS] 각종 오류 제보, GMS 정보 제공", "@Sunaries"),
                Tuple.Create("[KMS] 사용 가능 직업 문구 오류 제보", "@tanyoucai"),
                Tuple.Create("[KMS] 퀘스트 상태 파티클 미적용 오류 제보", "메이플인벤 펄더"),
                Tuple.Create("[KMS] 아바타 오류 제보", "@giraffebin"),
                Tuple.Create("[KMS] 문구, 툴팁 위치 오류 수정 및 제보, 창 크기 저장 기능, 카인 지원 추가", "@OniOniOn-"),
                Tuple.Create("[KMS] 패치와 함께 비교시 오류 제보", "@lowrt"),
                Tuple.Create("[KMS] 아바타 모두 내보내기 오류 제보", "@pid011"),
                Tuple.Create("[KMS] 툴팁 관련 기능 추가, 오류 수정 및 제보", "@sh-cho"),
                //Tuple.Create("[KMS] 훈장 미리보기 오류 제보, 스크립트 연결 맵 기능 추가", "@seotbeo"),
                Tuple.Create("[KMS] 아바타 믹스 색 조합 방법 구현", "snlt7d"),
            })
            {
                string nodeTxt = string.Format("{0} <font color=\"#808080\">{1}</font>",
                        contribution.Item1,
                        contribution.Item2);
                Node node = new Node(nodeTxt);
                this.advTree1.Nodes.Add(node);
            }

            AddLine();

            if (PluginBase.PluginManager.LoadedPlugins.Count > 0)
            {
                foreach (var plugin in PluginBase.PluginManager.LoadedPlugins)
                {
                    string nodeTxt = string.Format("{0} <font color=\"#808080\">{1} ({2})</font>",
                        plugin.Instance.Name, 
                        plugin.Instance.Version,
                        plugin.Instance.FileVersion);
                    Node node = new Node(nodeTxt);
                    this.advTree1.Nodes.Add(node);
                }
            }
            else
            {
                string nodeTxt = "<font color=\"#808080\">연결된 플러그인 없음</font>";
                Node node = new Node(nodeTxt);
                this.advTree1.Nodes.Add(node);
            }
            
            AddLine();

            {
                var NANUMGOTHIC_SOURCEINFO = "이 프로그램 일부에는 네이버에서 제공한 나눔글꼴이 적용되어 있습니다.";
                Node node = new Node(NANUMGOTHIC_SOURCEINFO);
                this.advTree1.Nodes.Add(node);
            }

            {
                var RESOURCENX_SOURCEINFO = "이 프로그램 일부에 사용된 리소스의 저작권은 NEXON Korea에 있습니다.";
                Node node = new Node(RESOURCENX_SOURCEINFO);
                this.advTree1.Nodes.Add(node);
            }

            foreach (Node node in this.advTree1.Nodes)
            {
                node.Cells[0].StyleNormal = this.elementStyle1;
            }
        }

        private void AddLine()
        {
            this.advTree1.Nodes.Add(new Node());
        }

        private T GetAsmAttr<T>()
        {
            object[] attr = this.GetType().Assembly.GetCustomAttributes(typeof(T), true);
            if (attr != null && attr.Length > 0)
            {
                return (T)attr[0];
            }
            return default(T);
        }
    }
}
