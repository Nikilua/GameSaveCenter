"""Reproduce the immutable 2026-12-16 static UI baseline (no application launch).

Run from repo root with Git history and Python 3.9+. Only --output writes
files; use a new directory. This is not a current-HEAD migration checker.
"""
import argparse
from collections import Counter, defaultdict
import csv
import hashlib
import io
import json
from pathlib import Path, PurePosixPath
import re
import subprocess
import tarfile
from xml.parsers.expat import ParserCreate


BASE = "a84ac8d31e60f44f226e741aea8fc5926a96fb7b"
SRC = PurePosixPath("src/GameSaveCenter.Playnite")
CSV = PurePosixPath("docs/design/ui-blueprint-20261214/PRODUCTION_INVENTORY_20261216.csv")


def load_files():
    archive = subprocess.check_output(["git", "archive", BASE, str(SRC), str(CSV)])
    with tarfile.open(fileobj=io.BytesIO(archive)) as tar:
        return {PurePosixPath(e.name): tar.extractfile(e).read()
                for e in tar if e.isfile() and e.name.endswith((".cs", ".xaml", ".csv"))}


def attributes(path, buf):
    parser = ParserCreate()
    stack = []

    def start(tag, attrs):
        tag = tag.split(":")[-1]
        stack.append((tag, attrs))
        origin = parser.CurrentByteIndex
        end = buf.index(b">", origin) + 1
        quoted = re.finditer(rb'([\w.:]+)\s*=\s*"([^"]*)"', buf[origin:end])
        for attr in quoted:
            name = attr[1].decode()
            if name in attrs:
                line = parser.CurrentLineNumber + buf[origin:origin+attr.start()].count(b"\n")
                yield_key = (path.name, line, tag, name, attr[2].decode())
                found[yield_key].append(tuple(stack))

    found = defaultdict(list)
    parser.StartElementHandler = start
    parser.EndElementHandler = lambda _: stack.pop()
    parser.Parse(buf, True)
    return found


def lexical_code(files):
    locations = defaultdict(list)
    find = re.compile(r"\b(\w+Command)\s*(?:=>|=(?![=>]))|\b(?:void|Task|bool)\s+(On\w+)\s*\(")
    for name in sorted(p for p in files if p.suffix == ".cs" and "Development" not in p.parts):
        for line, text in enumerate(files[name].decode("utf-8-sig").splitlines(), 1):
            for m in find.finditer(text):
                locations[m[1] or m[2]].append(f"{name.relative_to(SRC)}:{line}")
    locations["{Binding}"] = ["Views/CommandDirectoryCatalog.cs:59"]
    return locations


def record(key, ancestry, refs):
    file, line, control, attr, value = key
    node = ancestry[-1][1]
    path = " › ".join(
        text for tag, a in ancestry
        for text in [a.get("Header") if tag == "TabItem" and a.get("Header")
                     else a.get("x:Name") or a.get("x:Key") or a.get("Name")]
        if text)
    label = (node.get("AutomationProperties.Name") or node.get("Content")
             or node.get("Header") or node.get("ToolTip") or node.get("x:Name")
             or node.get("Name") or node.get("Property") or control)
    command = (value if value.startswith("On") or attr == "Command" else node.get("Command", ""))
    parameter = node.get("CommandParameter") or node.get("Tag", "")
    if control == "KeyBinding":
        label = f"{node.get('Modifiers', '')}+{node.get('Key', '')}"
    name = re.search(r"\b(On\w+|\w+Command)\b", command)
    code = refs.get(name[1] if name else command, [])
    local = [c for c in code if c.startswith(("Views/" + file, "Settings/" + file))]
    scope = "DashboardView → ProductionShellView → PageHost"
    if file == "AcrylicProductionShellView.xaml":
        scope = "ProductionShellView"
    if file == "GameSaveCenterSettingsView.xaml":
        scope = "Playnite 设置"
    if file == "DashboardView.xaml":
        scope = ("旧 DashboardDemoShell（默认折叠；不作现行入口证明）"
                 if "DashboardDemoShell" in path else "DashboardView 弹层/资源")
    if file == "BlueprintGameBanner.xaml":
        scope += " → 首页或存档（共享）"
    return dict(zip(FIELDS, (file, line, control, attr, value, scope, path, label,
                             command, parameter, "; ".join(local or code))))


FIELDS = ("文件", "行", "控件或类型", "属性", "原始值", "实际宿主或范围",
          "原始上下文", "原始入口", "命令或处理器", "参数或范围", "源码定位")


def gather(files):
    csv_rows = list(csv.DictReader(io.StringIO(files[CSV].decode("utf-8-sig"))))
    refs = lexical_code(files)
    nodes = {}
    for file in dict.fromkeys(row["文件"] for row in csv_rows):
        path, = (p for p in files if p.name == file)
        nodes.update(attributes(path, files[path]))
    used = Counter()
    baseline, extra = [], []
    for row in csv_rows:
        key = (row["文件"], int(row["行"]), row["控件"], row["属性"], row["原始值"])
        if key not in nodes or used[key] >= len(nodes[key]):
            raise ValueError(f"CSV has no matching XAML attribute occurrence: {key}")
        baseline.append(record(key, nodes[key][used[key]], refs))
        used[key] += 1
    for key, instances in nodes.items():
        attr, value = key[3:]
        if attr.endswith("ClipboardBehavior.Profile"):
            for name in ("Ctrl+C：所选行 TSV", "Ctrl+Shift+C：当前单元格"):
                entry = record(key, instances[0], refs)
                entry.update({"属性": "键盘", "原始值": name, "原始入口": name,
                              "命令或处理器": "DataGridClipboardBehavior.OnPreviewKeyDown",
                              "参数或范围": value,
                              "源码定位": "Infrastructure/DataGridClipboardBehavior.cs:73"})
                extra.append(entry)
        is_event = value.startswith("On")
        state = attr in {"SelectedIndex", "IsExpanded"} and value.startswith("{Binding")
        if (is_event or state) and key not in used:
            extra.extend(record(key, inst, refs) for inst in instances)
    add_code(extra, files)
    return baseline, extra


def add_code(rows, files):
    def lines(name):
        return list(enumerate(files[SRC / name].decode("utf-8-sig").splitlines(), 1))

    def add(f, n, scope, label, cmd, parameter="", kind="动态入口"):
        if not 0 < n <= len(files[SRC / f].splitlines()):
            raise ValueError(f"Invalid source anchor: {f}:{n}")
        rows.append(dict(zip(FIELDS, (f, n, kind, "入口", label, scope, "", label,
                                      cmd, parameter, f"{f}:{n}"))))

    plugin = "GameSaveCenterPlugin.cs"
    add(plugin, 272, "Playnite", "侧栏 → GameSaveCenter", "CreateDashboardViewSafely")
    menu = lines(plugin)
    for n, s in menu:
        if 318 <= n <= 353 and 'Description =' in s:
            label = s.split('"')[1]
            cmd = menu[n+1][1].split("=>")[-1].strip().split("(")[0]
            param = "插件 ID" if label == "打开设置" else "GameMenuActionContext.Capture(args?.Games)"
            add(plugin, n, "Playnite 游戏右键", label, cmd, param)

    catalog = "Views/CommandDirectoryCatalog.cs"
    for n, s in lines(catalog):
        m = re.search(r'new WorkspaceCommandDefinition\(WorkspaceKind\.(\w+), "([^"]+)", "([^"]+)"', s)
        if m:
            add(catalog, n, "命令目录", m[3], "NavigateWorkspaceCommand", m[1], m[2])
    for n, label, command, scope in (
        (132, "打开插件设置", "openSettingsCommand", "全局"),
        (141, "选择当前游戏", "openGamePickerCommand", "工作区"),
        (150, "定位到当前页面搜索", "focusWorkspaceSearchCommand", "工作区"),
        (160, "打开任务关联游戏", "dashboard.OpenSelectedTaskGameCommand", "所选任务"),
        (172, "审阅存档恢复", "CreateReviewNavigation", "Saves / SaveTabIndex=0，仅导航"),
        (185, "审阅保留与清理", "CreateReviewNavigation", "Maintenance / MaintenanceTabIndex=3，仅导航"),
        (195, "回看当前游戏的游玩记录", "CreateReviewNavigation", "Saves / PlaySessionHistoryTabIndex"),
    ):
        add(catalog, n, "命令目录", label, command, scope)

    for file, line, scope, label, command in (
        ("AcrylicProductionShellView", 64, "外壳", "Ctrl+Shift+P", "OpenCommandDirectoryShortcutCommand"),
        ("AcrylicProductionShellView", 407, "命令目录", "↑↓ / Enter / Esc，避让 IME", "OnCommandDirectoryPreviewKeyDown"),
        ("AcrylicProductionShellView", 1300, "游戏选框", "↑↓ / Home / End / Enter / Esc，避让 IME", "OnPickerPreviewKeyDown"),
        ("DashboardView", 1511, "外壳", "Ctrl+F；Esc 先关闭弹层", "OnPreviewKeyDown / FocusWorkspaceSearchCommand"),
        ("DashboardView", 1630, "Toast", "查看详情", "ShowResultDialog(title, fullDetail)"),
        ("DashboardView", 1646, "Toast", "关闭", "dismiss()"),
        ("NotificationInboxView", 21, "通知", "范围选择：Space / Esc", "OnNotificationGameScopePreviewKeyDown"),
        ("SaveCenterView", 547, "存档历史", "表格动态数据源", "DashboardViewModel.BackupHistoryView"),
        ("SaveCenterView", 193, "存档兼容路径", "非 DashboardViewModel 数据源", "Backups"),
        ("SaveCenterView", 1157, "存档日历", "方向键按天 / 周移动", "OnBackupCalendarPanelPreviewKeyDown"),
        ("MediaCenterView", 75, "媒体库", "滚动位置", "OnLibraryScrollChanged"),
        ("MediaCenterView", 730, "媒体对比", "擦除分隔线 ← → Home End", "OnMediaComparisonWipePreviewKeyDown"),
        ("MediaCenterView", 1026, "媒体对比", "Ctrl +/-/0/1、方向键平移", "OnMediaComparisonPreviewKeyDown"),
        ("MaintenanceView", 59, "维护", "选择设备", "OnMaintenanceDeviceSelectionChanged"),
    ):
        add("Views/" + file + ".xaml.cs", line, scope, label, command)

    for page, key, origin, required, columns in (
        ("历史", "save-history", "SaveCenterView.xaml.cs:529", {"time", "type", "state"}, "time type file-count size device note state"),
        ("存档候选", "save-candidates", "SaveCenterView.xaml.cs:538", {"status", "path"}, "confidence status path reason"),
        ("任务", "tasks", "TaskCenterView.xaml.cs:155", {"local-time", "task", "state"}, "local-time task stage game state progress detail"),
    ):
        controller = "Infrastructure/DataGridColumnVisibilityController.cs"
        for col in columns.split():
            label = "列菜单 → " + col + ("（必要列，不能关闭）" if col in required else "")
            add(controller, 200, page, label, "OnColumnMenuItemClick", key + " / " + origin)
        add(controller, 214, page, "恢复默认列显示", "OnResetMenuItemClick", key)
        views = "Infrastructure/DataGridViewConfigurationController.cs"
        for n, s in lines(views):
            if n in [116, 117, *range(125, 133)]:
                label, cmd = s.strip().rstrip(";").split(" += ")
                add(views, n, page, label, cmd, key)

    reset = "Settings/SettingsResetCatalog.cs"
    editor = "Settings/SettingsPathEditorOption.cs"
    for n, s in lines(reset):
        m = re.search(r'new SettingsResetFieldOption\("([^"]+)", "([^"]+)"', s)
        if m:
            add(reset, n, "设置", "单字段默认 → " + m[2], "OnResetSingleFieldClick", m[1])
    for n, s in lines(editor):
        m = re.search(r'new SettingsPathEditorOption\("([^"]+)", "([^"]+)"', s)
        if m:
            for op in ("Browse", "Validate", "Open", "Copy"):
                add(editor, n, "设置", f"{m[2]} / {op}", f"OnSettingsPath{op}Click", m[1])
    settings = "Settings/GameSaveCenterSettingsView.xaml.cs"
    for n, s in lines(settings):
        if 144 <= n <= 149:
            add(settings, n, "设置", s.split("(")[1].split(",")[0], s.split("(")[2].split(")")[0])
    add(settings, 979, "设置", "错误定位链接", "OnSettingsValidationErrorLinkClick")
    for n, s in ((573, "BeginEdit"), (586, "CancelEdit"), (595, "EndEdit"), (685, "VerifySettings")):
        add("Settings/GameSaveCenterSettings.cs", n, "Playnite 设置", "宿主保存及取消", s)
    for file in ("Views/AcrylicProductionShellView.xaml.cs", "Views/SaveCenterView.xaml.cs"):
        for n, text in lines(file):
            m = re.search(r'TextCompositionManager\.Add(\w+)Handler\((\w+), (\w+)\)', text)
            if m:
                add(file, n, m[2], m[1], m[3], kind="输入法")
            m = re.search(r'(\w+)\.LostKeyboardFocus \+= .*=> (.*);', text)
            if m:
                add(file, n, m[1], "LostKeyboardFocus", m[2], kind="输入法")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, help="new directory for both JSON details")
    output = parser.parse_args().output
    files = load_files()
    baseline, extra = gather(files)
    command_rows = sum(row["属性"] == "Command" for row in baseline)
    if (len(baseline), command_rows, len(extra)) != (953, 338, 258):
        raise ValueError(f"Unexpected totals: {(len(baseline), command_rows, len(extra))}")
    if any(row["命令或处理器"] and not row["源码定位"] for row in baseline):
        raise ValueError("Missing source location for a baseline command/handler")
    summary = {"base": BASE, "source": "static source only; no runtime validation",
               "commandRows": command_rows,
               "commandOrEventRows": sum(bool(r["命令或处理器"]) for r in baseline),
               "legacyShellRows": sum(r["实际宿主或范围"].startswith("旧") for r in baseline),
               "inputSHA256": hashlib.sha256(files[CSV]).hexdigest()}
    if output:
        output.mkdir(parents=True, exist_ok=False)
    for name, prefix, rows in (("baseline", "B", baseline), ("supplement", "S", extra)):
        for i, row in enumerate(rows, 1):
            row.update({"交叉定位编号": f"{prefix}{i:03d}", "状态": "待验",
                        "迁移位置": "未改动；按原始上下文定位", "实际行为验证": "尚未实测"})
        payload = (json.dumps({"base": BASE, "rows": rows}, ensure_ascii=False, indent=2) + "\n").encode()
        summary[name] = {"count": len(rows), "sha256": hashlib.sha256(payload).hexdigest(),
                         "byFile": dict(Counter(r["文件"] for r in rows))}
        if output:
            (output / (name + ".json")).write_bytes(payload)
    print(json.dumps(summary, indent=2, ensure_ascii=True))


if __name__ == "__main__":
    main()
