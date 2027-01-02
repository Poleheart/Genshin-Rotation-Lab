# MCP 只读接入

[文档目录](../README.md)　·　[项目首页](../../README.md)

桌面程序通过本机 MCP 只读服务，把正在编辑的蓝图、当前排轴和最近一次模拟结果提供给 Codex 等支持 MCP 的 AI 客户端。本文记载 M1 只读流程，最新草稿授权及工具边界见 [MCP 本机助手](MCP本机助手.md)。服务默认关闭，首次开启默认只读，再次开启会沿用手动选择的权限。

## 打开与连接

1. 点 **工具 → MCP 连接**，或在宽窗口点顶部的 **MCP**，打开「AI 连接 · 本机 MCP」面板。若要读取蓝图，请先在任一区域打开「蓝图编辑器」或「技能时间轴」；不打开蓝图也能读取排轴、结果摘要、指定帧和逐击。
2. 点 **只读**。状态变为「● 已连接 · 只读」。面板列出本机实例编号与当前可读蓝图文档。服务不会自动开启，关闭桌面程序或点 **停止连接** 后会删除本机注册条目并拒绝后续请求。
3. 复制面板中的「客户端配置」，放到支持 stdio MCP 的客户端里。配置只包含发布目录下的 `engine/js/node.exe` 与 `mcp/server.cjs` 路径，不包含 token 或注册目录。带占位路径的示例见 [client-config.example.json](../../mcp/client-config.example.json)：

```json
{
  "mcpServers": {
    "genshin-rotation": {
      "command": "C:/你的发布目录/engine/js/node.exe",
      "args": ["C:/你的发布目录/mcp/server.cjs"]
    }
  }
}
```

4. 重启或重连 MCP 客户端。让客户端先调用 `list_instances` 或 `get_context`。

同时开着多个桌面实例时，`list_instances` 返回各自的 `instanceId`；其他工具必须传 `instanceId`，否则得到 `ambiguous_instance` 及候选列表，不会按窗口标题猜。只开一个实例时可以省略。

## 示例请求

在支持自然语言工具调用的客户端中可以直接说：

- 「先看当前排轴的上下文和所有可读蓝图文档。」
- 「读取当前选中的节点及一层上游，解释为什么最终输出不对。」
- 「在当前蓝图里查所有与乘法有关的节点类型，并列出 `multiply` 的端口。」
- 「列出最近模拟中雷神在前 600 帧的逐击；再读 F30 的队伍面板和目标状态。」

对应的结构化工具名和参数见下节。AI 客户端通常会自动选择，不需要手工写 JSON-RPC。

## 只读工具

| 工具 | 用途 | 主要参数 |
|---|---|---|
| `inspect_lunaris` | 离线核对一份 Lunaris v1 战斗记录。可查总伤与取整差、队伍、前台分段、技能汇总和逐击 | `record` 传 JSON 对象，`section` 可选 `summary / team / windows / groups / hits`，用 `offset` 和 `limit` 分页，每页最多 100 条 |
| `list_instances` | 列出已开启连接的桌面实例和工作台档位（不返回 token/管道） | 无 |
| `get_context` | 当前计划、结果摘要、工作区区域、可读文档、活动文档与选择集 | `instanceId?` |
| `list_documents` | 所有可读蓝图/技能时间轴文档，含修订、节点/连线和诊断计数 | 无 |
| `read_graph` | 读取节点、端口、连线；支持选区、节点、上游、下游、双向邻域与分页 | `documentId?`、`selectionOnly?`、`nodeIds?`、`direction?`、`depth?`、`offset?`、`limit?`、`includePorts?` |
| `read_timeline` | 读取轨道与事件块，可按轨道、帧区间、分页 | `documentId?`、`trackId?`、`fromFrame?`、`toFrame?`、`offset?`、`limit?` |
| `validate_graph` | 当前修订的静态错误/警告、相关节点/端口、简单输出 | `documentId?` |
| `search_node_types` | 按类型编号或中文标题搜当前构建支持的节点类型 | `query?`、`offset?`、`limit?` |
| `describe_node_type` | 类型标题、默认节点字段、输入/输出端口、菜单选项 | `type` |
| `read_rotation` | 当前排轴方案（已剔除账号/凭据键）、当前帧、是否修改未运行 | 无 |
| `read_result_summary` | 最近模拟的均值 DPS、总伤害、角色构成、迭代、帧数、警告、当前帧 | 无 |
| `read_frame` | 指定帧（默认当前帧）的角色面板、资源、目标、护盾、星烁对象、事件和逐击 | `frame?`、`includeEvents?`、`includeHits?`、`includeDetails?`（默认 false） |
| `list_hits` | 筛选单次样本逐击 | `frameFrom?`、`frameTo?`、`actorIndex?`、`target?`、`skill?`、`element?`、`reaction?`、`critical?`、`offset?`、`limit?`、`includeDetails?` |

文档解析顺序：传 `documentId` 就只读该文档；不传时使用桌面当前悬停/聚焦的蓝图视图；只有一个文档时可用唯一文档；多个文档且无悬停/聚焦目标时返回 `ambiguous_document` 及候选，不猜测。`read_graph` 默认返回当前文档最多 60 个节点（`limit` 上限 200），`nextOffset` 用于继续分页；`read_timeline` 分页按事件；`list_hits` 默认 50、上限 200。工具错误以 MCP `isError: true` 和 `structuredContent.error.code` 返回，未知工具是 JSON-RPC `-32602`。

用 `inspect_lunaris` 时，传入解析后的完整记录，无需开启桌面端。工具不读取文件路径。整条请求上限为 999000 字节。大文件可在桌面端用 Ctrl+O 打开。

要查询已经模拟过的萍末，调用 `read_workbench_field`，选择 `section=objects`，用 `query=enigma` 查元虚判定中心、数量和主目标，用 `query=manifest` 查显化帧的景色。余迹仅供画面回看。

## 只读资源

跨页连线按起点所在页返回。读取整图时依次取到 `nextOffset` 为空，可还原全部连线。不同页的 `revision` 如果变化，请从第一页重新读取。单次请求约 1 MB，桌面响应最多 4 MB，超限请减小每页数量。

- `rotation://instances`：本机已开启连接的实例列表（脱敏）。
- `rotation://instances/{instanceId}/context`：同 `get_context`。
- `rotation://instances/{instanceId}/documents`：同 `list_documents`。
- `rotation://instances/{instanceId}/documents/{documentId}/graph`：图的前 200 个节点；更多用 `read_graph` 分页。
- `rotation://instances/{instanceId}/documents/{documentId}/timeline`：时间轴前 500 个事件。

资源模板可通过 `resources/templates/list` 发现；`resources/list` 只列出当前已开启实例及其文档，不返回 token 或管道名。

## 只读边界

- **M1 历史版本范围**：只读当前桌面状态。不会修改蓝图、排轴、选中集、焦点、播放头、文件或账号，也不会运行模拟或截图。`tools/list` 只注册只读工具且全部带 `readOnlyHint: true`；不在列表中的 `apply_edits`、`run_simulation`、`capture_canvas` 等返回 `-32602`。
- **凭据**：MCP 服务只读当前用户在本机注册目录里的实例条目；token 只在本机进程间的一次管道握手中使用，不进入客户端配置、资源或工具结果。命名管道使用当前用户限制（`CurrentUserOnly`），并校验 token；错误凭据返回 `unauthorized`。
- **隐私**：工具返回计划/蓝图的战斗数据、节点与结果，不返回真实 UID、登录材料、账号信息或本地文件路径。`read_rotation` 对方案递归剔除 `uid`、`account`、`cookie`、`token` 等敏感键。
- **故障**：桌面程序未开启连接时，工具返回 `isError` 的 `no_instance` 并提示先在面板开启；实例关闭后返回 `instance_unavailable`/`no_instance`。协议解析错误、未知方法、未知资源分别返回 JSON-RPC `-32700`、`-32601`、`-32002`。MCP 断开或关闭后手工排轴和模拟不受影响。

## 测试

点「开启只读连接」后，配置本机客户端并调用 `list_instances`。应能看到工作台实例。再关闭连接，下一次查询应找不到该实例。
