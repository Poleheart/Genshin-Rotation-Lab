# MCP 本机助手

[项目首页](../../README.md) · [连接与读取](MCP只读接入.md)

## 先连接，再由桌面决定权限

点击 **工具 → MCP 连接 → 开启只读连接**。宽窗口也可直接点右上角的 **MCP**。把面板里的客户端配置复制给支持 stdio 的本机客户端。先调用 `list_instances` 和 `get_context`。多个实例必须给出 `instanceId`。连接时仅可读取可见蓝图、当前排轴及最近手工模拟。客户端可能将这些数据交给模型，请留意蓝图内的自定义文本。

服务会列出所有可发现的工具。能否实际使用，以桌面面板和 `get_context.permissions` 为准。每次重新连接都从只读开始。使用随程序提供的 `engine/js/node.exe` 和 `mcp/server.cjs`，两者与桌面程序需要来自同一版发布目录。

**授权范围是当前 Windows 用户下的这份桌面实例。** 同一用户下的其他本机客户端也能发现该实例、读取上下文及可用授权，因此仅在运行可信客户端时开启。预览归发起客户端所有，其他客户端不能应用或丢弃。客户端也只能取消自己发起的任务，桌面可以随时取消任一临时任务。停止连接会撤销本次全部授权。

### 让助手解释一次试配

工作台整合版支持单独授权的 [背包摘要](练度库与背包.md)。先在本机复算候选。若要判断第二轮充能为何不足，勾选「基线与试算」和「能量、等待与关键帧」，核对后点「允许本次只读查询」。请助手只申请 `trial` 和 `cycle` 并出示六位请求码。对上窗口里的码、申请字段和截止时间后，可允许一次或拒绝。请只交给可信客户端。试配数据可能被客户端发送给模型。

普通连接和调试授权都无法读取背包。读完后原许可失效。助手不能靠这两项操作改动库存或应用配装。没有现成试算时可先只看覆盖范围。客户端参数和七类字段见[只读联调](MCP本机助手.md)。

### 解释未触发的效果

用 `read_graph` 传 `selectionOnly=true`、`direction="upstream"` 查选中节点与上游。通过 `find_references(documentId,nodeId)` 查看 `executionInputs` 和 `disconnectedExecutionInputs`。例如霜印加层节点的 `in` 断开，就能指出执行线缺口。这个结果仅反映静态接线。要分析次数、目标和触发顺序，仍需查看对应运行的命中追踪。

## 在霜印副本上修改战技

1. 在 MCP 面板点 **霜印战技副本并授权**。也可以选择当前蓝图或工坊里一个挂载位。每次只授权一个内存副本。需要连续操作时，在创建或重新授权前勾选「该副本连续授权」。默认逐批审阅。
2. 在客户端说「读取已授权的霜印战技副本，找出增加霜印的节点，预览将它改成加 1 层，同时更新节点名。保留重击消耗和其他节点。」
3. 在面板点 **审阅差异**，检查节点、端口、轨道和参数的前后值。批准只授权当前批次，客户端再调用 `apply_edits`。也可以拒绝。更改在副本窗口即时可。
4. 可以手工按 Ctrl+Z、Ctrl+Y，或让客户端按变更编号撤销、重做。若其间手工编辑了副本，客户端不能跨过手工编辑撤销。停止连接或取消授权会清空未应用预览，已应用内容与手工历史留在窗口内。
5. 若要保留蓝图，请在副本窗口手工点 **另存蓝图副本** 并选全新文件。关闭副本窗口将丢弃内存草稿。此处不会注册角色、写回原蓝图或更改默认规则。

### 客户端调用顺序

`get_context` 返回本轮 `sessionId`、`draft.documentId`、`draft.revision`。读取原图与副本时请显式传文档编号。`find_references` 返回相邻连线、同组调用、共享变量使用节点和当前编译来源。`describe_node_type` 指定文档时可查看该图能否直接创建此类型及初始字段。

用 `read_graph` 找到 `type=skillAdd` 且 `stack=霜印` 的节点，将示意编号替换成实际返回值后调用 `preview_edits`。

```json
{
  "sessionId": "<当前授权编号>",
  "documentId": "<副本编号>",
  "baseRevision": 1,
  "requestId": "frost-preview-1",
  "commands": [
    {"op":"set_node","nodeId":"<霜印节点编号>","fields":{"value":1,"name":"霜印 +1"}}
  ]
}
```

保留相同的会话、文档和基准修订。调用 `apply_edits` 时移除 `commands`，改用预览的 `changeId`、`digest` 和新的 `requestId`。`approval_required` 表示等待桌面审阅，同一调用可用原参数重试。重复提交只重放原结果。同一请求编号配不同参数会返回 `request_conflict`。收到 `revision_conflict` 时先用 `discard_edits` 丢弃过时预览，再读取新修订重新生成差异。`discard_edits` 只需要会话、文档、请求和变更编号。`undo_edit`、`redo_edit` 还需要当下的 `baseRevision`。

### 支持的命令

| 命令 | 字段和约束 |
|---|---|
| `add_node` | `type,x,y,fields?,as?`。可用 `as:"$extra"` 建立批内编号，后续命令可引用。组定义用 `groupId` 指明。 |
| `set_node`、`remove_node` | 指定 `nodeId`。设置属性使用 `fields` 对象，白名单在 `get_context.draft.fields`。删除同时移除相连连线。 |
| `connect`、`disconnect` | 连接指定 `from,fromPort,to,toPort`，断开指定 `linkId`。已占用端口须先明确断开。 |
| `move_node`、`align_nodes` | 指定 `nodeId,x,y` 或 `nodeIds,axis`。按第一个节点的 x 或 y 对齐。 |
| `group_nodes`、`expand_group` | 传 `nodeIds` 生成组，可用 `as` 引用。展开传组调用的 `nodeId`。沿用画布的公式组和技能组边界检查。 |
| `set_parameter`、`move_modifier` | 组调用设置 `nodeId,parameterId,value`。重排内嵌修改器用从零计的 `fromIndex,toIndex`。 |
| `add_track`、`remove_track` | 新建传 `kind,name,as?`。删除传 `trackId`。锁定轨道不可改。 |
| `add_event`、`set_event`、`remove_event` | 均需 `trackId`。新建传 `name,frame,as?`。更新、删除传 `eventId`。可调整 `frame,duration,interval,count`。 |

一批最多 64 条命令，暂存一个预览，每份授权最多 256 个成功请求。无效引用、回路和类型错误整批拒绝。未接必填输入可作为有诊断的草稿，修复后才能用于试排。公开 Buff 写权限、原件删除、任意脚本和任意文件访问均不开放。

## 固定种子试排

在面板另行点击 **开启辅助调试（临时试排）**。草稿编辑与试排相互独立。用 `get_context` 取得 `debugId`。以下调用可让助手完成，无需在手工排轴里替换角色。

1. 用 `run_simulation` 传 `debugId,requestId,source,seed`。默认种子 12345，规则默认使用原生结算。来源 `current` 复制当前方案。来源 `original`、`draft` 使用授权的工坊角色原始副本、编辑后副本，须另传 `sessionId,documentId,baseRevision`。普通独立蓝图未绑定角色时无法作为动作直接试排。
2. 可指定 `duration`（至多 60 秒）、`iterations`（1 至 4）、`targets`（1 至 5）、`cycles`（1 至 12），以及至多 64 条结构化 `steps`。例如 `[{"who":0,"key":"skill","times":2,"zone":1},{"who":0,"key":"charge","times":2,"zone":1}]`。传入动作列表只覆盖临时方案。每次最多一个任务，限时 45 秒，保留最近四个。不会替换桌面结果或播放头。
3. 用 `get_job(debugId,jobId)` 等待完成，也可用 `cancel_job` 取消本次任务。成功后用 `read_frame`、`list_hits`、`read_result_summary` 传 `debugId,runId`。省略运行编号时仍读取手工模拟。用 `compare_runs` 传 `debugId,leftRunId,rightRunId` 查首个不同帧、逐击和总量差。
4. 对照乘区时分别运行 `source="zone",ruleMode="local",trace=true`，将 `zoneLayout` 分别设为 `same` 和 `independent`。实际伤害看逐击，`formulaProbe.value` 是以首击真实贡献、统一基础值 1000 重新求值的结果，两者口径不同。已有规则包可选 `compare` 或 `local`，缺包会明确拒绝。

关闭辅助调试会取消其任务并清空临时结果。关闭 stdio 输入或服务进程异常退出会清理该客户端尚未提交的预览，取消它发起的未完成任务。程序会删除每个任务的独立临时目录。若系统仍占用文件导致多次清理失败，面板和 `temporaryCleanupFailed` 会提示。任务的 `requestId` 只在同一客户端、同一授权和最近四个任务内用于重试，过期后请先核对上下文。

## 定位冰翎最后一次消耗

1. 开启辅助调试，用 `run_simulation` 传 `source="quill",ruleMode="local",trace=true,seed=12345` 与调试编号、请求编号。任务会重新编译 03H 对应版本的冰翎修改器，再将它挂在临时方案里。
2. `list_hits` 传 `debugId,runId,frameFrom=180,frameTo=180,actorIndex=1`。将两条结果各自的零基 `index` 传给 `trace_hit`，同样带上运行编号与调试编号。查看 `record.contributions` 中的 `before,after,value,status,blockedBy,location`。没有追踪快照时会明确返回 `trace_unavailable`。
3. 要跳转时，在桌面另选 **允许定位与移动播放头**。重新取 `get_context.viewId`，调用 `focus_item` 并传 `debugId,viewId,runId` 和来源中的 `documentId,nodeId,portId`。程序只打开对应的只读追踪图，选中节点并标出端口。其他已授权蓝图也可按节点或 `eventId` 定位。用 `set_playhead` 指定 `frame` 移动手工结果播放头，传入蓝图 `documentId` 则移动其技能时间轴。
4. 若需要图像，另点 **授权一次画布截图**，由用户选择具体视图。调用 `capture_canvas` 传 `debugId,viewId,captureId` 和对应 `documentId`。一次授权只允许一次截图，只返回画布 PNG，最大 1280×900、1.5 MB。注意图上自定义文字也会被发送。关闭视图授权会关闭追踪图并撤回未使用的截图授权。

## 领域成员与临时反应规则

- 双领域示例使用 `source="fields",seed=12346`。其他试排可用 `fieldTrace=true` 采集记录。调用 `list_field_events` 指定 `debugId,runId`，可按 `slot,state,target,fromFrame,toFrame` 过滤。成员加入、离开、授予、撤销和倍率分别用 `join,leave,grant,revoke,factor`。若 `dropped` 或 `excluded` 非零，不能把缺少记录当作没有发生。
- 元素实验用 `source="reaction",seed=43061,elementMode="local",trace=true`。先用 `read_rule_set` 查看绑定的元素和反应属性，再用另一个请求编号增加 `"experiment":{"reactionId":"flare","attributeId":"power","value":2}`。实验仅复制和重新编译已有反应包的一个数值属性，不能修改注册库。
- 调用 `list_reactions` 指定 `kind="reaction",reactionId="flare"` 查看触发帧、附着消耗和求值。用 `compare_runs` 读取数值差。把 `elementMode` 改回 `native`，去掉 `experiment`，再与实验前的原生运行比较。元素规则和直伤规则分别选择，二者默认原生。

## 预览固定帧的合法副词条

1. 先开启辅助调试，再选择 **允许副词条优化**。通过 `get_context` 读取 `debugId` 和 `optimizationId`。未指定 `runId` 时只复制当前方案、使用原生规则。传入临时运行编号则保留对应快照的绑定。
2. 以下是 `start_optimization` 的参数示例，用第一个角色的生之花搜索 F180 累计伤害。角色、部位、副词条均从 0 计数。省略 `key` 保留属性种类，`"*"` 允许合法替换，也可指定 `cr` 等属性与数值区间 `min,max`。若知道初始词条数，建议在部位中设置 `initial`。否则请核对 `result.meta[].note` 的推断说明。

```json
{
  "debugId": "<本次调试编号>",
  "optimizationId": "<单独优化授权>",
  "requestId": "flower-f180-1",
  "frame": 180,
  "seed": 12345,
  "budget": 3,
  "pieces": [{"who":0,"slot":0,"vars":[{"row":0},{"row":1},{"row":2},{"row":3}]}]
}
```

3. 用 `get_job` 查看基准 `base`、候选 `candidates` 和各部位强化记录 `patch[].proof`。搜索最多 2 个部位、16 个候选，初筛最多 2 次，复核最多 4 次。若 `exhaustive=false`，结果只代表本次搜索。非法组合会被拒绝。优化结果仅供预览，不替换配装。若当前方案超过 60 秒、5 个目标或 12 个循环，请先生成较短的临时试排再传 `runId`。

## 导出一个经过复验的直伤规则包副本

1. 完成带直伤规则的试排，例如上面的冰翎示例。点击 **核准规则包副本导出**，选中对应的运行，在桌面选定一个全新的 `.rule.json` 文件。发布副本会分配新编号，修订从 1 开始。现有引用保持不变，保留原版即可回退。
2. 客户端用 `get_context` 获取 `debugId,exportId,exportRunId`。调用 `export_package` 时将 `exportRunId` 作为 `runId`，并传 `debugId,exportId,requestId`。客户端看不到目标路径，也不能传入路径。授权仅供该次任务使用。
3. 程序在独立临时库中发布、导入、重新编译和重放。只有摘要一致、逐帧、逐击及总伤害相同才会创建文件。用 `get_job` 查看 `verifiedReplay` 和 `packageId`。取消、超时、目标被占用或重放不一致都不覆盖已有文件。再次导出需要重新核准。断开 MCP 后仍可用桌面的规则集编辑器导入副本。

目前只开放固定帧副词条搜索和已绑定直伤规则的独立副本。未开放技能参数反演、元素注册、批量升级和全局发布。
