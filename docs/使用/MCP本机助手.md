# MCP 本机助手

[项目首页](../../README.md) · [连接与读取](MCP只读接入.md)

## 先连接，再由桌面决定权限

点击 **工具 → MCP 连接**，核对当前档位后点 **开启连接**。首次使用可直接选 **只读**。宽窗口也可直接点右上角的 **MCP**。把面板里的客户端配置复制给支持 stdio 的本机客户端。先调用 `list_instances` 和 `get_context`。多个实例必须给出 `instanceId`。只读连接可查看当前排轴、可见蓝图、模组目录、非隐私首选项、手册和模拟结果。客户端可能将这些数据交给模型，请留意蓝图内的自定义文本。

服务会列出所有可发现的工具。能否实际使用，以桌面面板和 `get_context.permissions` 为准。每次重新连接都从只读开始。使用随程序提供的 `engine/js/node.exe` 和 `mcp/server.cjs`，两者与桌面程序需要来自同一版发布目录。

**授权范围是当前 Windows 用户下的这份桌面实例。** 同一用户下的其他本机客户端也能发现该实例、读取上下文及可用授权，因此仅在运行可信客户端时开启。预览归发起客户端所有，其他客户端不能应用或丢弃。客户端也只能取消自己发起的任务，桌面可以随时取消任一临时任务。停止连接会关闭服务并清除会话凭据。

## 让助手操作当前方案

在「连接权限」点一项即可连接。**完全同意** 会一起开启当前方案连续编辑与自动保存、蓝图副本连续授权、试排、播放头定位、副词条优化、模组操作、工作区和非隐私首选项。点 **只读** 可一并收回。试验只在临时副本操作，协作还可移动播放头，在窗口核对差异、点「批准本批修改」后由助手提交。**只在面板里手动切换档位。** 关闭连接、退出客户端、切换方案和重启桌面程序都会保留上次选择。软件仍需手动开启连接，按钮会显示即将使用的档位。

切换方案或负责操作的客户端离开后，旧会话结束，待批准的提案、助手任务、撤销记录、文件位置和练度选择都不会带到新会话。重新读取 `get_context.workbench` 获取 `mode`、`sessionId`、`documentId` 和 `revision`。界面里选的 **完全同意** 对应 `full`。实例列表的 `workbenchMode` 显示当前档位，顶层 `mode` 保留对早期蓝图与调试工具的兼容含义。

选定资料、画布和导出位置时再展开资源区。需要只开一项时，切至只读并展开「选择资源或单独授权」。高级脚本请在桌面编辑。

1. 从 `get_context.workbench` 获取本次 `sessionId`、`documentId` 和 `revision`。旧版 `mode` 仍表示蓝图副本及调试状态。用 `list_workbench_commands` 查命令、参数、单位和范围。
2. 调用 `preview_workbench`，提交上述两个编号、`baseRevision`（所读修订）、唯一的 `requestId` 和 `commands` 数组。试试 `[{"op":"simulation.configure","parameters":{"duration":120,"iterations":1000,"fixedSeed":12345}}]`。同一批最多 128 条，出错会指出所在行。
3. 取得 `changeId`、`digest` 和差异后，用相同的基准修订和新的请求编号调用 `apply_workbench` 或 `discard_workbench`。若提示等待批准，获准后原样重试。中断重试使用原请求编号，重复提交只执行一次。手工修改后须重新预览。
4. 提交后在桌面按 Ctrl+Z，或让同一客户端用最新修订和 `undoId` 作为 `changeId` 调用 `workbench_history`，方向为 `undo`。重做使用 `redoId` 和 `redo`。助手不能越过手工操作撤销。

### 按一句目标分析

已打开方案并授权「试验」或更高档位时，用 `analyze_rotation`。只需提供 `goal`。工具会在当前文档与修订上建立只用于计算的快照。多个桌面实例同时运行时再提供 `instanceId`。只读档位保留原状。

```json
{"goal":"前 21 步第一段裁灭后普攻为什么会断"}
```

```json
{"goal":"零能量，120 秒内达到 55 万 DPS，保留第三枪","budget":18,"samples":3}
```

```json
{"goal":"浪涛锚定者 N5 实战对照"}
```

```json
{"goal":"零能量开局，哪些大招会卡住"}
```

```json
{"goal":"第 2 轮行秋能少带多少充能","focus":"energy","samples":3}
```

充能分析先看 `summary.energy` 下的 `planned`、`cast`、`unrequested` 和 `team`，再看各步的 `samples`。建议以 `tested` 中实际复测过的档位为限。队员的 `points` 表示充能效率变化的百分点，`trialER` 表示试算面板。多人一起下调要查看 `joint.passed`，并检查 `lowerSamples` 和 `worstDelta`。充能变化只用于诊断，不能通过 `study.candidate` 保存为真实装备。

**固定降幅再验**　向 `analyze_rotation` 提交目标「全队试降充能，另验 8 组」。`samples` 只指定选档组数。另验 1 至 16 组，由目标指定。读取 `summary.energy.validation` 的 `requested`、`tested`、`stable`、`regressions`、`incomplete`、`lowerSamples` 和 `pairs`。若 `tested` 为零，先看 `reason`。未跑满、原轴受阻和新增问题都不会通过。时点通过仍需检查伤害下降。匿名复盘包含相同的逐组对照。

1. 先读 `summary.focus`、`summary.conditions`、`summary.advice` 和 `summary.notes`，核对时长、初始能量、难度及复测条件。目标有数值时查看 `summary.target`。以试算过的候选为限。需要时用 `focus` 明确指定 `timing`、`damage`、`energy`、`encounter` 或 `video`。
2. 默认等待约 16 秒，`waitMs` 可设 0 至 25000。若返回 `get_job` 与 `read_workbench_study` 参数，直接用这些参数依次查询同一任务，等 `status` 为 `completed` 后读报告。首屏最多 20 行。出现 `nextOffset` 时继续分页。报告过期时先重算。不要重复提交原目标来查进度。
3. 步骤 `step`、队伍位置 `slot`、轮次 `cycle` 和次数 `repeat` 从 1 起。容错支持 `endStep`、`offsets`、`shiftMode` 和 `pacing`。候选预算为 1 至 96，DPS 用 1 至 5 组种子，合计最多 120 次候选复算。各候选独立计算。
4. 桌面「录像转排轴」复核后，用户可在已有试验授权的会话点「供 MCP 分析」。此时只传 `{"goal":"用录像反向校准，先看哪里"}` 即可。只为当前方案、修订和授权会话使用已选的结构化观察，`summary.desktopRecording` 表明用了这份选择。修改、撤回或更换会话不会改授权档位。已发出的分析可能仍持有快照。工具不读取录像路径，也不传图片、原片标识或桌面备注。

当 `kind=input` 时，`ms` 是首次可见亮键，`releaseMs` 是随后首次确认不亮的毫秒数。第一帧就亮或亮起前有遮挡时标 `clippedStart=true`，只作定位。找不到松开时刻时省略 `releaseMs`。两端可靠时 `heldMs` 为按住时长。R 开关瞄准用 `key=aim, cue=toggle`，不会作为射击加入草稿。

返回行的 `overlap.intervalMs` 和 `overlap.frames` 从本次亮起计到下一次重叠亮起，不能据此认定前招被打断。反向校准的 `inputToHit` 配对明确且有松开证据时，附上 `releaseToHitMs` 和 `releaseToHitFrames`。例如 −25 帧表示松开前 25 帧就已命中。它和按下至命中的读数共用同一条样本。木桩换行位置只在桌面复核页显示，经用户补记后才会进入观察记录。

也可按原片时刻提交 `events`，显式记录优先。没有按键显示时不要补按键。把不确定的事件标为 `low` 或 `unknown`。导出记录中的队员编号必须先对应当前队序，建议在桌面完成映射。

```json
{
  "goal": "从战斗录像还原排轴",
  "reference": false,
  "events": [
    {"ms": 900, "slot": 3, "key": "swap", "kind": "active"},
    {"ms": 1680, "slot": 3, "key": "skill", "kind": "cast", "confidence": "medium"},
    {"ms": 2010, "slot": 3, "key": "skill", "kind": "hit"},
    {"ms": 2410, "key": "unknown", "kind": "gap"},
    {"ms": 3370, "slot": 2, "key": "swap", "kind": "active"},
    {"ms": 3920, "slot": 2, "key": "burst", "kind": "cooldown"}
  ]
}
```

- 只传「前 21 步第 18 步逐帧容错，前后 9 帧」即可要求连续区间。不另设 budget 时，会为单键与整段安排 36 次试算。显式上限优先，最多 96 次。问「第 3、5 步组合试排，稳定优先」时会先试单项，再独立复算组合。
- 纯画面在「供 MCP 分析」后，可以问「录像试调估计起手」或「录像连续等球，8 组种子」。分别查看 summary.video.reliability 下的 fitTrial 和 sequenceTrial，说明退化、完整执行和成对伤害。返回 canSave 后才可在 study.candidate 里用索引 5 或 6 预览。微调按首组选时，其余组复核。连续等球另用一整批新种子，改前和改后均检查。明确的 budget 优先。
- 「连续等球，8 组种子，扩至 64 组」仍只用前 8 组选时，另外 56 组只验证。sequenceTrial.same 与 holdout 分别给出首批和新种子，tested 是两批总数。出现更早受阻时，先报告种子和步号，即使完成数增加也不能称为稳定通过。
- 原始缺口可带结束毫秒 untilMs。confirmedMiss 只用于逐次核对后明确确认未出手的点按战技回显。助手不能根据没有配对就自行认定失败。录像证据和原始输入保留。

每段提交 1 至 512 条记录。`ms` 为相对录像开头的整数毫秒，按非降序排列。槽位按当前队伍编号，未知动作可省略。来源可为 `agent`、`manual`、`hud`、`overlay`、`meter` 或 `floating`。设 `reference` 为 false 可独立还原，仍需队伍和环境。时间版覆盖最多 600 秒。

- `input` 只表示画面确实显示的按键尝试。`cast` 为可见出手，`estimate` 为估计起手。`observedMs` 给出估计所依据的画面时间。`windowMs` 记录采样范围。`hit` 表示首次命中，`ready`、`damage`、`gap` 分别是就绪、未归属出伤和遮挡。这几类都不会增加出手。飘字可附带色类 `tint` 和一致读数次数 `readings`，不得据此认定归属。
- 只有用户确认的低置信动作才考虑采用。提交 `include` 为 true 可试采，false 表示忽略。只有第三枪后的第一枪候选可以在这一步试 `restart`。对照 `summary.video.hypothesis` 中的段数和移动帧数，查看证据后再选择。
- 独立复验传 `validationEvents`。可选的 `timerRuns`、`validationTimerRuns` 分别记录可见倒计时的 `firstMs`、`lastMs` 和剩余秒数 `remaining`。疑似变速、剪切或暂停时先核对原片。不同录像的时间戳各自从原片开头计。

- 对木桩片段，可问「录像只取计时段，检查伤害差距」。只在有可靠起止和首招时按计时段复算。可选的 `damageTotals` 按原片时间递增，每项含稳定显示的 `firstMs`、`lastMs` 和按方案队伍顺序排列的整数累计值 `values`。最多 1600 组。查看 `summary.video.damage.compared`、`members` 和 `segments`。缺少可比条件时只返回原因和可确认的读数。
- 问「录像只取计时段，校时版容易在哪掉招」，或在已有桌面选择时问「校时版换种子稳不稳」。`summary.video.reliability` 给出每个种子下校时版和顺序版的首次受阻步骤、按原因汇总的组数和原片时刻。使用 `budget` 指定成对复算组数，默认 8，至少 2，最多 32。从本次种子起逐次加一。组内不重新校时。此项不改变 `samples` 的原有用途。
- 在上述结果中检查 `strict.firstFailures[].energy`。模拟有普通爆发的能量快照时，`min / max` 是请求帧的能量缺口，`times` 按首次补足所需的帧数分组，`source` 仅保留能明确归属的同帧回能名称。单组可查 `samples[].energy`。下一次输入前、切人前或资料中断前没观察到补足的组计入 `missing`。不能换算成固定按键延迟或实机成功率。
- 也可直接问「录像只取计时段，第 24 步缺多少能量」。这里的步号按**录像草稿中逐次动作**计算，连续普攻合并成一行后仍按每次输入编号。当前编辑器可留空。查看 `summary.video.reliability.requested`，其中 `earlier` 指此前已失败的组，`failed` 指首次受阻就在这一步的组，`passed` 指通过这一步的组。不把此前已失败的样本算作后续成功。
- 「从 GOOD 组队」创建独立临时方案，不向原方案的 MCP 会话提供观察或背包。想继续用 Agent 分析时，在桌面另存方案与观察，打开该方案后导入观察，再点「供 MCP 分析」。
- 问「录像校准奈芙尔 E 接幻戏」。`observedMs` 和 `observedWindowMs` 标记资源变化的实际观测时刻和采样间隔。估计起手不参与命中拟合。战技与幻戏首跳分别来自同一队员的两次独立读数。达到条件时，`summary.video.calibration.continuation` 给出长按试验、受阻步骤和能否另存。未看到按键时按住区间只是待验证的解释。

- 没有木桩统计时可问「录像从首招复算 120 秒，检查掉招」。也可传 `videoDuration`（整数秒，5 到 600）。已选桌面观察时，明示的时长优先。看 `summary.video.window` 的 `startMs`、`endMs`、`excluded` 和可选 `introMs`。初始前台早于第一招候选时，只有片头自动标记且没有换人或按键才会跳过这段等待。区间外的原观察保留。
- 查看 `summary.video.evidence` 区分按键、统计和无归属数字，`pendingNormals` 表示待选普攻。低置信的 `normal1` 至 `normal6` 需逐项核对。奈芙尔的 `ordinary` 表示普通重击，`phantasm` 表示幻戏。若 `calibration.points[].hudOnly` 为真，`pipToDew` 和 `dewToDew` 量到的是图标间隔。向用户说明缺少首跳，不可用估计起手反推实机参数。
- 问「录像第 24 步延后爆发能不能打完」或「录像从首招复算 120 秒，试算等球」。`summary.video.reliability.trial` 记录单招后移的帧数、起点、`same` 选时样本、`holdout` 另一批种子。若可让出相邻接招时间，另有 `adjacent.edits` 和相同的比较字段。报告目标步通过数、整条完成数、原本成功改后失败的 `loss` 和新受阻的步号。每批按 `budget` 组比较。目标仅问缺口时不会额外执行延后对照，试算没有写入选项。
- 问「录像第 24 步爆发延后 15 帧」可以指定步号和相对延后量。`trial.manual` 为真时，帧数来自目标。只支持一次爆发和一个正整数帧数。若步号不对、超出时长或赶上下一输入，报告原因并停止该项试验。没有指定帧数时才按前一批失败样本选择常见的回能间隔。
- 问「对比顺序版 DPS」或「录像逐组伤害」。`reliability.damage` 表示顺序版减校时版，`samples[].damage` 可查看每组 DPS 和总伤差。延后试验在 `trial.same`、`trial.holdout` 与 `trial.adjacent` 的分组下使用同样的字段。看平均差 `delta` 时同时看升降组数、两版均完整的 `complete` 和遭遇击败封顶的 `capped`。不剔除受阻组，缺失时不汇总。不同候选的差额不能相加。
- `damage.byCompletion` 将配对分为 `both` 两版都完成、`baselineOnly` 仅校时版完成、`candidateOnly` 仅对照版完成和 `neither` 两版都受阻。各类都有组数 `count`，有样本才给出平均差 `delta` 和中位差 `median`。`damage.reversal` 为真时需分别解释全体和两版都完成的子集，不能据平均差断言每次完整循环都增伤。可选的 `reliability.suggestion` 只指导本批模拟的复核顺序，不能代替游戏实测。普通「提高 DPS」仍针对当前编辑器。
- 选择录像后，「只取计时段」优先用可核对的木桩计时。明确指定的 `videoDuration` 优先于目标里的时长和桌面设置。临时选择不会改写桌面记录。普通编辑器的时序问题仍用当前轴。要按录像草稿编号试验，请在目标中包含「录像」或「校时版」。

5. 采纳前先经 `preview_workbench` 查看 `study.candidate`。DPS、多波关卡和走位回位按报告中 `eligible` 为 true 的行选零基 `index`，容错仅提供诊断。录像按整段提案，0 表示时间版，1 为顺序版，2 为校时版，3 为独立复验通过的命中试验，4 为仅限本次的持续长按试验。第 3 类和第 4 类分别要求 `summary.video.calibration.trial.canSave` 和 `summary.video.calibration.continuation.canSave` 为 true。采纳遵循原有授权和提案流程，分析不自行应用。复杂工作流也可用 `start_workbench_study` 的 `advice` 模式。

诊断时可按下面的字段给出带依据的建议。

- DPS 明细的 `sources.top` 按槽位与伤害来源列出平均差额和前后命中数，`otherDps` 为剩余差额。若出现 `summary.comparison.largestLoss.cutoff`，用 `limit` 与 `late` 说明哪一击在第一组落到时限外，不把额外一秒计作可追回的总伤。
- 录像明细的 `drift` 是相对首个匹配点的偏移，`interval` 是局部间隔。用 `fromEvent` 回查起始记录，`ms` 为观察间隔毫秒，`observed`、`expected`、`delta` 分别为观察值、原轴值和差额，单位是帧。按键回显不能证明技能生效。

- 校准看 `summary.video.calibration.points`，其中 `from`、`to` 是从 1 开始的事件编号。`hitToHit` 含接招等待，`displayOnly` 仅表示数字出现。`groups` 的候选取自主片，`validationSamples` 是独立复验。复核建议先给出录像秒数、证据和不确定处，再说明能否试算。
- 在当前方案已经选择录像后，可直接问「为什么没打出第一段裁灭」或「用录像核对第三段裁灭按早了没有」。`points[].gate` 记录亮起与出手的媒体时刻、相隔帧数及可选的按键证据。`first` 是未配到出手的回显，`offset` 为相对亮起时刻的有符号帧差，采样区间重叠时 `relation` 为 `overlap`。`pairedMs` 只在能单独配对时提供。两者都不能判定游戏是否接受该键。问第一段解封会查爆发后的首次亮起，问长按战技则查开场姿态。

详见 [怎样核对录像与损失](排轴分析与录像还原.md)。

### 让助手排一轮动作

用 `inspect_workbench` 查 `section=actions` 及 `slot=0` 的动作编号和参数提示。下标从 0 开始。批内按顺序执行，`gap` 是该步执行前的插入位置，留空则放到分区末尾。用 `zone=0/1/2` 指定起手、循环区或收尾。复制动作时会一起复制绑定的走位和朝向。可用 `inspect_workbench` 的 `section=plan` 加本次会话、文档、提案编号及摘要查看完整待应用方案。

```json
[
  {"op":"rotation.clear"},
  {"op":"rotation.insert","parameters":{"who":0,"key":"skill","zone":0}},
  {"op":"rotation.insert","parameters":{"who":0,"key":"attack","times":3}},
  {"op":"rotation.loop","parameters":{"first":1,"last":1,"cycles":4}}
]
```

### 查角色、武器和木桩

用 `inspect_workbench` 的 `section` 查询 `characters`、`weapons`、`sets`、`parts`、`stats`、`monsters`、`encounters`、`templates`，可传 `query` 按名称查找。武器查询额外指定 `slot` 会按队员筛选。使用返回的编号和 `list_workbench_commands` 里的命令。预览支持跨参数、装备类型、敌人机制与交互轨道校验。

- `team.select` 使用角色默认配置，`team.swap` 保留角色动作，`team.remove` 同时删除该角色动作。桌面上右击队员也能换位。
- 用 `inspect_workbench` 查询 `sets` 时，`minStar` 和 `star` 给出星级区间。若 `circletOnly=true`，部位只能选 4。内置套装的 `pieceOptions` 列出可用试配件数。例如祭雷之人用 `{"who":0,"slots":[4],"set":"prayersforwisdom","pieces":1}`。普通套装可选 2 或 4 件。自建头冠的套装字段设 `circletOnly=true`，挂载用 `minPieces=1`。
- `gear.artifact` 传部位 0–4 和完整副词条数组，例如 `[["cr",6.6],["cd",13.2],["em",42]]`。未列出的副词条补空。自由配装与面板一致，强化规则由优化器另做检查。
- `enemy.positions` 用 `positions` 数组按顺序放置 1–5 根木桩，每项给出 `x`、`y` 和 `radius`（米）。它会启用交互轨道。传空数组恢复默认布置。木桩附着和基础抗性分别使用 `enemy.aura` 和 `enemy.configure`。

### 试排、对照与采纳

- 用工作台授权调用 `run_workbench`。传预览的 `changeId`、`digest` 试算副本，省略两者按当前方案运行。它保留方案的时长、样本数、随机种子、规则、敌人和轨道。最多 600 秒、1,000 次模拟，一次任务最长运行 600 秒，单份结果上限 160 MB。旧 `run_simulation` 仍按原有小样本预算运行。
- 复核[附着冷却练习](专题交互练习.md#有伤害为什么没附着)时，传入 `comparison` 对象 `{"example":"icd","samples":1,"seed":7741}`。使用试算权限即可，无需写入模组。任务结果中的 `attachment.rows` 保留第一组成对试算的原版与假设版命中，可对照 `damage`、`applied`、`opened`、`resets` 和 `cooldownNode`。假设版只改树下琴的冷却组。要比较全部显化各自计时与共用冷却，选 `manifest`。
- `get_context.workbench.commandContract` 是桌面命令版本，`runtime` 是本机组件检查摘要。用 `inspect_workbench` 的 `section=runtime` 重新核对文件变动，不需要开启模拟权限。如收到 `command_mismatch`，请先在[运行检查](工作区与命令.md#运行检查)核对配套文件，更新后重新连接。检查不会申请权限或自动重放之前的写入。
- 从 `get_context` 获取 `debugId`，搭配 `jobId` 查询 `get_job` 或取消 `cancel_job`。任务完成后可用 `runId` 读取逐帧、逐击、伤害来源与 `read_workbench_report`。其中 `section=energy` 给出能量、站场与各原因等待时间。幻戏、事件和逐帧取单次样本，伤害均值与能量等待取整批。
- 在同一修订中，先试算 A 并放弃提案，再试算 B。用 `compare_runs` 对照两次运行。若选 A，放弃 B，预览 `plan.from_trial` 并传 A 的运行编号。调用 `apply_workbench` 时一并传入相符的 `runId`，就能同步应用方案和结果。
- 正式运行当前方案可传 `publish=true`。运行期间手动编辑或换了结果，将保留试排并返回 `publishSkipped`。同时运行 1 个助手任务，保留最近 4 项。变更权限或断开会清除临时任务。重新模拟后请重新读取结果编号。

### 让助手试排一处等待

可以直接说「帮我看看第 12 步前能补几下，后续技能不能晚。先用三组种子试，给我看最早变化的一击，先别改方案」。

1. 选择「试验」。让助手读取当前文档和修订，调用 `run_workbench`，其中 `comparison` 填 `{"gap":{"index":11},"samples":3,"seed":7741}`。界面第 12 步对应索引 11。填入待审的 `changeId` 和 `digest` 可改测该副本。传 `publish=true` 会被拒绝。
2. 若只想看示范，改为 `{"example":"rotation","gap":{"index":11},"samples":3,"seed":7741}`。这次只用「05 刻晴与萍末」删去三组普攻接重击的练习方案，不能同时传待审副本。示范只返回数据。去掉 `gap` 则仍为原先的两套固定排轴对照。
3. `gap.cycle`、`gap.repeat` 都从 1 起。自动切人前的等待要填 `auto=true`。默认 `allowDelay=0`，可放宽到 180 帧。按 1 到 8 组相同种子复测，比较的是全部轮次。只测一组时，数字仅供观察。
4. 用 `get_job` 取回结果。`preferred=keep` 表示保留原轴。每个候选的 `pairs` 列出各组的等待、起手、秒伤、丢失的命中和第一击差异。首组的 `timeline` 采用起始帧计入、结束帧不计入的区间。「补两组」应让等待从 153 帧缩到 43 帧，仍在 F815 起手。补三组则晚 12 帧。
5. 先看 `fits` 是否守住约束，再看 `favorable` 是否减少总等待、提高平均秒伤且没有一组下降。若有可用的 `commands`，交给 `preview_workbench` 复核。若从待审副本出发，先保留原提案命令，放弃旧预览后组合成「原提案命令 + 补招命令」重新预览。文档、修订或待审对象已变化时，旧结果只供查看。示范方案不会提供可写入个人排轴的命令。

多目标时每组的 `targets` 列出按目标统计的命中次数和伤害，最多 32 行。`targetCount` 是实际目标数。`linkedBefore`、`linkedAfter` 是可以归到具体动作的命中数。`targetLosses` 至多举出六处原动作漏掉原目标的记录，总数见 `affectedTargetPairs`。`lostHits` 与 `lostApplications` 分开累计。若 `totalsOnly=true`，部分动作缺少完整目标信息，只能核对该动作的次数。

更多用法见[试排空档](排轴与逐帧.md#试排空档)。

### 编排走位与多目标，展示差异

- 在 `preview_workbench` 中使用 `input.configure`、`input.timing`、`input.move`、`input.aim`、`input.remove`。用 `at` 指定绝对帧，或者用 `step` 和 `offset` 绑定某步动作。动作行从 0 起，锁定目标槽从 1 起。移动的 X、Y 表示方向。展开循环、扫动和取景的参数可查 `list_workbench_commands`。
- 用 `read_workbench_report` 的 `section=enemyDecisions` 查看自主行为的选择。`target=1` 选第一个敌人，`query=距离过远` 也能匹配落选招式。`frame` 是判断帧，`moves` 按引擎检查顺序列出，`skipped` 表示后续条件未检查。按 `nextOffset` 继续，每次最多 8 条。与 `section=enemyActions` 同帧对照即可查看起手后的锁定、命中或规避。沿用原模型、固定行动轴和没有记录的旧回放返回空列表。
- 用 `read_workbench_field` 按帧看场上物件、半径、角色朝向和命中判定。用 `section=attacks`、`missesOnly=true` 和目标编号筛出漏击。请注意截断帧，未记录的时段不能推断为漏击。
- 用 `read_workbench_series` 检索数据，再传 `ids` 逐帧读取。传入 `rightRunId` 可查第二次试排与左侧的差值。若两次更换了队员，请同时核对两侧列名。
- 「完全同意」下先读 `read_workbench_view`，再将返回的 `layoutId` 与工作台会话、修订、新的请求编号一起交给 `arrange_workbench`。先 `workspace.new` 新建曲线分区，再 `area.split` 加入战场或逐击。每一步用上次返回的新布局编号。`view.curves` 的 `compareRunId` 允许加入同帧长的 B 组试排。附加曲线只用于本次对照。`view.seek` 联动逐帧和回放。布局撤销 `area.history` 与方案撤销分开，未保存的蓝图和录制不会被助手关闭。

### 助手和我核对同一张逐击表

- 用 `list_hits` 的 `where` 传入桌面条件 `actorId`、`skill`、`reaction`、`target`、`element`、`critical`、`query`。按完整伤害来源和反应名精确匹配，`reaction=无反应` 可专查未标反应的命中。需要读取角色固定编号时先传 `where={}`。带 `where` 返回的 `sumDamage` 是所有匹配记录的合计，分页不影响合计。原来在顶层使用的技能和反应关键字仍可用。
- 「完全同意」下，先读 `read_workbench_view`，选择可见的逐击或综合分析分区。用 `arrange_workbench` 的 `view.hits` 将条件和 `area` 一起放进 `parameters`。只传 `area` 清除筛选。读取视图时有关键字会返回 `hasKeyword`，不会返回你输入的搜索文字。
- 用 `view.baseline` 的 `action=capture` 锁定桌面基准。用 `read_workbench_report` 的 `section=difference` 比较，`group` 可选 `actor`、`skill`、`reaction`、`target`。也可传 `debugId`、`againstRunId` 与 `runId` 比较两次已完成的试排，变化量为后者减前者。仅在你希望清除桌面基准时使用 `action=clear`。

### 从本机档案组队，试配后复核

在「AI 连接」选好档位，展开「选择练度、蓝图、画布或导出位置」，点「选择练度与背包」。同一 UID 的练度与背包显示在同一项，离线背包可单独选择。只把愿意交给所连接客户端和模型的资料提供给它。更换、停止共享或断开会清除本次的临时任务和待审提案。已经应用到方案的装备随方案保留。

- `get_context.workbench.profile` 提供临时 `profileId`。用 `read_workbench_library` 查 `roster` 练度、`characters` 库存角色、`weapons`、`artifacts` 或 `materials`。用 `library.member` 或 `library.team` 预览载入练度。档案名称、真实 UID、原始文件、备注和本机物品编号不会随目录发出。
- 试配先查 `list_workbench_studies`。调用 `start_workbench_study` 并传 `mode=inventory`。例如 `settings` 填 `{"profileId":"所选档案编号","roles":[{"who":0,"slots":[0,1,2,3,4,5]}],"borrow":"none","budget":24,"seed":7741}`。部位 5 表示武器。用 `force` 的部位键和本次返回的 `itemId` 固定单件。可通过 `otherRuns` 同时核验至多四支队伍的占用。
- 用 `get_job` 等待完成，再用 `read_workbench_study` 分页读取候选。提交 `mode=verify`，参数为原任务的 `jobId` 与行号 `index`。复算通过后，以复核任务编号和队号调用 `preview_workbench` 的 `study.candidate`，审阅后应用。库存发生变更必须重新读取。试配不扣除库存或材料。

### 让助手直接按已装备配装排轴

可以这样提问。

> 只看我勾选的背包，按本人已穿装备更新当前队伍。谁缺了哪一件先告诉我。用同一个种子试算前后差异，等我看过再采用。

在「AI 连接」选中本机档案，只需勾选背包的角色、武器和圣遗物三栏。扫描文件只提供了装备时，助手不会去练度库替你补角色。希望只看结果时，使用允许试排的档位。

1. 调用 `read_workbench_library`，取当前会话、文档和档案标识，传 `section="equipped"`。返回 `team` 按排轴顺序列出当前队员，`items` 按背包角色编号分页。查询条件只用于筛选后者。完整配装的 `ready` 为真，`allowed` 同时判断当前队伍位置、预留、重复和是否有变化。只有空位时才能直接加入队外角色。
2. 用 `preview_workbench` 提交操作 `library.equipped`。参数为当前 `profileId` 与 `members` 数组，每项只填从零开始的 `slot` 和角色 `id`。例如练习中可以传 `[{"slot":0,"id":"kaeya"},{"slot":1,"id":"bennett"}]`。操作与桌面共用配装检查。任一人缺少可用装备、重复或位置不符，整个提案不生效。
3. 使用 `run_workbench` 试算当前方案和带有 `changeId`、`digest` 的预览。核对后按本次授权采用或放弃提案。采用后，`workbench_history` 可以一次撤回。更换本机档案、修改背包或原轴后，需重新选择或生成预览。

此操作只带入角色练度、当前武器和五件圣遗物。授权时请记住，模型可读取所勾选栏目内的属性和装备归属。此操作不会分享角色获取日期、货币数量、材料、预留队名或本机物品编号。

### 让助手试补缺件

> 看看背包中哪些角色缺圣遗物。用空闲库存试补当前队伍里的凯亚，比较缺件基准和最好的三个候选。先复算第一名，暂时不要带入。

1. 在「AI 连接」选中背包并分享角色、武器、圣遗物三栏。先查 `read_workbench_library` 的 `equipped` 栏目。只缺圣遗物且其他记录正常时，`items[].missingSlots` 列出缺少的部位，0 至 4 依次是花、羽、沙、杯、冠。该记录仍为 `ready=false`。不能直接用 `library.equipped` 采纳。
2. 调用 `start_workbench_study`，`mode` 选 `inventory`。用下面的 `settings` 指定背包角色。档案编号取自当前会话。省略 `roles`，不要附加另一队、升级、借用、合成或未知装备者选项。

```json
{
  "profileId": "本次选中的档案编号",
  "fillMissing": "kaeya",
  "seed": 74029,
  "samples": 1,
  "budget": 24
}
```

3. 通过 `get_job` 确认完成，调用 `read_workbench_study` 查看候选。摘要中的 `gap.slots` 和 `gap.available` 按相同次序列出缺件部位及空闲数量。基准由扫描时练度、武器、已穿戴部位和空位组成。查看 `stats.combinations`、`stats.assessed` 和 `stats.complete`，区分穷举和有限尝试。
4. 队内试补使用原方案的动作，照常通过 `verify` 复核候选，再预览 `study.candidate`。预览中要核对角色练度及全部装备，确认后才应用。选择另一档案或导入新库存后需重做试配。
5. 角色不在队里时加入 `"solo": true`，只测一次单人普通攻击。复算成功时返回 `verified=true`、`readOnly=true`、`applicable=false`，不能用单人测试替换队伍。桌面端可[另存为独立练习](练度库与背包.md#缺圣遗物时先试补)。

#### 只试部分空闲装备

先用 `read_workbench_library` 查询可选数量。需要分享背包中的角色、武器和圣遗物三栏。下面只限定冰伤杯，其他缺件部位也会返回。

```json
{
  "sessionId": "当前会话",
  "documentId": "当前文档",
  "profileId": "本次选中的档案编号",
  "section": "gapOptions",
  "fillMissing": "kaeya",
  "gapFilters": [{"slot": 3, "main": "cryo%"}]
}
```

- 在 `items` 里按 `slot` 找部位。`total` 是该部位未筛选的可选件数，`matched` 是筛选后件数。外层 `total` 统计缺件部位数，`combinations` 是所有部位的组合总数，用十进制字符串返回，分页不会改变这个总数。
- `bySet`、`byMain`、`atLeast[0..20]` 分别给出换套装、换主词条、换最低等级后的件数。每次只换一项，其余条件继续生效，包括指定件。`anySet` 和 `anyMain` 表示单独放开套装或主词条后的件数。没有可选装备时可据此放宽条件。
- 此查询只读数量，不会启动模拟，也不返回物品编号或单件属性。请勿混用 `query`、`equippedBy`、`part`。要指定一件，再用 `artifacts` 查询该部位明细。

确定范围后，在库存试配的 `settings` 里增加 `gapFilters`。例如只试冰元素伤害加成杯和至少 +16 的理之冠，其他空位沿用原有范围。

```json
{
  "profileId": "本次选中的档案编号",
  "fillMissing": "kaeya",
  "gapFilters": [
    {"slot": 3, "main": "cryo%"},
    {"slot": 4, "minLevel": 16}
  ],
  "seed": 74029,
  "samples": 1,
  "budget": 24
}
```

- 用 `read_workbench_library` 查询 `artifacts` 时，可指定 `part` 和 `equippedBy: ""` 只看本部位明确空闲的物品。每个缺件部位只列一次。单件套装用 `set` 填物品的 `key`，主词条用 `main`，强化等级下限用 `minLevel`（0 至 20）。不限定的条件不填。
- 若只想使用某一件实物，给对应部位加上 `itemId`，值取当前会话所选档案返回的代号。不能填本机编号、其他档案的编号、其他角色正在使用的物品，或用筛选条件覆盖预留和禁借。
- 各条件同时生效。如果没有可选实物，会返回 `gap_unavailable`。请说明是哪个部位、哪组条件未满足。不要擅自放宽用户指定的范围。
- 复算前核对 `gap.beforeFilters`、`gap.available` 和 `gap.combinations`。三者分别给出原始可选数量、筛选后各部位数量和筛选后的组合总数。固定实物的条件只标记 `specified`。用结果中的换装清单确认使用哪一件。

[缺件练习](../../examples/inventory/README.md#试补缺件练习)的两顶空闲理之冠都是 +0。用上面的条件应得到空池提示，去掉最低等级条件后剩两种搭配。

### 让助手从身上的一件开始比较

> 试试给凯亚换一个空之杯。只看背包里空闲的满级杯子，用他身上这件作对照。队友和手法都不改。比较过哪些杯子，原件会退到哪里，先告诉我结果。

要找还没强化的部位，可先用 `read_workbench_library`，传 `section: "equipped"` 和 `unleveledOnly: true`。每行的 `artifactLevels` 按部位列出 `slot`、`star`、`level`，只收录星级和强化等级齐全的已穿戴圣遗物。缺件没有对应行。查询空闲候选时请去掉 `unleveledOnly`。

角色配装齐全时，先用 `read_workbench_library` 读取可用数量。角色、武器、圣遗物三栏都需要授权。

```json
{
  "sessionId": "当前会话",
  "documentId": "当前文档",
  "profileId": "当前档案",
  "section": "swapOptions",
  "swapEquipped": "kaeya",
  "part": 3,
  "gapFilters": [{"slot": 3, "minLevel": 20}]
}
```

把 `profileId`、`swapEquipped`、`part` 和可选的 `gapFilters` 放入 `start_workbench_study` 的 `inventory` 模式 `settings`，再设置 `seed`、`samples` 和 `budget`。部位按花、羽、沙、杯、冠从 0 到 4 编号。`slot` 必须与 `part` 相同。若角色缺件，改用上一节的 `fillMissing`。两种模式不能同时使用，也不能附带普通试配的 `roles`、借用或升级。

- 读取结果时，`swap.baseline` 为 `equipped`，表示基准取扫描时本人全套装备。`comparison` 的 `improved` 表示已试的可行候选中有提升，`keep` 表示可保留原件，`noEligible` 表示已试候选均未达到条件。结合 `stats.complete` 说明是否覆盖全部筛选范围。
- 在换装顺序中，`itemId` 是换上的空闲物品，`displacedItemId` 是退回背包的原件。两者都是会话代号。按选定候选做 `verify` 后才可预览 `study.candidate`。
- 设 `solo: true` 可做单人普攻。即使校验通过，`readOnly` 仍为真，不能将它应用到当前方案。

### 跨部位单件试换

先用 `read_workbench_library` 查 `section = swapOptions`。把单部位的 `part` 去掉，改为 `allParts: true`。返回的 `combinations` 是可用实物数量之和。原件禁借的部位返回 `locked: true`。下面是用于 `start_workbench_study` 的 `inventory` 模式 `settings` 示例。只选满级时，五个部位都要明确写出最低强化等级。

```json
{
  "profileId": "当前档案",
  "swapEquipped": "kaeya",
  "allParts": true,
  "gapFilters": [
    {"slot": 0, "minLevel": 20}, {"slot": 1, "minLevel": 20},
    {"slot": 2, "minLevel": 20}, {"slot": 3, "minLevel": 20},
    {"slot": 4, "minLevel": 20}
  ],
  "seed": 74029, "samples": 1, "budget": 128, "goal": "dps"
}
```

- 五个部位共享一个候选上限。只读、共享范围和更换档案后的过期规则与单部位一致。不要同时传 `part`、`roles` 或 `fillMissing`。队外角色可用 `solo: true` 进行只读练习。
- `stats.parts` 按部位列出可用数 `available`、实算数 `tried` 和达标数 `passed`。`comparison` 表示禁借 `locked`、无可选 `empty`、未试 `untried`、未达标 `noEligible`、有提升 `improved` 或保留原件 `keep`。先看 `stats.complete`，只对已试范围下结论。
- `best` 是该部位首选的候选编号，`bestIndex` 是传给 `verify` 的从零起索引，可能为 0。没有可用首选时两者均为 null。`delta` 按优化方向返回，正值表示改善，目标为等待时正值表示少等了多少秒。总榜和各部位首选都能复算。对照时只更换一件，不把五个部位的收益相加。

### 固定帧优化与参数反演

实验使用桌面的计算器。每次任务使用独立的请求编号。可在当前排轴、待审提案或保留的运行上操作，任务返回后先核对输入和复核样本。留存任务与模拟合计最近 4 个。

1. 用 `fields` 传观测帧，按返回的 `kind` 和 `field` 选统计或逐帧目标。还可用 `hit` 目标限定队员、敌人、来源和时间段。以 `bounds` 核对强化次数与词条上下限。
2. 用 `optimize` 提交 `pieces` 和多个 `goals`，可设权重、约束、搜索预算、初筛与复核样本。只改合法圣遗物副词条。通过约束的候选可用 `study.candidate` 预览。若启用 `restoreSource`，会一并恢复该实验的输入方案，请核对整份差异。
3. 用 `inputs` 找到可调整的公开参数。用 `measure` 从参考排轴取值，或录入实测目标，再以 `fit` 指定上下限与步长。可在 `validation` 里提供另一条不同动作的验证排轴及观测目标。验证轴只在训练结束后评分。请检查误差、并列候选和警告，未做独立验证时不能据此断言参数唯一。

### 从节点组做一把武器，装进排轴

「完全同意」下，助手可在模组管理器建立独立对象。内置条目保留原样。可以这样说。

> 复制凯亚的节点版，把普通攻击改成五段。建一个元素精通节点组，分别挂在一把单手剑和一套两件套上。用这名角色打一轮，给我看命中帧和元素精通。如果已有同名对象，另外建副本。

1. 用 `read_workbench_mods` 的 `guide` 查类型和步骤，`list` 中 `state=Native` 查询内置原型，`state=Published` 查询注册对象。目录返回的 `entryId` 绑定到具体内容，`id` 是排轴引用的稳定编号。用 `source` 查源图，较大对象按 `part` 从 0 读取，或指定角色的 `slot`。`references` 列出使用者和依赖。
2. 用 `preview_workbench_mod` 的 `new` 建立对象，`copy` 制作独立副本，`revise` 编辑当前修订。每次最多 64 步。角色用 `normals` 调普攻段数，`move` 设出伤帧，`trait` 管理天赋和命座，`graph` 指定技能或天赋挂载位。可从已有技能图、另一名角色的挂载位、授权副本或节点命令生成。装备用 `mount` 和 `unmount` 管理节点组，套装另填 `minPieces`。怪物可挂载事件组。元素、反应默认使用相应的公式模板，直伤和元素规则集分别编译。
3. 编译通过后可按 `changeId` 检查预览，用 `apply_workbench_mod` 提交同一份摘要，或传 `decision=discard` 放弃。每次保留一份模组预览。发布新修订、`migrate` 更新旧节点与挂载、`recycle` 移入回收站时，在「AI 连接」确认影响范围。仍有引用可先解除挂载或换成其他对象。用 `restore` 原位恢复，永久删除留给桌面。更新冲突请重新查询。
4. 在普通方案提案里用 `team.select`、`gear.weapon`、`gear.artifact`、`enemy.bind` 选择注册对象。用 `rules.bind` 挂载已发布的直伤或元素规则集，模式可选 `compare` 对照、`local` 局部启用或 `native` 恢复原版。对象发布不会自动改写现有排轴。方案操作可撤销，注册批次可在「记录与回退」查看。

#### 让助手交付一整组角色

先让助手开一份空白试验，指定角色版本与试排组合。比如「使用已注册的 7.4 V2 甘雨和萍末，配爱可菲、沃雅妮莎。排一轮五箭，检查章典是否结算两次，列出等待原因。先给我看结果，保留当前排轴。」拿到结果后再选定导出目录。角色包保留全部可编辑蓝图，单独的排轴保留该次使用的角色快照。重新打开排轴后要按新会话授权。

- 大图可在 `read_workbench_mods` 的 `section=source` 传 `compact=true`。这会省去与蓝图默认值逐项相等的字段，显式覆盖非零默认值的 0 仍保留。仍按返回的分段信息取齐内容后再解析。
- 已有完整的蓝图源图时，`graph` 步骤的 `definition` 可以直接使用该对象。至少要保留源格式、节点和连线，并保留原有节点组、端口、时间轴及稳定编号。它与 `entryId`、`template`、`draftId` 互斥。编译后的执行计划不能代替源图。
- 新建天赋或命座后，紧跟的一步 `graph` 可以用 `slot="$last"` 挂载到刚刚创建的位置。其他步骤应写明确的挂载位。角色资料可以一并设置 `region` 和 `body`。
- 对于队伍条件，可在角色初始化图的「启用特性」中选择「自定义队伍特性」，填写共用名称。在「对象属性」读取单人特性，在「统计集合」按该特性计数。静态归属在初始化前统一登记，有时限的施放记录使用「队员标记」。名称须去掉首尾空白，最多 144 个 UTF-8 字节。
- 完整样例见 [启玄角色包与六份排轴](../../examples/7.4/README.md)。示例包不含连接凭据，打开示例也不会对当前连接授予权限。

### 只更新角色包里的两处节点

打开「模组管理器 → 文件 → 迁移与发布 → 局部修订 → 试一试」，查看青枰与萍末的两处元素战技范围。点「逐项核对」，按角色或节点编号筛选。青枰「刻下棋盘」组有两个半径 5 米的节点。名称为「5 米」的范围查询改为 5.25 米，「楸枰 · 半径 5 米」保持原值。输入 `n_d294` 可筛到前者。萍末的示意值从 8.5 改成 8.25。[练习清单](../../examples/模组管理/两处范围调整练习.json) 的 `practice=true` 只读取随附示例，不能写入。这些数值只用来演示修订。

1. 在桌面选择「完全同意」。用 `read_workbench_mods` 的 `section=ports` 查询 `entryId`、角色挂载位 `slot`、节点 `nodeId`。在节点组内另传 `groupId`。返回参数值、类型、连线、范围、选项和当前对象的 `definitionDigest`。制作本地文件时，将这份摘要填入对象的 `sha256`，填入对应的 `kind`、`id`、`revision`，设置 `practice=false`。本地文件只接受下列三种端口和连线命令。打开后仍需确认写入。
2. 助手可直接使用 `preview_workbench_mod`，设 `action=batch`。每个 `objects` 条目用 `entryId` 锁定一个当前注册版本，附上 `steps`。图步骤写 `op=graph`，角色另填 `slot`。每批 1 至 12 项，每项最多 64 步，每图最多 64 条命令。对象与操作合计最多 512，预览限时 10 秒。超出请按依赖分批。
3. 核对返回的 `steps` 依赖顺序、`summary` 分组数量和 `changeCount`。首批最多展示 128 组、64 处改动。若有更多，可用 `read_workbench_mods` 的 `section=changes` 逐页读取，携带相同的 `sessionId`、`documentId`、`baseRevision`、`changeId`、`digest`、`sourceDigest`。用 `objectKey`、`slot`、`nodeId`、`changeKind`、`query` 筛选。每页最多 100 条，按 `nextOffset` 续读。排轴预览也能使用此入口。长值标有 `compact`，可再读对应源图。
4. 用 `run_workbench` 的 `comparison` 传 `modChangeId`、`modDigest` 和 `objectKey`，逐个复测当前排轴用到的候选。打开「AI 连接」查看具体改动，再批准或放弃。保存后如有其他改动、源图存在未保存的编辑或预览过期，先处理冲突，再重新读取和预览。
5. `apply_workbench_mod` 成功后保存 `batchId`。本次会话可用 `action=revert` 和该编号预览撤回，再确认。断开后用桌面的「记录与回退」。若后续修订已改动同一对象，回退会被阻止。当前排轴继续使用自己的快照，需要时从「批量升级」更新。

### 保存方案、图表和模组包

在「完全同意」下展开「选择练度、蓝图、画布或交付位置」，点「项目与文件夹」。可以选择交付目录，或单独选取已有的排轴、工作区布局或发布包。助手只能看到你选择和本次新建的文件。可随时撤回。

- `read_workbench_files` 返回本次文件授权编号 `shelfId`。选新文件、换目录或撤回后重新查询。用 `workbench_file` 指定操作，保存时只填不带扩展名的文件名，同名会停止。
- `plan` 保存方案，可指定试算的 `runId`。用返回的 `fileId` 和 `open` 重开。用 `new` 新建空白排轴。打开或新建会保留权限档位，并返回 `refreshContext`。重新读取工作台上下文，再针对新方案操作。
- `curveCsv` 和 `curvePng` 导出所选曲线，先用 `read_workbench_series` 取得 `ids`。填入试算 `runId`，可选 `rightRunId` 和包含两端的 `first`、`last` 帧。`report` 保存完整报告，`frame` 导出指定帧与战场，`verification` 另外输出单样本复算记录。
- `bundle` 按 `entryIds` 输出依赖完整的模组包，可携带一份 `runId` 的示例。`import` 先校验再并存导入，需要独立副本可设 `copy=true`。替换、分卷和永久删除请在桌面完成。

大型模组包需要逐项编译。只有 `bundle` 和 `import` 的桌面处理时限为 45 秒，连接端最多等待 50 秒。普通操作仍为 10 秒和 12 秒。连接中断或超时时，助手不会自动重发。请先查看模组管理器或交付文件夹。若本次授权仍有效且已记录成功回执，重发相同请求编号和内容会取回原回执。若尚未提交，重发将重新执行，不要把重发当作只读查询。
- `layout` 导出当前工作区，`all=true` 导出全部已打开的标签。`layoutImport` 作为新标签导入。工作区另有 `workspace.template` 保存个人模板、`workspace.personal` 从模板创建、`area.pin` 固定当前帧等操作。用 `read_workbench_view` 查参数。

### 离线复盘报告

可以直接说「把刚才的试排存成一份离线复盘，列出不同种子的耗时和漏掉的目标」，或「把这两次模拟做成一份结果对照」。先在桌面选择「完全同意」和交付文件夹，再开始试算。改变授权会清空旧任务。「试验」可以算，不能存文件。

- **充能诊断**　以 `analyze_rotation` 返回的充能任务 `jobId` 调用 `workbench_file`，传 `action=energyReview` 和不带扩展名的 `name`。同时传当前 `sessionId`、`documentId`、`baseRevision`、`requestId` 和 `read_workbench_files` 返回的 `shelfId`。导出的是该任务的完整匿名报告，不限于助手读到的第一页。不得指定路径或实名字段。
- **空档试排**　例如给 `run_workbench` 的 `comparison` 填 `{"example":"rotation","gap":{"index":11},"samples":3,"seed":7741}`。等 `get_job` 显示已完成，再给 `workbench_file` 传 `action=gapReview`、该任务的 `jobId` 和 `name`。当前方案、待审副本和随包示范三种试排都可保存。只做普通版本对照的任务不能用于这里。
- **两次模拟**　把同一份文档、同一修订的两个不同模拟结果交给 `workbench_file`。传 `action=differenceReview`、基准的 `runId`、对照的 `rightRunId` 和 `name`。先看时长和随机种子是否相同，再看第一次命中差异与逐秒变化。[查看对照页的读法](排轴与逐帧.md#保存离线对照)。

两种操作都要附带当前的 `sessionId`、`documentId`、`baseRevision`、文件授权 `shelfId` 和新请求编号 `requestId`。只填文件名，扩展名会自动补为 `.html`。重试同一请求返回原回执，另存请换文件名与请求编号。若修改了排轴、撤销了待审试排或任务已过期，请重新试算。

报告在本机生成，断网也能查看和打印。助手版固定隐藏自定义名称，文件中仍有具体的战斗数值。分享前请自行检查内容和文件名。

### 找功能和调整设置

`list_workbench_capabilities` 会按当前界面列出工作区和菜单入口，说明对应的助手命令与仅能手工处理的操作。可以用 `read_workbench_guide` 搜索本机手册，再按 `pageId` 阅读，或用 `arrange_workbench` 的 `view.guide` 在桌面定位。

`read_workbench_preferences` 可查外观、战斗配色、编辑、快捷键、新排轴默认值。用返回的 `version` 与字段编号组成的 `values` 一并提交给 `apply_workbench_preferences`。保存前会检查整组值和快捷键冲突。账号、存储、隐私和声明选项保留在桌面。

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
| `set_port` | 指定 `nodeId,portId`，从 `value`、`choice`、`text` 选一项。组内另传 `scopeId`。输入已有连线时先改上游或明确断开。 |
| `show_port` | 指定 `nodeId,portId,direction,visible`。方向为 `input` 或 `output`。已有连线时禁止隐藏。 |
| `rewire` | 指定 `linkId` 和要修改的 `from,fromPort,to,toPort`。沿用原连线编号和次序。 |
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
