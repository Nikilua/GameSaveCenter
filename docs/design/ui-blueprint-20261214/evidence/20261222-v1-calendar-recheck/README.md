# 历史样板 V1 · 日历修复后真宿主复验

提交 `937501bac9cb087aab9c6161cfded6c97474936b`，[宿主 run 51001291826](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826)。对照 [原设计](../../history.png)、[原改前](../20261222-v1-before/README.md) 和 [ed65556 核心图](../20261222-v1-core-after/README.md)，不覆盖原证据。本次验证的是隔离 Windows Playnite 10.56 内嵌生产插件与合成 B7，不是用户库存档。

| 主题 | 常规默认无图 | 完整图／仅封面／显式无图／关闭美术 |
| --- | --- | --- |
| 深色 | [17523762677](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/artifacts/17523762677) | [17523931135](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/artifacts/17523931135) |
| 浅色 | [17524246441](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/artifacts/17524246441) | [17523232488](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/artifacts/17523232488) |

[原图 SHA、行数和焦点明细](history-recheck.tsv)覆盖五场景 × 两主题 × 四实际尺寸 × 详情收起/打开，共 80 张 100% DPI 原图。64 张与 CI 美术验证哈希一致，16 张常规原图由原工件复算。两主题宽屏宿主均通过；常规样板未回退。

| 实际窗口 DIP | 完整图／仅封面：完整行收/开，首行 Y 收/开 | 默认无图／显式无图／关闭美术：同列指标 |
| --- | --- | --- |
| 1600×900 | 7/7，311/311 | 7/7，299/299 |
| 1280×800 | 7/5，330/242 | 7/5，324/242 |
| 980×640 | 4/4，361/156 | 4/4，355/156 |
| 620×500 | 1/2，358/150 | 2/2，352/150 |

- **较 ed65556 没有丢完整行**。620 行数、数据区和滚动偏移全同；默认无图收/开 16.21%/19.11%，完整图收 15.29%。两主题实际打开的完整图仍清楚显示风险“Ludusavi 不可用”、真实所选版本 ID、列表状态“未锁定 · 未验证”和对比、标记、待办、返回动作。恢复预览按当前夹具状态禁用，不伪装成可恢复。980 首行位置不变，部分无图收起可视区 22.51%→22.31%；1280 收起 33.70%→34.12%，展开及第一行位置不变；1600 数据区收/开 32.05%/21.11%→32.36%/21.31%，打开首行 Y+4 对应外层滚动偏移 4→0。
- 四种独立美术场景均通过 SDK 来源及实际像素核对；1600 完整场景仍显示已解码的版本截图，关游戏美术不会关闭这个独立版本截图。没有以普通缩小图冒替实际 620，仅以正常动效的深浅双主题作主表。
- 两主题常规工件的 `history-fixture-embedded/B7-1280x800-type-date-clear.json` 记录 **7→7→0→7→1→0→7**，两场筛选零结果可清回原七条；真实焦点自 `Button#SaveHistoryCompactDetailsButton` 经 Grid 后恢复。共 40 个主题/场景/尺寸的详情开关均回焦且保留原所选，仍不是物理键盘遍历。

本页不替代日历定向 WPF 断言或根目录交付门禁。[根一键](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/job/157454784013) 和 [Windows 双 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291870) 在整理时尚未结束，需按该 SHA 另行追踪。真实空历史、长路径/长 ID 悬停、锁定/损坏/失败/完全离线、物理键盘与真正系统高对比及 125–200% DPI/4K 等不纳入本次常规复验。
