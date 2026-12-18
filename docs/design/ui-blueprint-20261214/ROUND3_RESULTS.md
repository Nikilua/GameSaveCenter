# 第三轮产品验收结果

执行单：[ROUND3_ACCEPTANCE.md](ROUND3_ACCEPTANCE.md)。复核基线为 main / origin/main 的完整提交 8537b7d25bc1256cdf2f56892612265f64a82257。它相对 b7d1f0c 只改动四份文档；相对 PR #6 托管 Playnite 工件使用的 877d06c，产品、测试、脚本和工作流未变化。本文的历史宿主证据因此能用于定位同源码问题，但不能代替最终产品 SHA 的 R12 门禁。

状态只用「通过」「失败」「待验」「不适用」。每行状态只覆盖所列动作。测试替身、Linux Worker、独立 WPF、托管真 Playnite 与物理桌面分开；不相加不同运行的通过数量。数据只用合成文件和本次私有目录，不接触用户日用 Playnite、云账户或修改器。

| 项 | 动作与样本 | 环境及实测 | 状态 | 下一步 / 证据 |
| --- | --- | --- | --- | --- |
| R1 | 同名游戏隔离、忽略重扫，正式操作跨页/跨进程保持 | 基线 Linux 服务用合成 SQLite、真实 Ludusavi；定向 10/10。真实托管 57b121f 首跑已确认范围、10 个 X 文件和安全退出；c0d17b5 到达真实路径页签，但视觉项自身无 SelectionItem，未扫描或重启 | 待验 | [首跑原始诊断](https://github.com/Nikilua/GameSaveCenter/actions/runs/50259446535/artifacts/17210667032)；[c0d 路径页签诊断](https://github.com/Nikilua/GameSaveCenter/actions/runs/50264290320/artifacts/17211189392)；改用父 TabControl 的真实逻辑节点后重跑 |
| R1 | 草稿取消/暂不备份、双目录档案和历史刷新 | Linux 实际 Worker 与 Ludusavi：101 候选分页、大小写/尾分隔符决定、迟到旧响应和持久化；Y/Z 双目录延期/过期预览/去重、双版本及未归档改动存在时锁定真保护包再恢复，核验两个文件 SHA 和 B 哨兵。托管实际按钮、历史和恢复仍仅单目录 | 待验 | [单目录基准](https://github.com/Nikilua/GameSaveCenter/actions/runs/50259446535/artifacts/17210131962)；不得当作多目录 UI 闭环 |
| R1 | 当前文件与最新 v2 完全相同，恢复 v1 | Linux 真实 Ludusavi 0.31.0 返回成功但去重，未生成第三 ZIP。恢复安全中止，两文件、B 哨兵、旧 ZIP 哈希及锁/备注不变。修后 32/32 证明安全中止，不证明恢复成功 | 失败 | 修复为明确报未生成保护点且未写入；独立目录的 ZIP/锁定虽实测成功，未接入 canonical 恢复、历史和清理协议，不在本轮冒充恢复 |
| R2 | 规则就绪 + 草稿 + 旧历史、101 待确认 + 2 待复核 | Linux 执行实际文案逻辑；基线两个新断言失败，修后定向 6/6。没有将当前页数据当全量 | 通过 | 合成 UI 上补测文本、读屏、重试、切换、离线复合状态；整项未全验 |
| R3 | 同名 A/B 真实本地 Rclone：普通、媒体、重试、禁用和恢复边界 | Linux SDK8.0.423 + 真实 Ludusavi/Rclone；R3/R6 定向组修后 145/145、0 跳过，B 哨兵哈希不变，禁用后 0 新 copy，未连接真实远端 | 通过 | [Windows P0](https://github.com/Nikilua/GameSaveCenter/actions/runs/50259446535/artifacts/17210158181) 74通过/0失败/1 Linux 专项跳过；完整宿主命令矩阵仍待 |
| R3 | 长度、时间戳不变且原采样区外修改 | 固定 tmpfs 10 次 warm，16 KiB P50 6.759 ms；32 MiB P50 30.944 ms，替换内容的 SHA 匹配 | 通过 | 无实际磁盘吞吐结论，保留全文件哈希 |
| R4 | 页面、Tab、绑定、菜单及筛选矩阵 | 设置/修改器/任务/维护旧快照 435 声明中 432 同类型属性值；3 个维护重复入口在诊断菜单保留同命令。声明不能当功能数 | 待验 | 其余页逐项登记动态路径、检查 CanExecute、无结果、清除、键盘与鼠标 |
| R5 | 错误 Worker 可执行文件预览与保存一致性 | 生产源探针错的现存文件基线 9/10，修后 10/10；未启动文件 | 通过 | [c0d 设置宿主探针](https://github.com/Nikilua/GameSaveCenter/actions/runs/50264290320/artifacts/17211897923)在比对 Worker 初值后停止：调用的是单插件设置窗口，未进入 AddonsWindow；取消/保存/重启、分类和键盘矩阵仍待 |
| R6 | 媒体混合批次部分失败、只重试失败；审计写失败不能误报归类 | 真实 SQLite 和文件，注入审计拒绝可重现旧逻辑误报；修后 Worker 145/145 定向，逻辑成功/错误语义与 B 隔离保留 | 通过 | 当前扩大夹具的本地 Worker 13→B 11/待归类 2/A 0，独立验 SHA/ID。c0d 真 Playnite [宽深](https://github.com/Nikilua/GameSaveCenter/actions/runs/50264290320/artifacts/17212088931)及[宽浅](https://github.com/Nikilua/GameSaveCenter/actions/runs/50264290320/artifacts/17212008988)各在 1280/1600 验证九图解码、坏图失败、录像占位、双图比较、网格/列表锚点、同名切换和原选中项恢复，深浅宽窄合计 16 张图哈希吻合；录像播放、窄窗交互及收件箱按钮实操部分失败/重试待验 |
| R6 | 设置之外的复杂业务状态 | 基线 Linux Worker 104/104、Core 14/14，合成 SQLite 和目录，设备比较用受控替身；57b121f 真宽宿主成功任务已完成、维护停用文案一致。并未实际导入/启动修改器或操作全部状态 | 待验 | Trainer、任务/通知、维护、首页历史分别验正式控件、取消与异常 |
| R7 | 正常与减少动效、切页中断、焦点和最后一次操作 | 877d 同源码已有真实宿主和独立 WPF 正常中段/减少动效终态，非物理输入、非全 20 次矩阵 | 待验 | 真宿主重复中断和焦点证据；区分渲染帧与真输入 |
| R8 | Worker 基准、分页、搜索、取消及泄漏观察 | 基线 Linux 13/13。两次同 fixture 进程各 100 轮，单游戏万条历史首 100 P50 1.278/1.374 ms、尾搜 30.801/32.363 ms；取消 20/20，延时 P50 4.42/4.49 ms；净托管约 +0.52 MiB，非 Playnite RSS | 通过 | 托管 Playnite 冷启动、物理磁盘、慢 I/O、GUI 百次与不同方向仍待 |
| R9 | 深色历史表首屏，分别开/关详情 | [真实 Playnite 10.56，57b121f](https://github.com/Nikilua/GameSaveCenter/actions/runs/50259446535/artifacts/17208919738)，100% 且 1280×800 展开完整行 4→5，首行 259→242，关闭仍7；1600×900 关/开 7/7，980 4/4，620 1/2；1280 真宿主第4行筛选后关闭回焦 | 通过 | 与 [旧版 877d 深色同尺寸](https://github.com/Nikilua/GameSaveCenter/actions/runs/50238570025/artifacts/17200766968) 对照；仅指定视口及 UIA，非物理输入 |
| R9 | 窄窗、主题、真实系统对比度、DPI | 同源码托管 980×640 深浅关/开 4/4，620×500 1/2；[57b 托管系统主题探针](https://github.com/Nikilua/GameSaveCenter/actions/runs/50259446535/artifacts/17210816153) 因无可恢复 scheme 未改变 OS；[受控 HC](https://github.com/Nikilua/GameSaveCenter/actions/runs/50259446535/artifacts/17210565676) 3/3 | 待验 | c0d [浅色正常动效宽窗](https://github.com/Nikilua/GameSaveCenter/actions/runs/50264290320/artifacts/17212008988)实际桌面工作区 1920×1032、100%，1280 展开 5 行、1600 7 行，与深色相同，焦点恢复已复核；实体 125/150/200%、系统 HC、4K 尚未覆盖；勿以 WPF 受控矩阵冒充 |
| R10 | 全产品同数据同尺寸视觉及动作 | 57b 与 877d 的深色真宽同尺寸 20 张对照，13 字节级相同、余 7 只有小范围文本像素变化。标准深色采集中确实发现通知遮挡历史按钮；保留原图并补实际关闭后验收。c0d 与 57b 深色等尺寸历史 12 张相同，c0d 本次无通知遮挡，未命中遮挡恢复分支；非全产品错误态/输入覆盖 | 待验 | 按生产路径补齐前后图和实际动作，逐案复核 |
| R11 | 统一追踪和最终冻结 | 本表是唯一结果表；基线不是最终提交 | 待验 | 冻结前清除自有临时输出引用、核对 scope 和干净 checkout |
| R12A | 同一最终提交实际中文根入口、隔离 Playnite 与 Worker、发布和安装 | [c0d17b5 根入口和产物](https://github.com/Nikilua/GameSaveCenter/actions/runs/50264290320/artifacts/17214691500)实测 exit 0，SDK 8.0.423，2330 通过、0 失败、77 跳过、172 份 TRX；ZIP/PEXT 重新计算哈希相同，6 个程序集与安装报告一致。[同 SHA 独立隔离档 Worker](https://github.com/Nikilua/GameSaveCenter/actions/runs/50264290320/artifacts/17214642053)验证实际运行，不冒充入口首个进程。不可替代最终 main SHA | 待验 | 以最终工作流的 exit、TRX、ZIP/PEXT、六程序集哈希及进程证据为准 |
| R12B | main 精确 SHA 的 push 双 SDK | 最终提交和运行身份未冻结 | 待验 | 记 job、attempt、SDK 和诊断工件；两个均需成功 |
