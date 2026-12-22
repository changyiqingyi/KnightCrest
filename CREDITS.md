# 致谢与贡献

骑士纹章从一个很具体的愿望开始，希望在《丝之歌》里，依然能凭初代养成的习惯挥出那一刀。感谢以下创作者和工具，让我们有机会把这个想法做出来。

## 特别感谢

- **Team Cherry** — 感谢你们创造《空洞骑士》和《空洞骑士：丝之歌》，也感谢四位骨钉大师和他们各自的故事。
- **shown young（shownyoung / MCXGK3）** — 感谢 [KnightInSilkSong 与 KnightCore](https://github.com/MCXGK3/KnightInSilkSong)。我们用小骑士做了大量同场对照，逐项比较出刀时机、攻击范围、空中移动和剑技表现。KnightCore 也是战斗动画与音效的参考和素材来源。
- **LIFELAN** — 感谢 [SilkTrainingDummy](https://github.com/LIFELAN/SilkTrainingDummy)。木桩让我们得以反复验证伤害、命中段数、回丝与碰撞，尤其是背对目标时的旋风劈砍。
- **SHUN（B 站「東方只因白」）** — 感谢《小艺术家》皮肤为席奥的绘画主题提供视觉参考。
- **mikelaxo** — 感谢《Painter’s Pupil》皮肤为四色笔触与挥刀配色提供视觉参考。

## 项目分工

- **长忆青衣**（项目作者）负责创意、玩法与数值取舍、美术方向、实机测试和最终验收。从普攻手感到颜料甩出的方向，每一轮都根据实际游玩反馈调整。
- **OpenAI Codex** 作为 AI 编程助手，参与机制研究和方案设计，编写了大部分 C# 实现、测试与打包脚本，协助制作与迭代纹章、HUD 和战斗特效，并参与日志分析、故障排查和文档整理。实际游玩体验与发布决定由项目作者把关。
- **WorkBuddy（腾讯混元 Hy）** 作为 AI 协作助手，承担了多轮离线调研、验证与文档工作：初代旋风劈砍与剑技资料核对、HUD 形态切换与长度机制分析、席奥颜料原画素材整理、程序集与依赖回退审计、独立化几何与资源接口原型验证，以及只读审计脚本和各轮验收报告、任务板记录。本轮 GitHub 发布仓库的整理与致谢亦由其协助完成。

## 开发基础与来源

感谢 [Needleforge](https://github.com/GamingInfinite/Needleforge)、BepInEx、HarmonyX、SilksongPrepatcher、UnityHelper、FsmUtil、WavLib、I18N 及《丝之歌》Mod 社区的维护者。

随附的 [MIT 许可文本](NOTICE/KnightInSilkSong-MIT.txt) 来自 KnightInSilkSong 项目。该文件只说明上游项目的许可。本仓库未收录皮肤原包、游戏贴图、战斗素材包或音频。
