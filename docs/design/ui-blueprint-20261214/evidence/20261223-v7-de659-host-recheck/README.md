# de65921 维护中心复验与设置改前等效性

精确 `de659213750fdced1fd623cb7d81097b8240b7c1`：此提交仅改变新增 V7 队列测试的有限客户区搭建及项目记录，生产、设置、旧测试和宿主探针均未改变。四个真隔离 [Playnite 10.56 本次常规截图](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620)作业皆成功：[深色窄](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641030879)、[浅色窄／减少动效](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17639824518)、[深色宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17639359884)、[浅色宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641306951)。保留 [678 正式同态图表](../20261223-v7-678-corrective-after/README.md)及 [4c 真宿主复验](../20261223-v7-4c-host-recheck/README.md)；[本批等效摘要及八张设置证据](host-recheck.tsv)不重复原全表。

## V7 真宿主

- 32 张实测原图，四路由 × 两主题 × 实际内容 620×500、980×640、1280×800、1600×900 DIP，100%。重新校验精确提交、实际嵌入源、实际页签和网格计数。分别同 678/4c 原图比较：8 张云队列、8 张进程视图字节全同；8 张概览仅实际 Worker 版本一行、8 张问题列表仅实际读取时戳一行变动。队列仍只一条真实暂停的本地媒体行，完整行顶 y368／356／332／332，620 的状态详情横向滚动可达；问题与进程表真零，不代表 Ludusavi 环境检查成功。自动停用与最近巡检结果区分，保留立即巡检。
- 浅宽保留策略实际 1313×898 视口和 995×2104 三段滚动面与两批原图字节全同，未分析索引、目录和卷容量仍写“未知”。浅窄实际 B7 只读保留预览 739 ms，A1/B7 的私有 Worker 全记录前后一致，建议保留1、候选6、保护0，620×500 PNG 仍为同一 SHA，原路由恢复。没有执行清理、云传输、真实归档或同名切换。未把三段长图当作首屏。
- 附加 V6 草稿旁证：深宽原 `v6-trainer-draft-actions/draft-transitions.json`（SHA-256 `99bfdd4c96268eba0c3bfcc8a335c3734fda500ee819db1d54f9095d29cc2c84`）在 **2 ms**、`verify-scope/not-enough-original-host-report-time` 被安全护栏拒绝；未读实际 A/B、未开 Picker/三选项、零过渡、未写入或启动。与 4c 已到了选择项 UIA 但尚未进草稿的负回执区分，两次都不证明产品三选项行为。

## V8 Settings 改前，不是 V8 实施

- 四个当前实际 Settings 子控件 698×529 DIP、100% 原图与 678/4c 的同主题对应全部字节一致。矩阵 lane 的主窗口宽高不等于设置窗宽度。
- [真实 AddonsWindow 生命周期](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/artifacts/17641200094)四张 **647×512** 渲染子控件像素，非外层窗。01/02/03 与 678/4c 字节一致；04 本次截图仍显示“正在校验路径 · 保存前请稍候”，旧稿同次截图显示“已保存”，变化限于顶部提示及相应搜索／恢复默认工具栏位置（差异框 [95,48,591,131)，7203 像素），表单下部相同、不说四张全同。01 可见取消草稿79；实际私有 Worker/配置初值30、错误值拒绝、取消不写、真正保存47后重开和新进程仍47，由原控件、Worker 和配置回执确认，不能从02–04 的表单首部读值。实际宿主 PID 2696→1088，两次正常退出。
- 不覆盖实体输入、OS 高对比、物理 DPI、所有设置分类生命周期或真实不同尺寸设置窗。

此处只核新宿主原件等效；[根中文一键、同包 Worker](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250620/job/158405902770)及[Windows 双 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/51280250599)仍循实际单独结果。记录时三项尚待终态，不据截图宣布整个 V7 通过或开始推广 V8。
