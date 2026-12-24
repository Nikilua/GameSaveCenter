# V3 备份策略 · 实施前真宿主基线

提交 `937501bac9cb087aab9c6161cfded6c97474936b`，真实隔离 Windows Playnite 10.56，选中合成游戏，100% DPI。采样只确认并选择正式 `SaveCenterView` 中 `SaveWorkspaceTabs` 第三项“备份策略”（索引 2），没有改策略、启动备份、上传或应用模板。详见[逐图 SHA 与真实路由明细](backup-policy-before.tsv)。与其他工作区的改前样本分开保留。

| 主题 | 实际 1600×900／1280×800 | 实际 980×640／620×500 |
| --- | --- | --- |
| 深色 | [17523762677](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/artifacts/17523762677) | [17522748184](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/artifacts/17522748184) |
| 浅色 | [17524246441](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/artifacts/17524246441) | [17522468185](https://github.com/Nikilua/GameSaveCenter/actions/runs/51001291826/artifacts/17522468185)（减弱动效设置） |

八张图均记录 `captured-exact-content-size`、选中页签匹配、原 PNG 哈希一致。用同一主题、合成游戏、尺寸及动效设置做后续前后对照。

- 620 全库备份独占第二个顶栏行；第一屏只显示当前游戏自动化的三个开关。
- 980 可见 30 分钟间隔及异常保护等级，完整保存、云信息和模板更靠下；1280 仍堆叠，可见保存/取消与下方保留卡标题。
- 1600 并列显示自动化、保留与云端、策略模板；保留方案未生成但展示空计数、0 B 与 `False`，不能据此认定已测算。模板明确一次性复制，不是建立继承。当前图不证明修改、保存、上传、保留应用或切游戏功能，不能当作 V3 改后结果。
