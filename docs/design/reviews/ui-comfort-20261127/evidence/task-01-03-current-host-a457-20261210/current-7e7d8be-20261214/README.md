# Task1–3 当前 SHA 隔离宿主续验

日期：2026-12-14。对照[舒适度清单第1–3项](../../../../../UI_COMFORT_AND_RESPONSIVENESS_2026-11-27.md)。本记录只使用合成 profile；不访问真实 Playnite 库、真实存档目录或默认 Ludusavi 配置。

## 当前 SHA 与隔离身份

- 产品 SHA：`7e7d8be83d96c924b8457f1b7825f65915539d9a`，分支 `main`；GitHub API确认远端 `main` 指向同一SHA。
- Playnite 可执行文件：`D:\software\Playnite\Playnite.DesktopApp.exe`；可见宿主进程 PID 38408。
- 隔离用户数据：`.tmp/comfort-task1-3-host-7e7d8be-20261214/profile`，profile 标记 ID `0768750f-0ed7-4551-90e0-933b4a3682ff`。
- Worker PID 25636，进程文件和 `WorkerDataDirectory` 均在该隔离 profile；私有管道名 `GameSaveCenter.Worker.Audit.a3b93976f57b465dabc912133be51b4f`。UI底栏显示 Worker 正常、Ludusavi 可用。直接读私有pipe被Windows ACL拒绝，本报告不声称取得私有dashboard响应。
- 安装与根门禁数据来自独立 `.tmp/comfort-task18-root-7e7d8be-20261214/profile`。它与上面的带数据宿主profile不同，二者均在仓库 `.tmp` 下。

## 已看到的带数据操作

Playnite 库中有两条同名 `GSC Audit Synthetic 001`：

| Playnite库ID | 独立安装目录 | Worker Ludusavi匹配 |
| --- | --- | --- |
| `b481cc6c-1fba-41a1-bf26-c7420a862bdd` | `audit-fixtures/source-b` | 置信度1.00 |
| `b8872671-d1a4-46dc-9ea3-13bd64593e36` | `audit-fixtures/source-a` | 置信度1.00 |

对B游戏从GameSaveCenter存档中心执行了一次真实单游戏备份。页面显示1个历史版本；结果卡片和详情显示本地备份成功、1个文件、53 B。只读SQLite记录为B的Playnite库ID，压缩包唯一列出的成员是 `.../source-b/profile-save.dat`，长度53 B。该压缩方法无法由当前.NET `ZipArchive`解压，所以没有声称已比较压缩成员内容哈希。随后在游戏选择器选中A并点单游戏备份；Worker任务返回“存档无变化，历史未新增”，但只读数据库却将同一B归档再次索引到A的Playnite ID，manifest仍指向`source-b/profile-save.dat`。核对发现隔离Ludusavi配置只有一个同名自定义规则且仅指向B，因此本次不能算作A独立备份，也尚不能据此判定一般产品缺陷。停止在这个已产生交叉索引的profile上继续备份/恢复。记录及哈希见[same-name-collision-summary.json](same-name-collision-summary.json)；[A请求后的页面](same-name-a-target-after-backup.png)显示无变化提示；B操作图见[同名游戏](same-name-games.png)、[B备份成功](backup-success-b481.png)和[当前历史页/Worker状态](current-visible-history-b481.png)。

当前profile的媒体与媒体来源记录均为0；两条通知均未读，分别关联两个不同Playnite ID。实际宿主画面曾显示通知收件箱“2 未读”和两个同名游戏选择项；后续Windows-MCP保存截图返回黑帧，黑帧仅作捕获诊断，不作页面视觉证据。没有创建3张截图/离线媒体，没有完成A独立备份或读通知操作，也没有制造47条通知。页面上没有点击“立即扫描”或触发对用户文档/AppData的递归搜索。

## 按清单逐项状态

| 项 | 场景、已有覆盖与本次缺口 | 状态 |
| --- | --- | --- |
| 1 | 本次补齐两条同名真实Playnite库ID、不同安装目录，B有一笔实际53 B备份；对A的备份请求返回“无变化”，数据库却把B归档再次关联到A，原因是隔离Ludusavi只有一条指向B目录的同名规则。夹具无法证明A独立备份；媒体/截图仍为0，也缺私有dashboard读取和真实首页操作。 | **待验及原因** |
| 2 | 历史SHA已有0新增/2修改/0删除/+28 B及956×295、21,327 B的PNG结果；当前数据库有两条不同游戏ID的未读通知，但未实际操作键盘A/B往返、当前游戏范围已读、同名/全局计数保持、第三张截图上移导出。截图/媒体为空。 | **待验及原因** |
| 3 | 既有自动化覆盖按游戏ID刷新、旧选择保持和会话汇总。当前宿主做过B/A备份请求，但没有触发后台 `GameStopped`、显示新档提示、确认旧选择/计数或同名游戏不串页。 | **待验及原因** |

## 前台审查边界

本轮Windows-MCP截图曾返回GameSaveCenter通知页可见画面，之后UIA报告ChatGPT为活动窗口，并拒绝针对不确定目标的坐标点击；随后一次保存的截图为黑帧。未从shell、pipe或脚本绕过该拒绝。隔离Playnite与Worker仍运行，本轮没有弹出首次安装向导，也不需要用户替我点向导。

因此以上三项仍是部分宿主证据，不标为交付完成。Playnite profile保持运行以供后续继续，不删除。

## 当前 SHA 的产品门禁

根目录 `GameSaveCenter-一键构建安装运行.cmd` 实际调用 `GameSaveCenter-Run.cmd`，入口退出码0。Release 构建、测试、发布、ZIP/PEXT打包、0.6.73隔离安装和Playnite/Worker启动均成功；TRX 2,185项（2,127通过、0失败、58跳过/未执行）。六个程序集身份均为 `0.6.73+7e7d8be83d96c924b8457f1b7825f65915539d9a`：Plugin、PluginCore、PluginContracts、Worker、WorkerCore、WorkerContracts。根报告：`artifacts/comfort-task18-root-7e7d8be-20261214-report.txt`；退出码：`artifacts/comfort-task18-root-7e7d8be-20261214-exitcode.txt`。

Windows workflow [#1923](https://github.com/Nikilua/GameSaveCenter/actions/runs/49228008884) 已终态成功；基线SDK job [151444945396](https://github.com/Nikilua/GameSaveCenter/actions/runs/49228008884/job/151444945396) 与SDK 10 job [151444944909](https://github.com/Nikilua/GameSaveCenter/actions/runs/49228008884/job/151444944909) 的所有步骤均 completed/success。本批没有产品源码变化，复用同SHA门禁，没有再次运行完整入口或CI。

## 空间与保留

未删除文件，逻辑删除0 B。保留正在运行的隔离profile/Worker、最新可用包、当前根门禁报告及失败诊断；未动真实用户资料或其它任务输出。磁盘卷余量和本批结束清理结果记在 `docs/ai/WORKLOG.md` 本节。

## 当前 SHA 定向回归

从根构建目录复用 `GameSaveCenter.Playnite.Tests.dll`，程序集 `GscBuildCommit` 为 `7e7d8be83d96c924b8457f1b7825f65915539d9a`，SHA-256 `14D8C0759E9DE571D2ABDDD1CCFE29F685D91CE29F7FD17829C21ABEBEE70B7B`。SDK 8.0.423 / VSTest 17.11.1 / .NET Framework 4.7.2 定向运行通知同名范围、仅当前游戏已读、插入新版本后保留旧选择、会话提示汇总四个用例，4通过/0失败/0跳过。原始[TRX](tests/Task1-3-current-7e7d8be.trx)与[摘要](tests/summary.json)已保存。测试验证代码路径，不代表本profile已执行相同的真实UI操作。
