*<s>使用前先大喊 niconiconi! poi! duang!以减少bug发生率</s>*  

<!--
[![Build Status](https://dev.azure.com/kagamiastudio/WzComparerR2/_apis/build/status/Kagamia.WzComparerR2?branchName=master)](https://dev.azure.com/kagamiastudio/WzComparerR2/_build/latest?definitionId=4&branchName=master)

# Maintenance Status

⚠️ The WzComparerR2 project is now in deep maintenance status. This means that only critical bugs or wz file format breaking changes are being considered for inclusion by owner. Expect slow replies to issues.
-->

# WzComparerR2
<!--
这是一个用C# latest/.Net4.62+.Net8组装的冒险岛提取器...  
包含了一些奇怪的机能比如stringWZ搜索 客户端对比 装备模拟 地图模拟等等..  
-->
A MapleStory resource extraction tool built with C#, targeting .NET Framework 4.6.2, .NET 6, and .NET 8.\
Features include String WZ search, client comparison, equipment simulation, map simulation, and more.

<!--
tips: WcR2将尽力维持每周更新，Releases里**不会**提供最稳定版下载，最新版会通过azure-pipeline自动发布。  
links: [\[更新日志\]](https://github.com/Kagamia/WzComparerR2/tree/master/UpdateLogs)  [\[版本计划\]](https://github.com/Kagamia/WzComparerR2/wiki/Roadmap)  [\[最新版下载\]](https://github.com/Kagamia/WzComparerR2/releases/tag/ci-build)
-->

# Modules
<!--
- **WzComparerR2** 主程序
- **WzComparerR2.Common** 一些通用类
- **WzComparerR2.PluginBase** 插件管理器
- **WzComparerR2.WzLib** wz文件读取相关
- **CharaSimResource** 用于装备模拟的资源文件
- **WzComparerR2.LuaConsole** (可选插件)Lua控制台
- **WzComparerR2.MapRender** (可选插件)地图仿真器
- **WzComparerR2.Avatar** (可选插件)纸娃娃
- **WzComparerR2.Network** (可选插件)在线聊天室
-->
<table>
  <tr><td><strong>WzComparerR2</strong></td><td>Main application</td></tr>
  <tr><td><strong>WzComparerR2.Common</strong></td><td>Shared utility classes</td></tr>
  <tr><td><strong>WzComparerR2.PluginBase</strong></td><td>Plugin management framework</td></tr>
  <tr><td><strong>WzComparerR2.WzLib</strong></td><td>wz file reading library</td></tr>
  <tr><td><strong>WzComparerR2.UnityLib</strong></td><td>Library for reading MapleStory Classic World (Unity) client resources and converting them into a wz-like node structure</td></tr>
  <tr><td><strong>CharaSimResource</strong></td><td>Resource files for equipment simulation</td></tr>
  <tr><td><strong>WzComparerR2.LuaConsole</strong></td><td>(Optional plugin) Lua console</td></tr>
  <tr><td><strong>WzComparerR2.MapRender</strong></td><td>(Optional plugin) Map simulator</td></tr>
  <tr><td><strong>WzComparerR2.Avatar</strong></td><td>(Optional plugin) Avatar simulator</td></tr>
  <tr><td><strong>WzComparerR2.Network</strong></td><td>(Optional plugin) Online chat</td></tr>
  <tr><td><strong>WzComparerR2.DB2</strong></td><td>(Optional plugin) Categorized data browser, icon viewer, and image viewer</td></tr>
  <tr><td><strong>WzComparerR2.Updater</strong></td><td>Separate update helper that applies updates to WzComparerR2</td></tr>
</table>

# Prerequisite
- **2.x**: Win7sp1+/.net4.6.2+/dx11.0
- **1.x**: WinXp+/.net2.0+/dx9.0

# Installation
<!--
```sh
git clone --recurse-submodules -j8 git://github.com/Kagamia/WzComparerR2.git
```
-->
```sh
git clone --recurse-submodules -j8 git://github.com/seotbeo/WzComparerR2.git
```
Clone repository with submodules.

# Compile
- vs2022 or higher/.net 8 SDK

# Credits and Acknowledgement
- [**@Kagamia**](https://github.com/Kagamia) for creating the original WzComparerR2 project
- [**@KENNYSOFT**](https://github.com/KENNYSOFT) for creating the Korean fork and providing the basis of this fork
- [**@HikariCalyx**](https://github.com/HikariCalyx) for [WzComparerR2-JMS](https://github.com/HikariCalyx/WzComparerR2-JMS) and [WzComparerR2-NTMS](https://github.com/HCTOrganization/WzComparerR2-NTMS)
- [**@PirateIzzy**](https://github.com/PirateIzzy) for [WzComparerR2-GMS](https://github.com/PirateIzzy/WzComparerR2)
- [**@Elem8100**](https://github.com/Elem8100) for [WzComparerR2-Plus](https://github.com/Elem8100/WzComparerR2-Plus), which served as a reference for the DB2 module
- **Fiel** ([Southperry](http://www.southperry.net)) <!--wz文件读取代码改造自WzExtract 以及WzPatcher-->for WzExtract and WzPatcher, from which the wz file reading code was adapted
- **Index** ([Exrpg](http://bbs.exrpg.com/space-uid-137285.html)) <!--MapRender的原始代码 以及libgif -->for the original MapRender code and libgif
- **Deneo** For .ms file format and video format
- [DotNetBar](http://www.devcomponents.com/)
- [SharpDX](https://github.com/sharpdx/SharpDX) & [Monogame](https://github.com/MonoGame/MonoGame)
- [BassLibrary](http://www.un4seen.com/)
- [IMEHelper](https://github.com/JLChnToZ/IMEHelper)
- [Spine-Runtime](https://github.com/EsotericSoftware/spine-runtimes)
- [EmptyKeysUI](https://github.com/EmptyKeys)
- [libvpx](https://www.webmproject.org/code/) & [libyuv](https://chromium.googlesource.com/libyuv/libyuv/) for video decoding
- [VC-LTL5](https://github.com/Chuyu-Team/VC-LTL5) for native library build
- All testers from CMST tester group.

# Attribution

If you use or adapt code from this repository, attribution to [seotbeo/WzComparerR2](https://github.com/seotbeo/WzComparerR2) would be appreciated.
