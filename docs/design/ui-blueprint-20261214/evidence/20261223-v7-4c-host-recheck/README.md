# 4c355f9 维护中心复验与设置改前等效性

精确 `4c355f98f0ed2ad392b468bf240ade718fae1073` 对比 `67898da3cece9ca41cd43f4ef9733e2214a286fe`：[678 维护正文和完整 32 原图证据](../20261223-v7-678-corrective-after/README.md)仍是正式改后对照。本次仅补两项新 V7 测试的挂载初始化和项目记录，生产、设置、宿主探针和旧测试不变。四个[实际隔离 Playnite 10.56](https://github.com/Nikilua/GameSaveCenter/actions/runs/51274281157)常规截图作业本次成功：[深色窄](https://github.com/Nikilua/GameSaveCenter/actions/runs/51274281157/artifacts/17638885003)、[浅色窄／减少动效](https://github.com/Nikilua/GameSaveCenter/actions/runs/51274281157/artifacts/17637963240)、[深色宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51274281157/artifacts/17637743717)、[浅色宽](https://github.com/Nikilua/GameSaveCenter/actions/runs/51274281157/artifacts/17638980434)。[本次等效摘要及 Settings 8 张取样](host-recheck.tsv)不重复上一份维护配对全表。

## V7 真宿主复验

- 四路由（概览、问题列表、进程映射、云队列）× 4 个实际内容尺寸（620×500、980×640、1280×800、1600×900 DIP）× 双主题，共 **32** 张真实嵌入 Playnite 原图。重新验核源提交/实尺/100% DPI、真实选中页签、Grid 数据计数、夹具作用域和原 PNG SHA；不是独立离屏渲染。相较 678：8 队列、8 进程图字节相同；8 概览差异只在本次 Worker 版本号／SHA 一行；8 问题列表差异只在本次真实刷新日期时间一行。
- 队列仍为一条实际暂停本地媒体。620/980/1280/1600 各有一行，行顶分别 y368 / y356 / y332 / y332，620 状态详情仍可水平滚动到达。问题列表和进程表实读仍为零。真实环境条显示 Ludusavi 检查失败、云端未配置，不能计成非空诊断问题。概览仍把正在执行状态和历史结果分开，自动停用没有下一次巡检；手工立即巡检入口保留。
- 浅宽保留策略视口 **1313×898** 与三段滚动面 **995×2104** 均与 678 字节相同。未分析索引、目录长度、剩余与容量仍显示“未知”，没有将未知写成 0 B；没有执行存储分析。浅窄真实只读当前游戏保留预览 **958ms**，A1、B7 真私有 Worker 所有原行前后一致，B 建议保留1、候选6、保护0，原路由恢复。只证明索引和预览，不执行清理、云传输、真实归档或同名切换。
- 深宽原 `v6-trainer-draft-actions/draft-transitions.json`（SHA-256 `6c9c57e9feba1913418131f88e013f1fc4294c596ca8bf9348d86211861c1366`）：此次越过时间预检但 **未验证**，893ms，`select-B-in-real-game-picker / production-picker-status-selection-unavailable`。真实状态选择器的目标选项已生成并可见，但未取得选择项 UI Automation pattern；未切 B、未拟稿、未启动，零过渡，最终状态仍“已安装”且原宿主已恢复。这不是实际草稿 Save/Discard/Cancel 的通过或产品失败判定。

## V8 Settings 正式改前等效性

- 四个普通矩阵 lane 的 Settings 子控件各一张，实际 **698×529 DIP、100%**。4/4 与 678 原图同 SHA：深色两张 `b265d6bd63e95d06246ec502e125bdc40f5550e5036c48a6dcfd1bf6e6fc96b4`、浅色两张 `2260fff5e6b8de053b7cba68ee895b17bf15eaf4c3e7cab48ac0bb8fd6123907`。矩阵 lane 的主工作区宽度不是四档设置窗口尺寸。
- [原生 AddonsWindow 设置生命期](https://github.com/Nikilua/GameSaveCenter/actions/runs/51274281157/artifacts/17638031550)的 4 张 **647×512** 渲染像素（真实插件子控件，非整个 AddonsWindow 或窄窗）与 [678 原生样本](https://github.com/Nikilua/GameSaveCenter/actions/runs/51264728230/artifacts/17634970704)字节一致。实际隔离宿主 PID 4340→1560，私有 Worker/配置初值30，错误数字被拒，草稿79取消无写入，实际保存47后重开与真重启仍47，两阶段正常退出。01画面实际见草稿79；02–04回到分类顶端，47由真实控件、Worker 与原始回执确认，不补写到图片。只验证现有定向场景，未执行 V8 修改或验证键盘实体输入、OS 高对比、物理 DPI、全分类或真实不同尺寸设置窗。

原样保留 678 图和表。此次截图证据不代替[根中文一键与同包 Worker](https://github.com/Nikilua/GameSaveCenter/actions/runs/51274281157/job/158386262911)、[双 SDK](https://github.com/Nikilua/GameSaveCenter/actions/runs/51274281147)及最终精确提交复核；生成本记录时仍待这些门禁结论，不宣布整个 V7 通过。
