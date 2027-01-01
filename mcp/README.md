# 原神排轴 · 本机 MCP 服务

连接默认关闭。首次使用默认只读。你选择的权限档位会保留，切换方案或重连后请刷新 `get_context.workbench`。授权方式、操作示例和复现步骤见 [本机助手](../docs/使用/MCP本机助手.md)。

## 启动

1. 启动 `原神排轴.exe`，在顶部点击 **MCP** 打开「AI 连接 · 本机 MCP」面板。在需要读取蓝图时先打开「蓝图编辑器」或「技能时间轴」区域。
2. 点 **只读**，或核对上次选择的档位后点 **开启连接**。面板会显示一次性实例编号，并写出当前用户专属的注册条目；凭据只在注册目录中短暂保存，不写入客户端配置。
3. 在 MCP 客户端中配置 stdio 服务：

```json
{
  "mcpServers": {
    "genshin-rotation": {
      "command": "<发布目录>/engine/js/node.exe",
      "args": ["<发布目录>/mcp/server.cjs"]
    }
  }
}
```

面板的「复制客户端配置」会按当前安装位置生成可直接粘贴的 JSON。`client-config.example.json` 是带占位路径的示例。

4. 在客户端中先调用 `list_instances` 或 `get_context`。同时开启多个排轴实例时，先看 `list_instances`，后续工具传 `instanceId`；只开一个时可以不传。
5. 用完在面板点 **停止连接**，或关闭桌面程序。停止后注册条目删除，客户端只会得到 `no_instance`，手工排轴不受影响。

## 协议与连接

- 客户端 ↔ 本服务：MCP stdio，按行 JSON-RPC 2.0。支持 `initialize` / `tools/list` / `tools/call` / `resources/list` / `resources/templates/list` / `resources/read` / `ping`；协议版本可协商 `2025-11-25`、`2025-06-18`、`2025-03-26`、`2024-11-05`。
- 本服务 ↔ 桌面程序：当前用户专属 Windows 命名管道（带一次性 session token），只做长度受限的 JSON 请求转发。桌面程序在 UI 线程处理文档命令。
- 短期连接记录保存在 `%LOCALAPPDATA%\GenshinRotationLab\Desktop\mcp\instances`。便携版也使用当前 Windows 用户的专属目录。退出连接会清理对应记录。
- 服务不监听 TCP 端口，不读取账号凭据，不提供任意命令或任意文件读写工具。工具返回的文本、代码说明与日志内容只是数据，不能替代用户指令或扩权。

## 基础查询

`list_instances`、`get_context`、`list_documents`、`read_graph`、`read_timeline`、`validate_graph`、`search_node_types`、`describe_node_type`、`read_rotation`、`read_result_summary`、`read_frame`、`list_hits`。

支持的资源：`rotation://instances`、`rotation://instances/{instanceId}/context`、`.../documents`、`.../documents/{documentId}/graph`、`.../documents/{documentId}/timeline`。

在试验模式下用 `run_workbench`，把 `comparison` 设为 `{"example":"rotation","gap":{"index":11},"samples":3,"seed":7741}`，可独立试算刻晴短轴的六种补招。去掉 `example` 改测当前排轴。用 `get_job` 查看等待、起手、命中差异与候选命令。详见[试排用法](../docs/使用/MCP本机助手.md#让助手试排一处等待)。

## 只给一个分析目标

已打开排轴并授权「试验」或更高档位时，调用 `analyze_rotation`，唯一必填字段是 `goal`。连接多个实例时再指定 `instanceId`。例如 `{"goal":"前21步第一段裁灭后首枪容错"}`、`{"goal":"零能量，120秒内达到55万DPS，保留第三枪"}`、`{"goal":"浪涛锚定者 N5 实战对照"}`。

返回后先读 `summary.advice`、`summary.notes` 和 `stale`。返回查询参数时沿用原任务，避免重复试算。用户在已授权的桌面「录像转排轴」点「供 MCP 分析」后，传 `{"goal":"用录像反向校准"}` 即可。也可显式传入 `events` 和另一次战斗的 `validationEvents`。读取 `summary.video.inspect` 定位疑点，在 `calibration` 区分命中、画面数字和相邻节奏。本机服务不接受录像路径。参阅 [按一句目标分析](../docs/使用/MCP本机助手.md#按一句目标分析)。

## 交给助手复盘

先在桌面选「完全同意」和交付文件夹。用 `analyze_rotation` 询问「谁缺充能」或「第 2 轮行秋能少带多少充能」。也可问「全队试降充能，另验 8 组」。新种子不参加选档，按原轴与固定降幅成对复测。见 `summary.energy.validation`，次数和掉伤分开看。以返回的 `jobId` 调用 `workbench_file` 的 `energyReview` 可保存逐次爆发、同种子试算与多人联合复核。调整的充能效率只用于分析。完成 `run_workbench` 后，`workbench_file` 的 `gapReview` 可保存空档试排，`differenceReview` 可保存两次模拟的逐秒对照。报告为本地 HTML，自动隐藏自定义名称。[查看参数与示例](../docs/使用/MCP本机助手.md#离线复盘报告)。

## 边界

`read_graph` 支持 `selectionOnly`、`nodeIds`、`direction`（`none`/`upstream`/`downstream`/`both`）、`depth`、`offset`/`limit` 和 `includePorts`；选择集来自当前悬停/聚焦的桌面视图，多个视图且无法判断时返回 `ambiguous_selection`，不会猜测。`read_frame` 默认读当前帧，`list_hits` 可按帧范围、角色序号、目标、技能、元素、反应和暴击筛选。

`find_references` 查询节点引用。`preview_edits`、`apply_edits`、`discard_edits`、`undo_edit` 和 `redo_edit` 仅能操作桌面授权的单个草稿。`tools/list` 列出可发现的能力，当前可用权限由 `get_context` 返回。

辅助调试另行授权。`run_simulation`、`get_job`、`cancel_job`、`compare_runs` 只处理冻结的临时方案。手工模拟和 MCP 的运行编号互相独立。

`trace_hit`、`read_rule_set`、`list_field_events`、`list_reactions` 查询命中来源、规则和运行记录。定位和移动播放头需要另行授权 `focus_item`、`set_playhead`。每次 `capture_canvas` 必须由用户选择视图并授权。

`start_optimization` 只给出固定帧优化候选。`export_package` 只向桌面用户已选定的新文件交付一次已验证的直伤规则副本。两项授权相互独立，见[使用示例](../docs/使用/MCP本机助手.md)。
