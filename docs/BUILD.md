# 构建骑士纹章 v1.3.0

开发验证环境为 Windows x64、.NET SDK 10.0.405，项目目标为 netstandard2.1。编译引用由 NuGet 提供，版本见 src/packages.lock.json，源见 nuget.config。请从仓库根目录执行。

## 仅检查 C# 源码

~~~powershell
dotnet restore src/KnightCrest.csproj --locked-mode
dotnet msbuild src/KnightCrest.csproj -t:Compile -p:Configuration=Release
~~~

这一步只检验编译，不能将 obj 目录的中间产物安装到游戏。

## 完整构建

本仓库不分发战斗资源和音频。完整构建需要自行准备有权使用且符合项目格式的输入。[资源清单](assets.sha256) 记录开发时使用的相对路径和 SHA-256。自制替代素材的哈希会不同。

1. 按清单在 src/Effects 下放入 20 个嵌入资源（含新版钢魂 HUD 的 `SteelWing.png` 与 `SteelCard.png`）。Combat.bin 的格式由 [CombatBank.cs](../src/CombatBank.cs) 读取。Pride.bin 包含骄傲印记的八张刀光和对应顶点，由 [PrideCuts.cs](../src/PrideCuts.cs) 读取。Steady.png 是稳定之体图标。PNG 的文件名和编号参与资源寻址。
2. 在 audio 下准备 GreatCore.stereo.pcm 和 GreatRelease.pcm。两份音频在运行时从插件目录加载。
3. 完成上面的依赖还原后执行以下命令。

~~~powershell
dotnet build src/KnightCrest.csproj -c Release --no-restore -p:DebugType=None -p:DebugSymbols=false
~~~

将 src/bin/Release/netstandard2.1 下的 KnightCrest.dll、Languages 文件夹和上述两份 PCM 放入 BepInEx/plugins/KnightCrest。仅部署本 Mod 自己的文件，不要复制整个编译输出目录。

已验证的运行环境包括 BepInEx 5.4.23.4、SilksongPrepatcher 1.4.0（patchers 和 plugins 两部分）、Needleforge 0.11.0、FsmUtil 0.3.17、UnityHelper 1.2.0、WavLib 1.1.1 和 I18N 1.1.1。共用组件各保留一份。

启动后查看 BepInEx/LogOutput.log，确认出现 Loading [Knight Crest 1.3.0] 和 KnightCrest registration complete。在长椅装备骑士纹章，离开长椅后检查紫槽能否换装，同时确认蓝槽、黄槽仍受原版限制。
