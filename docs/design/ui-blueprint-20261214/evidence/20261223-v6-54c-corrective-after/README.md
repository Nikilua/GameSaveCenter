# V6 修改器中心：修订后真宿主对照（54c150b）

[最初改前 154c4f9](../20261223-v6-154c-before/README.md) → [首次改后 74d1d8e](../20261223-v6-74d-first-after/README.md) → 54c150bf4ee2de0e6aca8211d5447dffebd5a986。真 Playnite 10.56 内嵌、隔离真实 Worker、实际 100% DIP。改后 [运行 51246362082](https://github.com/Nikilua/GameSaveCenter/actions/runs/51246362082) 原件：[深窄](https://github.com/Nikilua/GameSaveCenter/actions/runs/51246362082/artifacts/17626932405)、[浅窄且减少动画](https://github.com/Nikilua/GameSaveCenter/actions/runs/51246362082/artifacts/17626683220)、[深宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51246362082/artifacts/17627431333)、[浅宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51246362082/artifacts/17626842294)。16 张本次原图逐张打开、核对 PNG SHA：[改前同状态配对](trainer-comparison.tsv)、[74d→54c 实际 RGB 变化](trainer-delta-vs-74d.tsv)。

| 实际尺寸 | 154c4f9 → 54c150b 绑定首行 y（DIP） | 可用性与边界 |
| --- | --- | --- |
| 620×500 / 980×640 | 深：326→244；浅：原无绑定证据，改后 244 | 同一行高由 66→58，浅色名称、完整版本、已就绪／未启用、详情入口均可见；深色仍有 R6 原始两条 toast，620 遮住部分工具行，980 遮住右侧状态。没有隐藏 toast 或代放干净图。 |
| 1280×800 | 深浅均 282→200，h66→58 | 74d 列表版本略裁，54c 短状态文本让实际完整版本入同一行，右侧完整版本、来源、文件就绪和两个关闭开关共存，管理员权限及更多设置需滚动。 |
| 1600×900 | 深浅均 240→200，h66→58 | 完整名称、类型、来源、版本、三个关闭开关及同一行原工作入口。 |

8 张原空态均完整显示拖放 EXE / CT / LNK / BAT / CMD / PS1 / ZIP 和目录、原有四页签及四种可发现导入。和 74d 比，16 张 PNG 的 RGB 差异只在空态拖放提示或绑定行的状态／版本文字区域，没有行位移。代表宽屏和浅色窄窗的「已就绪」表示文件可用，「未启用」单独说明持久启用状态；不改变文件可用时的手动入口。确切 XAML 的禁用触发同时设置 Tooltip 和 AutomationProperties.HelpText；正常原图不提供实际读屏朗读或 UIA HelpText 属性日志。

8 个改前空态、6 个带数据改前可配对；改前浅色窄窗无绑定图，这两图不倒填。54c 四份 Worker 有数据收据：实际 B 唯一 ToolId/VersionId 和相同无脚本 CT SHA-256 8c3426efbe49a7f925e7c5752f93096574cede5c5f4462a9c8661c640a901e19，A 零、无启动/外传/管理员权限，恢复原宿主。深窄与浅窄真实读回路径调用已有只读刷新，1421/1710 ms；深宽和浅宽自然读回，1935/1735 ms。没有执行工具或线上下载。

## 独立真未保存动作：本次未验证

深宽原件 `v6-trainer-draft-actions/draft-transitions.json` 真实结果 not-verified，verify-scope / unverified-original-trainer-capture，3 ms，0 选择动作／0 modal PNG。真实 B 绑定收据、SHA 及 A/B/run/profile 一致；现有历史流程在 B 取图后将选择恢复为原始 A，后置探针错误要求开始已是 B。这不是产品取消／放弃／保存失败，也不能证明成功。独立诊断修订候选先验证私有 Worker 和 A/B/B 工具身份，再通过实际 Picker 重新选择 B 及绑定页，最后恢复原来实际游戏；本次并未运行该候选。主 [双 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/51246362051) 与根一键应分别按自身原始诊断验，不能从摄影或源测试签收。非物理输入，亦不覆盖实际读屏、系统高对比或物理高 DPI。
