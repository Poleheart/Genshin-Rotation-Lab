# All examples come from the checked-in project. Never read private data directories.
param([switch]$ListOnly)
$ErrorActionPreference = 'Stop'
$root = Join-Path (Split-Path $PSScriptRoot -Parent) 'examples'
$dest = Join-Path $PSScriptRoot 'out/runtime/assets/examples'

$examples = @(
    '二维战场/triple-plan.json', '二维战场/pull-plan.json', '二维战场/turn-plan.json', '二维战场/mavuika-exit-plan.json',
    '05A/summon-plan.json', '05A/realms-plan.json', '03G/compare-plan.json',
    '10/behavior-guard.enemy.json', '10/behavior-overlay.enemy.json', '10/behavior-chain.enemy.json',
    'inventory/equipped.GOOD.json', 'inventory/swap-one.GOOD.json', 'inventory/equipped-plan.json',
    'inventory/kaeya-budget.csv', 'inventory/paired-kaeya.json', 'inventory/paired-bennett.json', 'inventory/paired-swords.GOOD.json',
    '03G/direct.rule.json', '03G/direct-hit.json', '06/lumen-plan.json', '06/lumen.element-set.json',
    '05A/summon-character.json', '07/train.json', '07/verify.json', '07/measurements.json', '动作宏/verdict-plan.json'
)
# Never enumerate the examples folder. A second copy or a new personal draft could
# otherwise replace a practice with the same number or enter the build by accident.
$tracks = @(
    '交互排轴/01 双桩走位与定向.json',
    '交互排轴/02 桑多涅分离目标（实验）.json',
    '交互排轴/03 那维莱特逐目标间隔（实验）.json',
    '交互排轴/04 四台机关逐个击破.json',
    '交互排轴/05 漏掉第 4 台.json',
    '交互排轴/06 纳西妲长按取景（实验）.json',
    '交互排轴/07 恰斯卡击发锁定（实验）.json',
    '交互排轴/08 希格雯逐段转向（实验）.json',
    '交互排轴/09 蓝图水流扫动.json',
    '交互排轴/10 蓝图逐目标记录.json',
    '交互排轴/11 蓝图取景名单.json',
    '交互排轴/12 那维莱特直射与自然收招（实验）.json',
    '交互排轴/13 利亚姆走位与闪避.json',
    '交互排轴/14 同场开盾对照.json',
    '交互排轴/15 战羊与铁爪引导冲撞.json',
    '交互排轴/16 蓝图远近选招.json',
    '交互排轴/17 闪避后追雷.json',
    '交互排轴/18 冰莲诱敌与范围判定.json',
    '交互排轴/19 以索忒 · 猎杀与生命之契.json',
    '交互排轴/20 倒下后换人接招.json',
    '交互排轴/21 重拳出击鸭 · 一击六个目标.json',
    '交互排轴/22 五只冲鸭机关 · 撞击与瘫痪.json',
    '交互排轴/23 浪涛锚定者 · 蓝盾与反噬.json',
    '交互排轴/24 凯亚 · 普攻命中与重置.json',
    '交互排轴/25 宵宫 · 冲刺后的箭.json',
    '交互排轴/26 荒泷一斗 · 冲刺保留连段.json',
    '交互排轴/27 招式记忆与换人.json',
    '交互排轴/28 追击、停步与重新索敌.json',
    '交互排轴/29 同级权重、记忆与兜底.json',
    '交互排轴/30 霸体、破韧与恢复.json',
    '交互排轴/31 齐射与交替.json'
)
$mapping = [ordered]@{}
foreach ($entry in $examples + $tracks) {
    $name = Split-Path -Leaf $entry
    if ($name -match '^(\d\d) ') { $name = 'track-' + $Matches[1] + '.json' }
    $mapping.Add("examples/$name", (Join-Path $root $entry))
}
if ($ListOnly) { return $mapping }
[IO.Directory]::CreateDirectory($dest) | Out-Null
foreach ($item in $mapping.GetEnumerator()) {
    Copy-Item -LiteralPath $item.Value -Destination (Join-Path $dest (Split-Path -Leaf $item.Key)) -Force
}
