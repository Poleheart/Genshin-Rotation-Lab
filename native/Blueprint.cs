namespace Rotation;

// Stage 01 of the visual programming plan: a versioned blueprint document, a
// small arithmetic node set, static checks and one shared evaluation used by
// both the editor preview and the later engine compiler.

enum PortType { Number, Text, Exec, StackRef, Integer, Boolean, Percent, ModifierRef, TaskRef, BuffKey, BuffRef, BuffEffect, Area, Contact, Damage, Aura, Counter, Follow, ObjectRef, ObjectSet, Listener, RuleFactor, RuleAmount, RuleAny, ObjectSlot, Menu, Center, Sort, Limit, Rotation, Cooldown, Labels, Snapshot, Flight, Poise, Blunt, Halt, Reaction, AttackRef, HitRef, ResultRef, ModDefinition, ModBinding, StoredStats, SceneLink, SceneSubject, HitRecord, ViewSpec, EnemyPatrol, EnemyActor, EnemySchedule, EnemyTempo, EnemyGeometry, EnemyImpact, EnemyHazard, EnemyMove, EnemyFollow, EnemyMemory }
enum IssueLevel { Error, Warning }

sealed record PortDef(string Id, string Label, PortType Type, bool Required = false,string MenuId=null);

sealed record Issue(string Code, IssueLevel Level, string Message,
  string NodeId = null, string PortId = null, string LinkId = null, string[] Related = null) {
  internal IEnumerable<string> Locations=>NodeId==null ? [] : [NodeId,..Related??[]];
  internal string DiagnosticId=>Code switch {"stack.unknown"=>"REF_MISSING","stack.required"=>"REF_REQUIRED",_=>Code};
}

sealed class BlueprintNode {
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public int AttackVersion {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public List<string> StrikePorts {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public List<string> SeparatedInputs {get;set;}
  [System.Text.Json.Serialization.JsonIgnore] internal List<BlueprintNode> Channels {get;set;}=[];
  [System.Text.Json.Serialization.JsonIgnore] internal BlueprintGroup PendingGroup {get;set;}

  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public AreaSettings Area {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public List<string> ParameterOutputs {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public string MenuId {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public string ParameterHint {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public List<string> ConfigurationInputs {get;set;}

  // A view over a RuleBook is never serialized as an ordinary blueprint.
  [System.Text.Json.Serialization.JsonIgnore] internal RuleFace Rule {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public string ResultSocket {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public Dictionary<string,string> SlotLabels {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool Collapsed {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool Muted {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool PerObject {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool FirstSlotRetired {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public double Width {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public RuleOffer Offer {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public ModSignature Modifier {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public SignalSchema Signal {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public GroupBinding Binding {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public ActorTiming Timing {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public LaunchOptions Launch {get;set;}
  public string Id { get; set; } = "";
  public string Type { get; set; } = "input";
  public string Name { get; set; } = "";
  public double X { get; set; }
  public double Y { get; set; }
  // number | percent | text. Percent values are divided by 100 only when read.
  public string Unit { get; set; } = "number";
  public double Value { get; set; }
  public bool Exposed { get; set; } = true;
  [System.Text.Json.Serialization.JsonIgnore] public List<BlueprintNode> Arguments {get;set;}=new();
  [System.Text.Json.Serialization.JsonIgnore] public List<BlueprintNode> Returns {get;set;}=new();
  public BlueprintDoc Formula { get; set; }
  public Dictionary<string,double> Overrides { get; set; } = new();
  public string Text { get; set; } = "";
  public string Note { get; set; } = "";
  // Stage 02 equipment properties. Only the fields relevant to the node type
  // are written to the IR.
  public string Key { get; set; } = "";
  public string Event { get; set; } = "skill";
  public string Who { get; set; } = "self";
  public string Check { get; set; } = "stacksAtLeast";
  public string Stack { get; set; } = "";
  public string MissingStack { get; set; } = "";
  public string Status { get; set; } = "";
  public int Num { get; set; }
  public string BuffKind { get; set; } = "stat";
  public string Stat { get; set; } = "em";
  public string Tags { get; set; } = "bloom,hyperbloom,burgeon";
  public int Duration { get; set; }
  public bool Hitlag { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool WaitRecovery { get; set; }
  public int Delay { get; set; }
  public int SetCount { get; set; }
  public bool Rotate { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public string Exclusive {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public string UniqueStatus {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool ReplaceClaim {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool RefreshClaim {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool PublicKey {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool BindLayer {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool IncludeEnd {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool FrameAligned {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool RefreshOnAdd {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool ProviderScope {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool TimerOnly {get;set;}
  public bool RequireExec {get;set;}
  public bool RefreshAll {get;set;}
  public bool PublicSettings {get;set;}
  public bool FilterReactions {get;set;}
  public List<string> Allowed {get;set;}=new();
  public int Max { get; set; } = 3;
  public int ICD { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public string IcdTag {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public string IcdGroup {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool Nightsoul {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool PlungeImpact {get;set;}
  // Stage 03B skill graph fields.
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool Shared { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool Real { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public double Flat { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public double IgnoreDefense { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool SkipStats { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool InheritStats { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public string WithStatus { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public string WithoutStatus { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool Overlap { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public double Bonus { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool BoundFlight { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool KeepCallbacks { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool IgnoreInfusion { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool HitWeakPoint { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public string Arkhe { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public string Scaling { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool Deployable { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool NoImpulse { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool SplitDamage { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public string ShieldElement { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool FollowActive { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public string StrikeKind { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool ParallelCycle { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool VortexImmune {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public string DefaultSet { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool KeepOrder { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
  public bool BeforePlayer { get; set; }
  public bool PerCast { get; set; }
  public bool Overdrive { get; set; }
  public string CondVar { get; set; } = "";
  public string CondOp { get; set; } = "gte";
  public int CondValue { get; set; }
  public string CondVarB { get; set; } = "";
  public string CondVarB2 { get; set; } = "";
  public string CondVar2 { get; set; } = "";
  public string CondOp2 { get; set; } = "gte";
  public int CondValue2 { get; set; }
  public List<double> Table { get; set; } = new();
  public string Element { get; set; } = "cryo";
  public string HitTag { get; set; } = "charge";
  public bool Beam { get; set; }
  public double BoxW { get; set; } = 3;
  public double BoxL { get; set; } = 15;
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public double OffsetX {get;set;}
  public double OffsetY { get; set; }
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public double RotationDegrees {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public int ObjectClass {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool ShareClass {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool ScenePickup {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public string PickOrder {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool SpawnWorld {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public int TravelFrames {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public int TravelDelay {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public double TravelAngle {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool FacePrimary {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public double TravelRadius {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool StopOnContact {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool TraceOnly {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public double SpawnSearchRadius {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public double SpawnX {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public double ElementRadius {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool AbilityTarget {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public int PullWeight {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool RetainElement {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public double GadgetUnits {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public double SpawnY {get;set;}
}

sealed class LinkEnd {
  public string Node { get; set; } = "";
  public string Port { get; set; } = "";
  public LinkEnd() { }
  public LinkEnd(string node, string port) { Node = node; Port = port; }
}

// Exec and data links are distinguished by the ports they join, so the file
// cannot disagree with itself about a link's kind.
sealed class BlueprintLink {
  public string Id { get; set; } = "";
  public LinkEnd From { get; set; } = new();
  public LinkEnd To { get; set; } = new();
}

sealed class BlueprintDoc {
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public List<EvidenceNote> Evidence {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public EnemyLayout Enemy {get;set;}
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public SocketPanels Panels {get;set;}
  public string Format { get; set; } = Blueprint.Format;
  public int Version { get; set; } = Blueprint.Version;
  public string Id { get; set; } = "";
  public string Name { get; set; } = "未命名蓝图";
  public string Kind { get; set; } = "formula";
  public GearDefinition Gear { get; set; }
  public CharacterAbility Ability { get; set; }
  public string Created { get; set; } = "";
  public string Updated { get; set; } = "";
  public double Zoom { get; set; } = 1;
  public double PanX { get; set; }
  public double PanY { get; set; }
  public List<BlueprintNode> Nodes { get; set; } = new();
  public List<BlueprintLink> Links { get; set; } = new();
  public List<BlueprintGroup> Groups { get; set; } = new();
  public List<TimelineTrack> Tracks { get; set; } = new();
}

// A reusable fragment of a node graph. Group nodes reference it by id and the
// compiler inlines its chain at the reference site.
sealed class TimelineTrack {
  public string Id { get; set; } = "";
  public string Name { get; set; } = "轨道";
  // beam | sweep | heat | state | release | period
  public string Kind { get; set; } = "beam";
  public bool Locked { get; set; }
  public bool Hidden { get; set; }
  public bool Disabled { get; set; }
  public List<TimelineEvent> Events { get; set; } = new();
}

sealed class TimelineEvent {
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public ActionClip Clip {get;set;}
  public string Id { get; set; } = "";
  public string Name { get; set; } = "";
  public int Frame { get; set; }
  public int Duration { get; set; }
  public int Interval { get; set; }
  public int Count { get; set; }
  public string UntilVar { get; set; } = "";
  public int UntilValue { get; set; }
  public Dictionary<string,double> Overrides {get;set;}=new();
  public TimelineEvent CopyAt(int frame) {
    var copy = (TimelineEvent)MemberwiseClone();
    copy.Id = "e" + Guid.NewGuid().ToString("N")[..8];
    copy.Frame = frame;
    copy.Overrides=new(Overrides);copy.Clip=Clip?.Copy();
    return copy;
  }
  public string Sequence { get; set; } = "";
  public double Value { get; set; }
  public string Stack { get; set; } = "";
  // trigger | enter | exit | period | cancel
  public string Phase { get; set; } = "trigger";
  public string Group { get; set; } = "";
}

sealed class BlueprintGroup {
  [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
  public SocketPanels Panels {get;set;}
  public string Id { get; set; } = "";
  public string Name { get; set; } = "节点组";
  public List<BlueprintNode> Nodes { get; set; } = new();
  public List<BlueprintLink> Links { get; set; } = new();
}

sealed class BlueprintResult {
  public bool Ok { get; set; }
  public List<Issue> Issues { get; set; } = new();
  public List<(string NodeId, string Name, double Value)> Outputs { get; set; } = new();
  public BlueprintOutputs Lookup { get; } = new();
}

// Lookup keeps the tuple list readable while still allowing fast access.
sealed class BlueprintOutputs {
  readonly Dictionary<string, double> map = new();
  public double? this[string nodeId] => map.TryGetValue(nodeId, out var v) ? v : null;
  internal void Add(string nodeId, double value) => map[nodeId] = value;
}

static class Blueprint {
  public const int Version = 2;
  public const string Format = "genshin-rotation/blueprint";
  public const string Ext = ".json";
  public static readonly string[] LegacyTypes = ["input", "constant", "add", "multiply", "output",
    "event", "condition", "addStack", "resetStacks", "buff", "timer", "stackGroup", "refine", "stackCount",
    "skillVar", "skillEntry", "skillPeriod", "skillIf", "skillBranch", "skillAdd", "skillSet", "skillState",
    "skillHit", "skillCap", "skillRelease", "varGet", "talent", "consPick", "activePick", "skillGroup", "skillTimeline"];
  public static readonly string[] Types=[..LegacyTypes,"menuValue","menuSelect","frame","pending","cancelTask","pieces","equipBranch","statMod","mount","unmount","mounted","formulaGroup",..BuffClosure.Titles.Keys,..SkillImpact.Titles.Keys,..StrikeNodes.Titles.Keys,..StrikeNodes.ChannelNames,..SkillFlow.Titles.Keys,..ObjectNodes.Titles.Keys,..ClockNodes.Titles.Keys,..ActorOps.Titles.Keys,..SharedNodes.Titles.Keys,..FormulaOps.All.Keys];
  public static readonly string[] Units = ["number", "percent", "text","integer","boolean","amount","factor"];
  public static readonly string[] Events = ["skill", "burst", "attack", "reaction", "bloom", "hyperbloom", "burgeon", "lunarbloom", "heal","equip","piecesChanged","unequip","hit","damage","externalDrain"];
  public static readonly string[] Checks = ["stacksAtLeast", "stacksBelow", "status", "gameStatus", "active", "setCount", "tag"];
  public static readonly string[] BuffKinds = ["stat", "react", "attack"];
  public static readonly string[] Stats = ["em", "cd", "cr", "atk%", "atk", "hp%", "hp", "def%", "def", "er", "heal", "dmg%",
    "pyro%","hydro%","cryo%","electro%","anemo%","geo%","dendro%","phys%","atkspd%","base_atk","base_hp","base_def",
    "pyro_res","hydro_res","electro_res","cryo_res","dendro_res","geo_res","anemo_res","physical_res","movespd%","taken%",
    "pyro_duration_reduction","hydro_duration_reduction","electro_duration_reduction","cryo_duration_reduction"];
  public static readonly string[] AttackTags = ["normal", "charge", "skill", "burst", "bloom", "hyperbloom", "burgeon", "lunarbloom", "lunarbploom", "stellarconduct"];

  // World layout. Links are drawn from these fixed offsets, so nodes keep a
  // stable size while their content changes.
  public const double NodeW = 214, HeaderH = 26, RowH = 22, PadY = 6, BorderW = 2;
  public static double NodeWidth(BlueprintNode n) => n.Width>0&&double.IsFinite(n.Width)?Math.Clamp(n.Width,160,680):(n.Type is "formulaGroup" or "skillGroup"||n.Rule?.Op=="call")?264:n.Type=="skillRange"?268:EnemyGraph.Parts.ContainsKey(n.Type)?248:NodeW;
  public static int Rows(BlueprintNode n) {
    var (i, o) = SocketInterfaces.VisiblePorts(n);
    return Math.Max(i.Length, o.Length)+(n.Rule!=null&&!n.Collapsed?1:0);
  }
  public static double NodeHeight(BlueprintNode n) => BorderW * 2 + HeaderH + (n.Collapsed?Math.Max(0,(Rows(n)+1)*11-HeaderH):PadY * 2 + Rows(n) * RowH);
  public static double AnchorY(BlueprintNode n, int row) => n.Y + BorderW + HeaderH + PadY + row * RowH + RowH / 2;
  public static double AnchorX(BlueprintNode n, bool input) => input ? n.X + BorderW : n.X + BorderW + NodeWidth(n);

  public static string Title(string type) => type switch {
    "menuValue"=>"菜单值","menuSelect"=>"按菜单选择","input" => "输入", "constant" => "常量", "add" => "加法", "multiply" => "乘法", "output" => "输出",
    "event" => "事件", "condition" => "条件", "addStack" => "加层", "resetStacks" => "清层",
    "buff" => "旧效果", "timer" => "定时", "stackGroup" => "叠层组", "refine" => "精炼", "stackCount" => "层数",
    "skillVar" => "技能变量", "skillEntry" => "技能入口", "skillPeriod" => "周期", "skillIf" => "条件",
    "skillBranch" => "分支", "skillAdd" => "变量增加", "skillSet" => "变量赋值", "skillState" => "切换状态",
    "skillHit" => "造成伤害", "skillCap" => "补满功率", "skillRelease" => "结束施放", "varGet" => "读取变量",
    "talent" => "天赋倍率", "consPick" => "按命座取值", "activePick" => "按在场取值", "skillGroup" => "节点组", "skillTimeline" => "时间轴控制",
    "frame"=>"当前战斗帧","pending"=>"任务等待中","cancelTask"=>"取消任务",
    "pieces"=>"读取套装件数","equipBranch"=>"装备分支","statMod"=>"创建属性加成",
    "mount"=>"挂载修正","unmount"=>"移除修正","mounted"=>"修正已挂载",
    SocketInterfaces.Inputs=>"组输入",SocketInterfaces.Outputs=>"组输出","formulaGroup"=>"公式组", _ when StrikeNodes.ChannelType(type,out var channel)=>(ClockNodes.Output(type)?"组输出 · ":"组输入 · ")+PortLabel(channel),_ => EnemyGraph.Parts.GetValueOrDefault(type)?.Title??StrikeNodes.Titles.GetValueOrDefault(type)??SharedNodes.Titles.GetValueOrDefault(type)??ObjectNodes.Titles.GetValueOrDefault(type)??ClockNodes.Titles.GetValueOrDefault(type)??ActorOps.Titles.GetValueOrDefault(type)??SkillFlow.Titles.GetValueOrDefault(type)??SkillImpact.Titles.GetValueOrDefault(type)??BuffClosure.Titles.GetValueOrDefault(type)??FormulaOps.All.GetValueOrDefault(type)?.Name??"节点"
  };
  public static string UnitLabel(string unit) => unit switch {
    "amount"=>"基础量","factor"=>"倍率","percent" => "百分比", "text" => "文本","integer"=>"整数","boolean"=>"布尔", _ => "数值"
  };
  public static string PortLabel(PortType type) => type switch {
    _ when StrikeNodes.Types.ContainsKey(type)=>StrikeNodes.Types[type], PortType.RuleFactor=>"倍率",PortType.RuleAmount=>"基础量",PortType.RuleAny=>"按连线推断",
    PortType.EnemyPatrol=>"感知与移动",PortType.EnemyActor=>"敌人行动主体",PortType.EnemySchedule=>"选招规则",PortType.EnemyTempo=>"出招时间",
    PortType.EnemyGeometry=>"攻击形状",PortType.EnemyImpact=>"敌方伤害",PortType.EnemyHazard=>"危险区域",PortType.EnemyMove=>"敌人招式",PortType.EnemyFollow=>"招式衔接",PortType.EnemyMemory=>"招式记忆",
    PortType.HitRecord=>"逐目标命中记录",PortType.ViewSpec=>"取景名单",PortType.SceneLink=>"遭遇关系",PortType.SceneSubject=>"单体或集合",PortType.Menu=>"菜单",PortType.ObjectSlot=>"对象槽",PortType.ObjectRef=>"对象引用",PortType.ObjectSet=>"对象集合",PortType.Listener=>"监听引用",PortType.Area=>"空间范围",PortType.Contact=>"命中",PortType.Damage=>"伤害请求",PortType.Aura=>"附着请求",PortType.Follow=>"追击请求",PortType.Counter=>"计数规则",
    PortType.ModDefinition=>"修正定义",PortType.ModBinding=>"修正绑定",PortType.BuffKey=>"Buff Key",PortType.BuffRef=>"实例引用",PortType.BuffEffect=>"效果记录",PortType.TaskRef=>"任务引用",PortType.ModifierRef=>"修正引用",PortType.Boolean=>"布尔",PortType.Integer=>"整数",PortType.Percent=>"百分比",PortType.Exec => "执行", PortType.Text => "文本", PortType.StackRef => "叠层组引用", _ => "数值"
  };
  public static string Accent(string type) => type switch {
    _ when EnemyGraph.Parts.ContainsKey(type)=>EnemyGraph.Accent(type),
    "menuValue" or "menuSelect"=>"#D08BD6","input" => "#6FA8DC", "constant" => "#9AA4B2", "add" => "#77D5AF", "multiply" => "#E5B75D",
    "event" => "#E5B75D", "condition" => "#77D5AF", "addStack" => "#C79BFF", "resetStacks" => "#C79BFF",
    "buff" => "#6FA8DC", "timer" => "#9AA4B2", "stackGroup" => "#C79BFF", "refine" => "#9AA4B2",
    "listen" or "publish" or "startListener" or "stopListener"=>"#E5B75D",
    "sampleFacing" or "readScan" or "gateSet" or "recordHit" or "objects" or "filterSet" or "snapshotSet" or "combineSet" or "sampleObject" or "property" or "summarize" or "forObjects"=>"#59CFB6",
    "skillVar" => "#9AA4B2", "skillEntry" => "#E5B75D", "skillPeriod" => "#E5B75D", "skillIf" => "#77D5AF",
    "skillBranch" => "#77D5AF", "skillAdd" => "#6FA8DC", "skillSet" => "#6FA8DC", "skillState" => "#C79BFF",
    "skillHit" => "#FF936C", "skillCap" => "#C79BFF", "skillRelease" => "#C79BFF", "varGet" => "#9AA4B2",
    "talent" => "#E5B75D", "consPick" => "#77D5AF", "activePick" => "#77D5AF", "skillGroup" => "#C79BFF", "skillTimeline" => "#E5B75D",
    "skillTest" or "skillDecide" or "skillHeld" or "skillActive"=>"#77D5AF",
    "skillPowerRules" or "skillEnd"=>"#C79BFF","skillDelay"=>"#E5B75D","skillWrite"=>"#6FA8DC",
    "skillRealm"=>"#B598F0",_ when StrikeNodes.Reader(type)=>"#72BCDE",_ when StrikeNodes.Titles.ContainsKey(type)=>"#EDAC79",_ when ClockNodes.Titles.ContainsKey(type)=>"#69CDBC",_ when ObjectNodes.Titles.ContainsKey(type)=>"#58CAAC",
    "skillRange"=>"#7AC6A6","skillProbe" or "skillWindow" or "skillCancel"=>"#E7BD85",
    "skillDamage" or "skillSubmit"=>"#F78F72","skillAura"=>"#59D4EC","skillFollow"=>"#E398C2",
    "stackCount" => "#9AA4B2", _ => "#C79BFF"
  };

  public static bool HasExecIn(string type) =>
    Ports(new BlueprintNode { Type = type }).In.Any(p => p.Id == "in" && p.Type == PortType.Exec);

  public static (PortDef[] In, PortDef[] Out) Ports(BlueprintNode n) {
    var (ins,outs)=CorePorts(n);
    if(n.Rule!=null)return (ins,outs);
    return ParameterFields.Ports(n,ins,outs);
  }
  static (PortDef[] In, PortDef[] Out) CorePorts(BlueprintNode n) {
    if(n.Rule!=null)return(n.Rule.In,n.Rule.Out);
    if(EnemyGraph.Parts.ContainsKey(n.Type))return EnemyGraph.Ports(n.Type);
    if(MenuCatalog.IsNode(n.Type))return MenuCatalog.Ports(n);
    if(n.Type=="skillParam"&&n.MenuId!=null)
      return ([],[new("menu",MenuCatalog.Find(n.MenuId)?.Name??"选项",PortType.Menu,false,n.MenuId),new("value","序号",PortType.Number)]);
    if(StrikeNodes.Handles(n))return StrikeNodes.Ports(n);
    if(StrikeNodes.ChannelType(n.Type,out var channel))
      return ClockNodes.Output(n.Type)?([new("value",PortLabel(channel),channel,true)],[]):([],[new("value",PortLabel(channel),channel)]);
    if(SharedNodes.Titles.ContainsKey(n.Type))return SharedNodes.Ports(n);
    if(ClockNodes.Titles.ContainsKey(n.Type))return ClockNodes.Ports(n);
    if(ObjectNodes.Titles.ContainsKey(n.Type))return ObjectNodes.Ports(n.Type);
    if(ActorOps.Titles.ContainsKey(n.Type))return ActorOps.Ports(n.Type);
    if(SkillFlow.Titles.ContainsKey(n.Type))return SkillFlow.Ports(n.Type);
    if(SkillImpact.Titles.ContainsKey(n.Type))return SkillImpact.Ports(n.Type);
    if(BuffClosure.Titles.ContainsKey(n.Type))return BuffClosure.Ports(n);
    if(FormulaOps.All.TryGetValue(n.Type,out var op))return(op.Inputs,[new("value",PortLabel(op.Result),op.Result)]);
    if(n.Type=="formulaGroup")return(FormulaOps.Parameters(n).Select(p=>new PortDef("arg."+p.Id,p.Name,FormulaOps.Unit(p.Unit))).ToArray(),FormulaOps.Results(n.Formula).Select(x=>new PortDef(x.key,x.node.Name,FormulaOps.Unit(x.node.Unit))).ToArray());
    var valueType=FormulaOps.Unit(n.Unit);
    var value = new PortDef("value", "值", valueType);
    var exec = new PortDef("in", "执行", PortType.Exec);
    var then = new PortDef("then", "继续", PortType.Exec);
    var target = new PortDef(StackBindings.Input, "叠层组", PortType.StackRef, true);
    return n.Type switch {
      "constant" => ([], [value]),
      "add" => ([new("a", "A", PortType.Number, true), new("b", "B", PortType.Number, true)],
                [new("sum", "和", PortType.Number)]),
      "multiply" => ([new("a", "A", PortType.Number, true), new("b", "B", PortType.Number, true)],
                     [new("product", "积", PortType.Number)]),
      "output" => ([new("run", "执行", PortType.Exec), new("value", PortLabel(valueType), valueType, true)],
                   [new("next", "继续", PortType.Exec)]),
      "event" => ([], [then]),
      "pieces"=>([],[new("value","件数",PortType.Number)]),
      "statMod"=>([new("value","数值",PortType.Number,true)],[new("ref","修正引用",PortType.ModifierRef)]),
      "mount" or "unmount"=>([exec,new("target","修正引用",PortType.ModifierRef,true)],[then]),
      "mounted"=>([new("target","修正引用",PortType.ModifierRef,true)],[new("value","已挂载",PortType.Boolean)]),
      "equipBranch"=>([exec,new("test","条件",PortType.Boolean,true)],[new("then","是",PortType.Exec),new("else","否",PortType.Exec)]),
      "condition" when StackBindings.Uses(n) => ([exec,target],[then]),
      "condition" => ([exec],[then]),
      "timer" => ([exec],[new("then","到时执行",PortType.Exec),new("task","任务引用",PortType.TaskRef)]),
      "cancelTask" => ([exec,new("target","任务引用",PortType.TaskRef,true)],[then]),
      "pending" => ([new("target","任务引用",PortType.TaskRef,true)],[new("value","等待中",PortType.Boolean)]),
      "frame" => ([],[new("value","帧",PortType.Integer)]),
      "addStack" or "resetStacks" => ([exec,target], [then]),
      "buff" => ([exec, new("value", "数值", PortType.Number)], [then]),
      "stackGroup" => ([], [new("count", "层数", PortType.Number), new("added", "叠层时", PortType.Exec),new(StackBindings.Output,"组引用",PortType.StackRef)]),
      "refine" => ([], [new("value", "值", PortType.Number)]),
      "stackCount" => ([target], [new("value", "层数", PortType.Number)]),
      "skillVar" => ([], []),
      "skillEntry" => ([], [then]),
      "skillPeriod" or "skillIf" => ([exec], [then]),
      "skillBranch" => ([exec], [then, new("else", "否则", PortType.Exec)]),
      "skillAdd" or "skillHit" => ([exec, new("value", "数值", PortType.Number)], [then]),
      "skillSet" or "skillState" or "skillCap" or "skillRelease" => ([exec], [then]),
      "varGet" => ([], [new("value", "值", PortType.Number)]),
      "talent" => ([new("level", "天赋等级", PortType.Number)], [new("value", "倍率", PortType.Number)]),
      "consPick" => ([new("then", "命座达标", PortType.Number, true), new("else", "否则", PortType.Number, true)], [new("value", "值", PortType.Number)]),
      "activePick" => ([new("then", "在场", PortType.Number, true), new("off", "后台", PortType.Number, true)], [new("value", "值", PortType.Number)]),
      "skillGroup" => ([exec,..ClockNodes.Channels(n,false),..n.Arguments.Select(p=>new PortDef("arg."+p.Id,p.Name,FormulaOps.Unit(p.Unit)))],
        [then,..ClockNodes.Channels(n,true),..n.Returns.Select(p=>new PortDef("out."+p.Id,p.Name,FormulaOps.Unit(p.Unit)))]),
      "skillTimeline" => ([exec], [then]),
      _ => ([], [value])
    };
  }
  public static (Dictionary<string, PortDef> In, Dictionary<string, PortDef> Out) PortMap(BlueprintNode n) {
    var (i, o) = Ports(n);
    return (i.GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First()),
            o.GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First()));
  }
  // Exec links are those touching an exec port. A mixed link is a type error,
  // but for drawing and cycle checks it still counts as exec when either end is.
  public static bool IsExec(BlueprintDoc doc, BlueprintLink l) {
    foreach (var (end, input) in new[] { (l.From, false), (l.To, true) }) {
      if(end?.Node==null||end.Port==null)continue;
      var node = doc.Nodes.FirstOrDefault(n => n?.Id == end.Node);
      if (node == null) continue;
      var (i, o) = PortMap(node);
      var def = input ? i.GetValueOrDefault(end.Port) : o.GetValueOrDefault(end.Port);
      if (def?.Type == PortType.Exec) return true;
    }
    return false;
  }

  // 同一进程中不重复，跨进程使用独立随机起点。低位放在前面，便于显示截短的编号。
  static long idSequence=BitConverter.ToInt64(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8));
  static string NextId() => System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(
    System.Threading.Interlocked.Increment(ref idSequence)).ToString("x16",System.Globalization.CultureInfo.InvariantCulture);
  public static string NewObjectId() => "bp_" + NextId();
  public static string NewNodeId() => "n_" + NextId();
  public static string NewLinkId() => "l_" + NextId();

  public static string Fmt(double v) {
    if (double.IsNaN(v) || double.IsInfinity(v)) return "—";
    if (v == 0) return "0";
    double a = Math.Abs(v);
    if (a >= 1e9 || a < 1e-4) return v.ToString("0.###E+0", CultureInfo.InvariantCulture);
    return v.ToString("0.####", CultureInfo.InvariantCulture);
  }

  static readonly JsonSerializerOptions Options = new() {
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
  };
  public static string Serialize(BlueprintDoc doc, bool pretty = false) {
    var copy = doc;
    return JsonSerializer.Serialize(copy, new JsonSerializerOptions(Options) { WriteIndented = pretty });
  }

  internal static BlueprintDoc CopyGraph(BlueprintDoc doc)=>JsonSerializer.Deserialize<BlueprintDoc>(Serialize(doc),Options);
  public static BlueprintDoc Parse(string json) {
    BlueprintDoc doc;
    try { doc = JsonSerializer.Deserialize<BlueprintDoc>(json, Options); }
    catch (JsonException e) { throw new Exception("蓝图文件不是有效的 JSON：" + e.Message); }
    if (doc == null) throw new Exception("蓝图文件为空。");
    EvidenceBook.Validate(doc.Evidence);
    if (doc.Format != Format) throw new Exception("不是原神排轴的蓝图文件（format 不符）。");
    if (doc.Version < 1 || doc.Version > Version)
      throw new Exception($"蓝图格式版本 {doc.Version} 不受支持，当前版本为 {Version}。");
    if (string.IsNullOrWhiteSpace(doc.Id)) throw new Exception("蓝图缺少对象编号。");
    if (doc.Kind is "character" or "skill") (doc.Ability ??= new CharacterAbility()).Validate();
    doc.Nodes ??= new();
    doc.Links ??= new();
    doc.Groups ??= new(); doc.Tracks ??= new();
    var timeIds=new HashSet<string>();
    var trackIds=new HashSet<string>();
    foreach (var track in doc.Tracks) {
      if (track==null || string.IsNullOrEmpty(track.Id) || !trackIds.Add(track.Id) || track.Events==null)
        throw new Exception("轨道缺少编号、事件列表或编号重复。");
      foreach (var e in track.Events)
        if (e==null || string.IsNullOrEmpty(e.Id) || !timeIds.Add(e.Id) || e.Frame is <0 or >10800 ||
            e.Duration is <0 or >10800 || e.Count<0 || e.Interval<0)
          throw new Exception("时间轴事件缺少编号、编号重复或帧数无效。");
    }
    foreach(var group in doc.Groups)
      if(group==null||string.IsNullOrEmpty(group.Id)||group.Nodes==null||group.Links==null||group.Nodes.Any(n=>n==null))
        throw new Exception("节点组缺少编号或节点数据。");
    foreach(var card in doc.Nodes.Concat(doc.Groups.SelectMany(g=>g.Nodes))){
      if(card?.Type is "createBuff" or "bindMod")ParameterFields.PreserveInputNames(card);
      if(card==null||card.AttackVersion==0)continue;
      if(!StrikeNodes.Current(card))throw new Exception("无法读取发射攻击版本 "+card.AttackVersion+"，请使用支持该版本的程序。");
      if(card.StrikePorts is {} opts&&(card.Type!="skillLaunch"||opts.Distinct().Count()!=opts.Count||opts.Any(k=>!StrikeNodes.Options.Any(x=>x.Id==k))))
        throw new Exception("攻击设置重复或包含未知端口 · "+card.Id);
    }
    var ids = new HashSet<string>();
    foreach (var n in doc.Nodes) {
      if (n == null || string.IsNullOrWhiteSpace(n.Id)) throw new Exception("节点缺少编号。");
      if (!ids.Add(n.Id)) throw new Exception("节点编号重复：" + n.Id);
      if (!(doc.Version==1?LegacyTypes:Types).Contains(n.Type)&&!(doc.Kind=="enemy"&&doc.Version==Version&&EnemyGraph.Parts.ContainsKey(n.Type))) throw new Exception($"节点「{n.Name}」的类型「{n.Type}」不受支持。");
    }
    var links = new HashSet<string>();
    foreach (var l in doc.Links) {
      if (l?.From?.Node==null || l.To?.Node==null || l.From.Port==null || l.To.Port==null) throw new Exception("连线缺少端点。");
      if (string.IsNullOrWhiteSpace(l.Id)) l.Id = NewLinkId();
      if (!links.Add(l.Id)) throw new Exception("连线编号重复：" + l.Id);
    }
    GroupInterface.Sync(doc);
    return doc;
  }

  public static BlueprintDoc Example() => new() {
    Id = NewObjectId(), Name = "示例 · 攻击力 × 倍率 + 固定值", Kind = "formula",
    Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
    Nodes = {
      new(){Id="n_atk",Type="input",Name="攻击力",Unit="number",Value=2000,X=60,Y=80},
      new(){Id="n_ratio",Type="input",Name="伤害倍率",Unit="percent",Value=150,X=60,Y=232},
      new(){Id="n_mul",Type="multiply",Name="攻击力 × 倍率",X=420,Y=120},
      new(){Id="n_fixed",Type="constant",Name="固定值",Unit="number",Value=500,X=420,Y=320},
      new(){Id="n_add",Type="add",Name="加上固定值",X=720,Y=180},
      new(){Id="n_out",Type="output",Name="最终伤害",X=1000,Y=196}
    },
    Links = {
      new(){Id="l_atk",From=new("n_atk","value"),To=new("n_mul","a")},
      new(){Id="l_ratio",From=new("n_ratio","value"),To=new("n_mul","b")},
      new(){Id="l_mul",From=new("n_mul","product"),To=new("n_add","a")},
      new(){Id="l_fixed",From=new("n_fixed","value"),To=new("n_add","b")},
      new(){Id="l_out",From=new("n_add","sum"),To=new("n_out","value")}
    }
  };

  internal static BlueprintDoc FormulaExample()=>new(){
    Id=NewObjectId(),Kind="formula",Name="公式组 · 连线覆盖",
    Nodes={
      new(){Id="ratio",Type="constant",Name="倍率覆盖",Unit="percent",Value=150,X=40,Y=160},
      new(){Id="sample",Type="formulaGroup",Name="伤害公式",Formula=Example(),Overrides={["n_ratio"]=125},X=365,Y=130},
      new(){Id="n_out",Type="output",Name="计算结果",X=680,Y=130}
    },
    Links={
      new(){Id="override",From=new("ratio","value"),To=new("sample","arg.n_ratio")},
      new(){Id="value",From=new("sample","value"),To=new("n_out","value")}
    }
  };

  static double? Literal(BlueprintNode n) => n.Unit switch {
    "percent" => n.Value / 100,
    "text" => null,
    _ => n.Value
  };

  // Static checks never evaluate. They point at the node and port that need
  // attention so the editor can locate a bad link instead of only refusing it.
  public static List<Issue> Check(BlueprintDoc doc) => doc.Kind=="enemy"?EnemyGraph.Compile(doc).Issues:new GraphAnalysis(doc).Issues;
  internal static List<Issue> CheckRaw(BlueprintDoc doc,List<BlueprintGroup> definitions=null) {
    doc=NodeMute.Effective(doc);
    var issues=CheckLocal(doc);
    ObjectConnections.Check(doc,issues,definitions);
    return issues;
  }
  internal static List<Issue> CheckLocal(BlueprintDoc doc) {
    var issues = new List<Issue>();
    doc.Nodes ??= new();
    doc.Links ??= new();
    doc.Groups ??= new();
    doc.Tracks ??= new();
    if (doc.Kind == "skill") {
      foreach (var key in doc.Nodes.Where(n => n?.Type == "skillVar").GroupBy(n => n.Key).Where(g => g.Count() > 1))
        issues.Add(new Issue("skill.var", IssueLevel.Error, "变量编号重复 " + key.Key, key.First().Id));
      foreach (var links in doc.Links.Where(l => l?.To?.Port == "in" && l.From != null).GroupBy(l => (l.From.Node, l.From.Port)))
        if (links.Count()>1) issues.Add(new Issue("skill.exec",IssueLevel.Error,"一个执行输出只能接一条链，请使用分支或独立入口。",links.Key.Node,links.Key.Port));
    }
    var groupIds = doc.Groups.Where(g => g != null && !string.IsNullOrWhiteSpace(g.Id)).Select(g => g.Id).ToHashSet();
    foreach (var g in doc.Groups)
      if (g != null && !string.IsNullOrWhiteSpace(g.Id) && doc.Groups.Count(x => x?.Id == g.Id) > 1)
        issues.Add(new Issue("group.duplicate", IssueLevel.Error, "节点组编号重复：" + g.Id));
    foreach (var track in doc.Tracks)
      foreach (var ev in track.Events)
        if (!string.IsNullOrWhiteSpace(ev.Group) && !groupIds.Contains(ev.Group))
          issues.Add(new Issue("timeline.group", IssueLevel.Error,
            $"轨道「{track.Name}」第 {ev.Frame} 帧事件「{ev.Name}」引用了不存在的节点组。", ev.Id, null));
    var nodes = new Dictionary<string, BlueprintNode>();
    foreach (var n in doc.Nodes) {
      if (n == null || string.IsNullOrWhiteSpace(n.Id)) {
        issues.Add(new Issue("node.id", IssueLevel.Error, "节点缺少编号，无法保存连线。"));
        continue;
      }
      if (!nodes.TryAdd(n.Id, n)) {
        issues.Add(new Issue("node.duplicate", IssueLevel.Error, "节点编号重复：" + n.Id, n.Id));
        continue;
      }
      if(MenuCatalog.IsNode(n.Type))MenuCatalog.Check(n,issues);
      if(n.MenuId!=null&&(n.Type is "input" or "constant" or "skillParam"?!MenuCatalog.Valid(n.MenuId,n.Value):MenuCatalog.Find(n.MenuId)==null))
        issues.Add(new("menu.interface",IssueLevel.Error,"菜单接口类型或默认值失效，请重新选择。",n.Id,"value"));
      if (!Types.Contains(n.Type)&&!(doc.Kind=="enemy"&&EnemyGraph.Parts.ContainsKey(n.Type)))
        issues.Add(new Issue("node.type", IssueLevel.Error, $"不支持的节点类型「{n.Type}」。", n.Id));
      if (n.Type is not ("input" or "constant") && !Units.Contains(n.Unit))
        issues.Add(new Issue("node.unit", IssueLevel.Warning, $"未知单位「{n.Unit}」，按数值处理。", n.Id));
    }

    var refs = new StackBindings(doc);
    var incoming = new Dictionary<string, int>();
    // Invalid wires are already diagnosed below. Report unconnected
    // required ports only when the document truly has no wire to the port.
    var connectedInputs = new HashSet<(string,string)>();
    var outputs = new HashSet<(string,string)>();
    foreach (var l in doc.Links) {
      if (l?.From?.Node == null || l.To?.Node == null || l.From.Port==null || l.To.Port==null) {
        issues.Add(new Issue("link.empty", IssueLevel.Error, "连线缺少端点。"));
        continue;
      }
      connectedInputs.Add((l.To.Node,l.To.Port));
      if (!nodes.TryGetValue(l.From.Node, out var from)) {
        issues.Add(new Issue("link.dangling", IssueLevel.Error,
          "连线引用了不存在的节点：" + (l.From.Node ?? "空"), l.From.Node, l.From.Port, l.Id));
        continue;
      }
      if (!nodes.TryGetValue(l.To.Node, out var to)) {
        issues.Add(new Issue("link.dangling", IssueLevel.Error,
          "连线引用了不存在的节点：" + (l.To.Node ?? "空"), l.To.Node, l.To.Port, l.Id));
        continue;
      }
      var (fi, fo) = PortMap(from);
      var (ti, toPorts) = PortMap(to);
      if (fi.ContainsKey(l.From.Port) && !fo.ContainsKey(l.From.Port)) {
        issues.Add(new Issue("link.direction", IssueLevel.Error,
          $"连线方向错误：「{from.Name}」的「{Label(fi, l.From.Port)}」是输入端口。", from.Id, l.From.Port, l.Id));
        continue;
      }
      if (toPorts.ContainsKey(l.To.Port) && !ti.ContainsKey(l.To.Port)) {
        issues.Add(new Issue("link.direction", IssueLevel.Error,
          $"连线方向错误：「{to.Name}」的「{Label(toPorts, l.To.Port)}」是输出端口。", to.Id, l.To.Port, l.Id));
        continue;
      }
      if (!fo.TryGetValue(l.From.Port, out var fromPort)) {
        issues.Add(new Issue("link.dangling", IssueLevel.Error,
          $"「{from.Name}」没有输出端口「{l.From.Port}」。", from.Id, l.From.Port, l.Id));
        continue;
      }
      if (!ti.TryGetValue(l.To.Port, out var into)) {
        issues.Add(new Issue("link.dangling", IssueLevel.Error,
          $"「{to.Name}」没有输入端口「{l.To.Port}」。", to.Id, l.To.Port, l.Id));
        continue;
      }
      if (from.Id == to.Id) {
        issues.Add(new Issue("link.self", IssueLevel.Error, "节点不能连接到自己。", to.Id, into.Id, l.Id));
        continue;
      }
      if ((fromPort.Type == PortType.Exec) != (into.Type == PortType.Exec)) {
        issues.Add(new Issue("link.type", IssueLevel.Error,
          $"「{from.Name} · {fromPort.Label}」与「{to.Name} · {into.Label}」不能混接执行线和数据线（{PortLabel(fromPort.Type)} → {PortLabel(into.Type)}）。", to.Id, into.Id, l.Id));
        continue;
      }
      if(MenuCatalog.Mismatch(fromPort,into)){
        issues.Add(new Issue("menu.type",IssueLevel.Error,MenuCatalog.Conflict(fromPort,into),to.Id,into.Id,l.Id));continue;
      }
      if (!FormulaOps.Compatible(fromPort.Type,into.Type)) {
        issues.Add(new Issue("link.type", IssueLevel.Error,
          $"「{from.Name} · {fromPort.Label}」与「{to.Name} · {into.Label}」的端口类型不匹配（{PortLabel(fromPort.Type)} → {PortLabel(into.Type)}）。", to.Id, into.Id, l.Id));
        continue;
      }
      if(fromPort.Type==PortType.Exec && (doc.Kind!="skill" || StrikeNodes.Handles(from) || ClockNodes.Titles.ContainsKey(from.Type) || from.Type=="skillGroup" || ObjectNodes.Titles.ContainsKey(from.Type) || SkillFlow.Titles.ContainsKey(from.Type) || SharedNodes.Titles.ContainsKey(from.Type)) && !outputs.Add((from.Id,fromPort.Id)))
        issues.Add(new Issue("exec.duplicate",IssueLevel.Error,"同一执行出口只能接一条执行线。",from.Id,fromPort.Id,l.Id));
      if (into.Type != PortType.Exec) {
        string key = to.Id + "\u0001" + into.Id;
        int count = incoming.GetValueOrDefault(key) + 1;
        incoming[key] = count;
        if (count > 1)
          issues.Add(new Issue("link.duplicate", IssueLevel.Error,
            $"输入端口「{into.Label}」有 {count} 条连线，只允许一条。", to.Id, into.Id, l.Id));
      }
    }

    foreach (var n in doc.Nodes) {
      if (n == null || !nodes.ContainsKey(n.Id)) continue;
      var (i, _) = Ports(n);
      foreach (var port in i.Where(p => p.Required && p.Type!=PortType.StackRef)) {
        if (!connectedInputs.Contains((n.Id,port.Id)))
          issues.Add(new Issue("input.missing", IssueLevel.Error,
            $"「{n.Name}」的必填输入「{port.Label}」没有连线。", n.Id, port.Id));
      }
      if(refs.Missing.TryGetValue(n.Id,out var missing)){
        bool empty=missing.Length==0;
        issues.Add(new Issue(empty?"stack.required":"stack.unknown",IssueLevel.Error,
          empty?"请绑定叠层组。":"失效引用 "+missing,n.Id,StackBindings.Input));
      }
      if(SharedNodes.Titles.ContainsKey(n.Type))SharedNodes.Validate(doc,n,issues);
      if(BuffClosure.Titles.ContainsKey(n.Type))BuffClosure.Validate(doc,n,issues);
      CheckEquipment(doc, n, nodes, issues);
    }

    FindCycles(doc, false, issues);
    FindCycles(doc, true, issues);
    return issues;
  }
  // Stage 02 fields are checked here so a bad event, stack reference or buff
  // statistic is reported on the node instead of reaching the compiler.
  static void CheckEquipment(BlueprintDoc doc, BlueprintNode n, Dictionary<string, BlueprintNode> nodes, List<Issue> issues) {
    void Fail(string code, string message, string port = null) =>
      issues.Add(new Issue(code, IssueLevel.Error, message, n.Id, port));
    switch (n.Type) {
      case "skillGroup":
        GroupInterface.Overrides(n.Arguments,n.Overrides,n.Id,issues);
        break;
      case "formulaGroup":
        var problem=FormulaOps.Problem(n.Formula);
        if(problem!=null)Fail("formula.invalid",problem);
        else foreach(var p in FormulaOps.Parameters(n))
          if(n.Overrides==null||!FormulaOps.Valid(p.Unit,n.Overrides.GetValueOrDefault(p.Id,p.Value)))
            Fail("formula.override","公式组参数不符合端口类型。","arg."+p.Id);
        break;
      case "input" or "constant":
        if(!Units.Contains(n.Unit))
          Fail("literal.unit",$"未知单位「{n.Unit}」，请为{(n.Type=="input"?"输入":"常量")}选择有效单位。","value");
        else if(!FormulaOps.Valid(n.Unit,n.Value))
          Fail("literal.unit",n.Unit switch {
            "integer"=>"整数不能带小数。", "boolean"=>"布尔值只能是 0 或 1。", _=>"请输入有限数值。"
          },"value");
        break;
      case "stackGroup":
        if (string.IsNullOrWhiteSpace(n.Key)) Fail("stack.id", "叠层组缺少编号，效果无法引用。", "count");
        else if (doc.Nodes.Count(x => x.Type == "stackGroup" && x.Key == n.Key) > 1)
          Fail("stack.duplicate", $"叠层组编号「{n.Key}」重复。", "count");
        if(n.Duration is <0 or >36000||n.ICD is <0 or >36000)Fail("stack.time","叠层持续和间隔必须在 0 到 36000 帧之间。");
        if (n.Max < 1 || n.Max > 64) Fail("stack.max", "叠层上限需在 1 到 64 之间。", "count");
        break;
      case "event":
        if(n.Event=="reaction"&&n.FilterReactions&&(n.Allowed==null||n.Allowed.Any(x=>x==null||!StackOptions.Reactions.ContainsKey(x))))
          Fail("event.tags","存在无法识别的反应种类。");
        if (!Events.Contains(n.Event)) Fail("event.name", $"不支持的事件「{n.Event}」。");
        if (n.Who is not ("self" or "active" or "any" or "sourceActive" or "sourceBack" or "background")) Fail("event.who", $"不支持的角色范围「{n.Who}」。");
        break;
      case "condition":
        if (!Checks.Contains(n.Check)) Fail("condition.check", $"不支持的条件「{n.Check}」。");
        if (n.Check is "status" or "gameStatus" && string.IsNullOrWhiteSpace(n.Status))
          Fail("condition.status", "状态条件需要填写状态键。");
        break;
      case "statMod":
        if(!Stats.Contains(n.Stat))Fail("statMod.stat","不支持的属性 "+n.Stat);
        break;
      case "buff" or "buffEffect":
        if (!BuffKinds.Contains(n.BuffKind)) Fail("buff.kind", $"不支持的效果类型「{n.BuffKind}」。");
        if (n.BuffKind is "stat" or "attack" && !Stats.Contains(n.Stat))
          Fail("buff.stat", $"不支持的属性「{n.Stat}」。");
        if (n.SetCount is < 0 or > 5) Fail("buff.set", "套装件数需在 0 到 5 之间。");
        if(n.BuffKind is "attack" or "react")foreach (var tag in n.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
          if (!AttackTags.Contains(tag)) Fail("buff.tag", $"不支持的类型标签「{tag}」。");
        break;
      case "timer":
        if (n.Delay is < 0 or > 36000) Fail("timer.delay", "定时帧数需在 0 到 36000 之间。");
        break;
      case "refine":
        if (n.Num is < 0 or > 10) Fail("refine.plus", "精炼加成需在 0 到 10 之间。");
        break;
    }
  }
  static string Label(Dictionary<string, PortDef> ports, string id) =>
    ports.TryGetValue(id, out var p) ? p.Label : id;

  // A cycle without a terminating node cannot run. Stage 01 has no branch or
  // wait node, so every data and exec cycle is an error.
  static void FindCycles(BlueprintDoc doc, bool exec, List<Issue> issues) {
    var nodes = doc.Nodes.Where(n => n != null && !string.IsNullOrEmpty(n.Id))
      .GroupBy(n => n.Id).ToDictionary(g => g.Key, g => g.First());
    var edges = nodes.Keys.ToDictionary(k => k, _ => new List<string>());
    var ports=nodes.ToDictionary(pair=>pair.Key,pair=>PortMap(pair.Value));
    foreach (var l in doc.Links) {
      if (l?.From?.Node==null||l.To?.Node==null||l.From.Port==null||l.To.Port==null) continue;
      if (l.From.Node == l.To.Node) continue; // Already diagnosed at the input port (link.self).
      bool execution=ports.TryGetValue(l.From.Node,out var src)&&src.Out.GetValueOrDefault(l.From.Port)?.Type==PortType.Exec
        || ports.TryGetValue(l.To.Node,out var dst)&&dst.In.GetValueOrDefault(l.To.Port)?.Type==PortType.Exec;
      if(execution!=exec)continue;
      if(!exec&&(nodes.GetValueOrDefault(l.From.Node)?.Type is "createBuff" or "skillCycle" or "skillHost" or "skillZone" or "skillGate" or "skillSwap"||
        src.Out?.GetValueOrDefault(l.From.Port)?.Type is PortType.ObjectSlot or PortType.HitRecord))continue;
      if (edges.TryGetValue(l.From.Node, out var list) && nodes.ContainsKey(l.To.Node)) list.Add(l.To.Node);
    }
    var state = new Dictionary<string, int>();
    var stack = new List<string>();
    var reported = new HashSet<string>();
    void Visit(string u) {
      state[u] = 1; stack.Add(u);
      foreach (var v in edges[u]) {
        int s = state.GetValueOrDefault(v);
        if (s == 0) Visit(v);
        else if (s == 1) {
          int at = stack.IndexOf(v);
          var path = stack.Skip(at).Select(id => nodes[id].Name).Append(nodes[v].Name);
          string kind = exec ? "执行连接" : "数据连接";
          for (int i = at; i < stack.Count; i++) {
            if (!reported.Add(stack[i])) continue;
            issues.Add(new Issue(exec ? "cycle.exec" : "cycle.data", IssueLevel.Error,
              $"{kind}形成循环，没有终止条件：{string.Join(" → ", path)}", stack[i]));
          }
        }
      }
      stack.RemoveAt(stack.Count - 1); state[u] = 2;
    }
    foreach (var n in nodes.Keys.OrderBy(k => k)) if (state.GetValueOrDefault(n) == 0) Visit(n);
  }

  // Shared by the editor preview and the future IR compiler: same inputs must
  // produce the same numbers in both places.
  public static BlueprintResult Evaluate(BlueprintDoc doc,List<Issue> analyzed=null) {
    var issues = analyzed??Check(doc);
    doc=ParameterGraph.Resolve(NodeMute.Effective(doc),[]);
    var result = new BlueprintResult { Issues = issues, Ok = issues.All(i => i.Level != IssueLevel.Error) };
    if(!doc.Nodes.Any(n=>n?.Type=="output"))return result;
    var nodes = doc.Nodes.Where(n => n != null && !string.IsNullOrEmpty(n.Id))
      .GroupBy(n => n.Id).ToDictionary(g => g.Key, g => g.First());
    var incoming = doc.Links.Where(l => l?.From?.Node != null && l.To?.Node != null && l.To.Port!="in"&&l.To.Port!="run")
      .GroupBy(l => l.To.Node + "\u0001" + l.To.Port)
      .ToDictionary(g => g.Key, g => g.First());
    var memo = new Dictionary<(string,string), double?>();
    var active = new HashSet<string>();
    double? Eval(string id,string socket) {
      if(id==null)return null;
      if (memo.TryGetValue((id,socket), out var cached)) return cached;
      if (!nodes.TryGetValue(id, out var n)) return null;
      if (!active.Add(id)) return null;
      double? r = null;
      try {
        r = n.Type switch {
          "menuValue"=>MenuCatalog.Selected(n),
          "menuSelect"=>MenuCatalog.Calculate(n,p=>In(n,p),p=>incoming.ContainsKey(n.Id+"\u0001"+p)),
          "input" or "constant" => Literal(n),
          "formulaGroup" when result.Ok => FormulaOps.Expand<double?>(n,(p,value)=>
            p.Type=="input"&&p.Exposed&&incoming.ContainsKey(n.Id+"\u0001arg."+p.Id)
              ?In(n,"arg."+p.Id):p.Unit=="percent"?value/100:value,FormulaOps.Calculate,socket,MenuCatalog.Calculate),
          _ when n.Type is "add" or "multiply" || FormulaOps.All.ContainsKey(n.Type) => FormulaOps.Calculate(n.Type,p=>In(n,p)),
          _ => null
        };
      } finally { active.Remove(id); }
      memo[(id,socket)] = r; return r;
    }
    double? In(BlueprintNode n, string port) =>
      incoming.TryGetValue(n.Id + "\u0001" + port, out var l) ? Eval(l.From.Node,l.From.Port) : null;
    foreach (var n in doc.Nodes) {
      if (n == null || n.Type != "output") continue;
      var v = In(n, "value");
      if (v == null) continue;
      result.Outputs.Add((n.Id, n.Name, v.Value));
      result.Lookup.Add(n.Id, v.Value);
    }
    return result;
  }
}

// Undo, autosave and file recovery live in one place so every pane over the
// same document sees the same state.
sealed class BlueprintSession {
  public BlueprintDoc Doc { get; private set; }
  public string Folder { get; }
  public string File { get; private set; }
  public bool Embedded { get; init; }
  public bool Fragment { get; init; }
  public TimelineEvent[] FragmentClips { get; init; } = [];
  public string[] FragmentVariables { get; init; } = [];
  public Dictionary<string, (int Frame, double Scale, double Scroll, string Track, string Event)> TimelineViews { get; } = new();
  public long Revision { get; private set; }
  public bool Dirty { get; private set; }
  public List<Issue> Issues { get; private set; } = new();
  public BlueprintResult Result { get; private set; }
  public event Action<bool> Changed;

  readonly Stack<string> undo = new(), redo = new();
  string pending;

  internal RuleCanvas Rules {get;}
  internal BlueprintSession(RuleCanvas view){
    Rules=view;Embedded=true;Folder="";Doc=new(){Kind="rules"};Result=new();
  }
  internal void Project(BlueprintDoc graph){
    Doc=graph;Revision++;
  }
  public BlueprintSession(string folder, BlueprintDoc doc = null, string file = null) {
    Folder = folder;
    Directory.CreateDirectory(folder);
    Doc = doc ?? Blueprint.Example();
    StackBindings.ImportLegacy(Doc);
    File = file ?? Path.Combine(folder, Doc.Id + Blueprint.Ext);
    Refresh();
  }

  // Opens the most recently saved blueprint; falls back to the sample so the
  // editor is never empty on a fresh machine.
  public static BlueprintSession Open(string folder, out string notice) {
    Directory.CreateDirectory(folder);
    BlueprintDoc best = null; string file = null;
    var when = DateTime.MinValue; int broken = 0;
    foreach (var path in Directory.EnumerateFiles(folder, "*" + Blueprint.Ext)) {
      try {
        var doc = Blueprint.Parse(System.IO.File.ReadAllText(path));
        var stamp = DateTime.TryParse(doc.Updated, out var t) ? t : System.IO.File.GetLastWriteTime(path);
        if (stamp > when) { when = stamp; best = doc; file = path; }
      } catch { broken++; }
    }
    if (best != null) {
      notice = broken > 0 ? $"有 {broken} 个蓝图文件无法读取，已忽略。" : "";
      return new BlueprintSession(folder, best, file);
    }
    var session = new BlueprintSession(folder, Blueprint.Example());
    session.Doc.Name = "示例 · 攻击力 × 倍率 + 固定值";
    session.Save();
    notice = broken > 0 ? $"有 {broken} 个蓝图文件无法读取，已载入示例。" : "已载入蓝图示例。";
    return session;
  }

  public bool CanUndo => undo.Count > 0;
  public bool CanRedo => redo.Count > 0;
  internal bool HasPendingEdit=>pending!=null;
  public string Snapshot() => Blueprint.Serialize(Doc);

  // A delayed diagnostic must never replace a newer edit or an undo.
  internal bool AcceptAnalysis(long revision,List<Issue> diagnostics){
    if(revision!=Revision)return false;
    Issues=diagnostics;
    Result=Blueprint.Evaluate(Doc,Issues);
    return true;
  }
  public AnalysisCache Cache {get;}=new();
  public IrResult Compilation {get;private set;}
  public void Refresh() {
    long revision=++Revision;
    Compilation=null;
    if(Fragment)GroupInterface.Sync(Doc);
    var diagnostics = Doc.Kind=="closure"?BuffClosure.CheckBody(Doc):Fragment ? Blueprint.CheckRaw(Doc) :
      Doc.Kind=="enemy" ? (Compilation=EnemyGraph.Compile(Doc)).Issues :
      Doc.Kind=="skill" ? (Compilation=SkillIr.Compile(Doc,Cache)).Issues :
      Doc.Kind is "weapon" or "set" or "modifier" && (Doc.Nodes.Count>0||Doc.Kind=="modifier")
        ? (Compilation=BlueprintIr.Compile(Doc,cache:Cache)).Issues : new GraphAnalysis(Doc,cache:Cache).Issues;
    AcceptAnalysis(revision,diagnostics);
  }

  // Change one thing; the snapshot before it becomes the undo step. Structure
  // edits rebuild the canvas, value edits only repaint.
  public void Edit(Action change, bool structural = true, bool save = true, bool layoutOnly=false) {
    if(Rules!=null){change?.Invoke();Rules.Commit(structural);return;}
    string before = Snapshot();
    change?.Invoke();
    if (before != Snapshot()) {
      undo.Push(before); redo.Clear(); Dirty = true;
      if (save) Save();
    }
    if(layoutOnly)Revision++;else Refresh();
    Changed?.Invoke(structural);
  }
  internal void ApplyDraft(BlueprintDoc graph){
    var copy=Blueprint.Parse(Blueprint.Serialize(graph));copy.Id=Doc.Id;
    Edit(()=>Doc=copy);
  }
  public void Touch() { Refresh(); Changed?.Invoke(false); }
  public void Begin() => pending ??= Snapshot();
  public void End(bool structural = false) {
    if (pending == null) return;
    string before = pending; pending = null;
    if (before == Snapshot()) return;
    undo.Push(before); redo.Clear(); Dirty = true; Save();
    Refresh(); Changed?.Invoke(structural);
  }
  public bool Undo() {
    if(Rules!=null)return Rules.History(true);
    if (undo.Count == 0) return false;
    redo.Push(Snapshot());
    Doc = Blueprint.Parse(undo.Pop()); Dirty = true; Save();
    Refresh(); Changed?.Invoke(true); return true;
  }
  public bool Redo() {
    if(Rules!=null)return Rules.History(false);
    if (redo.Count == 0) return false;
    undo.Push(Snapshot());
    Doc = Blueprint.Parse(redo.Pop()); Dirty = true; Save();
    Refresh(); Changed?.Invoke(true); return true;
  }

  // Atomic write plus a .bak of the last readable version: a broken file on
  // disk can never replace the last blueprint that actually loaded.
  public void Save() {
    if (Fragment || Embedded) return;
    Doc.Updated = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
    var json = Blueprint.Serialize(Doc, true);
    Blueprint.Parse(json);
    if (System.IO.File.Exists(File)) {
      // Freeze the original bytes before the first v2 write. Never rotate the
      // v1 copy away with the usual undo/autosave backup.
      var original=Blueprint.Parse(System.IO.File.ReadAllText(File));
      if(original.Version==1){
        var backup=File+".v1.bak";
        if(System.IO.File.Exists(backup)&&!System.IO.File.ReadAllBytes(backup).SequenceEqual(System.IO.File.ReadAllBytes(File)))
          backup=File+"."+Guid.NewGuid().ToString("N")+".v1.bak";
        if(!System.IO.File.Exists(backup))System.IO.File.Copy(File,backup,false);
      }
      System.IO.File.Copy(File, File + ".bak", true);
    }
    Store.Atomic(File, json);
    Dirty = false;
  }
  public void SaveAs(string path) {
    if (!path.EndsWith(Blueprint.Ext, StringComparison.OrdinalIgnoreCase)) path += Blueprint.Ext;
    string previous=File;
    File = path;
    try{Save();}catch{File=previous;throw;}
  }
  public void Load(string path) {
    var doc = Blueprint.Parse(System.IO.File.ReadAllText(path));
    StackBindings.ImportLegacy(doc);
    if(path.EndsWith(".bak",StringComparison.OrdinalIgnoreCase)){
      EvidenceBook.Retain(doc);doc.Id=Blueprint.NewObjectId();doc.Name+=" · 恢复副本";
      path=Path.Combine(Folder,doc.Id+Blueprint.Ext);
    }
    Doc = doc; File = path; Dirty = false;
    undo.Clear(); redo.Clear();
    Refresh(); Changed?.Invoke(true);
  }
  internal void DetachDraft(){
    Doc=Blueprint.CopyGraph(Doc);EvidenceBook.Retain(Doc);Doc.Id=Blueprint.NewObjectId();
    File=Path.Combine(Folder,Doc.Id+Blueprint.Ext);Dirty=false;
    undo.Clear();redo.Clear();Refresh();Changed?.Invoke(true);
  }
  public void NewDoc(string name = null) {
    var doc = new BlueprintDoc {
      Id = Blueprint.NewObjectId(), Name = name ?? "未命名蓝图",
      Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
    };
    Doc = doc; File = Path.Combine(Folder, doc.Id + Blueprint.Ext);
    undo.Clear(); redo.Clear();
    Save(); Refresh(); Changed?.Invoke(true);
  }
  public void LoadExample() {
    var doc = Blueprint.Example();
    Doc = doc; File = Path.Combine(Folder, doc.Id + Blueprint.Ext);
    undo.Clear(); redo.Clear();
    Save(); Refresh(); Changed?.Invoke(true);
  }
  public void LoadTemplate(BlueprintDoc doc) {
    StackBindings.ImportLegacy(doc);
    Doc = doc; File = Path.Combine(Folder, doc.Id + Blueprint.Ext);
    undo.Clear(); redo.Clear();
    Save(); Refresh(); Changed?.Invoke(true);
  }
}

// Copy and paste operate on a document fragment so ids are remapped and links
// inside the selection survive.
static class BlueprintOps {
  static string clip;

  public static bool ContainsOldBuff=>HasClipboard && BuffMigration.Has(Blueprint.Parse(clip));
  public static bool HasClipboard => !string.IsNullOrEmpty(clip);
  static string sourceId;
  static int size;
  public static int ClipboardSize => size;

  public static void Copy(BlueprintDoc doc, IEnumerable<string> ids) {
    var selected=ids.ToHashSet();
    var frag=Blueprint.Parse(Blueprint.Serialize(doc));
    StackBindings.ImportLegacy(frag);
    sourceId=doc.Id;
    frag.Nodes.RemoveAll(n=>!selected.Contains(n.Id));
    frag.Links.RemoveAll(l=>!selected.Contains(l.To.Node) ||
      (!selected.Contains(l.From.Node)&&!StackBindings.IsReference(l)&&!ObjectNodes.IsReference(l)));
    size=frag.Nodes.Count;
    var notes=EvidenceBook.Notes(doc).Where(x=>x.Group==""&&selected.Contains(x.Node)).ToList();
    clip=Blueprint.Serialize(new BlueprintDoc{Id="bp_clipboard",Nodes=frag.Nodes,Links=frag.Links,Evidence=notes.Count>0?notes:null});
  }

  public static List<string> Duplicate(BlueprintDoc doc,IEnumerable<string> ids,double dx,double dy){
    var previous=(clip,sourceId,size);
    try{
      Copy(doc,ids);
      return Paste(doc,dx,dy);
    }finally{(clip,sourceId,size)=previous;}
  }

  public static List<string> Paste(BlueprintDoc doc, double dx = 36, double dy = 36) {
    if (string.IsNullOrEmpty(clip)) return new();
    var frag=Blueprint.Parse(clip);
    if(frag.Nodes.Any(n=>BuffClosure.Boundary(n.Type)||n.Type=="capture"&&doc.Kind!="closure"||doc.Kind=="closure"&&!BuffClosure.Pure(n.Type)))return new();
    var map=frag.Nodes.ToDictionary(n=>n.Id,n=>Blueprint.NewNodeId());
    if(frag.Evidence is {Count:>0}){
      var notes=EvidenceBook.Notes(doc).Concat(frag.Evidence.Where(e=>map.ContainsKey(e.Node)).Select(e=>e with{Node=map[e.Node]})).ToList();
      if(notes.Count>4096)return new();
      doc.Evidence=notes;
    }
    var keys=doc.Nodes.Where(n=>n.Type=="buff").Select(n=>n.Key).ToHashSet();
    var effects=new Dictionary<string,string>();
    foreach(var n in frag.Nodes.Where(x=>x.Type=="createBuff"&&!string.IsNullOrWhiteSpace(x.Exclusive)))
      effects.TryAdd(n.Exclusive,"buff_"+map[n.Id]);
    foreach(var n in frag.Nodes){
      if(n.Type=="skillSlot"&&n.Key=="slot_"+n.Id)n.Key="slot_"+map[n.Id];
      n.Id=map[n.Id]; n.X+=dx; n.Y+=dy;
      if(n.Type=="output")n.ResultSocket=doc.Nodes.Any(x=>x.Type=="output")?"out."+n.Id:"value";
      if(n.Type=="createBuff"){
        n.Key="buff_"+n.Id;
        if(n.Exclusive!=null&&effects.TryGetValue(n.Exclusive,out var exclusive))n.Key=n.Exclusive=exclusive;
        if(n.Formula!=null)n.Formula.Id=Blueprint.NewObjectId();
      }
      if(n.Type=="stackGroup" && doc.Nodes.Any(x=>x.Type==n.Type&&x.Key==n.Key))
        n.Key=StackBindings.FreeKey(doc);
      if(n.Type=="buff"&&!string.IsNullOrWhiteSpace(n.Key)&&!keys.Add(n.Key)){
        var fresh="buff_"+n.Id;
        effects[n.Key]=fresh; n.Key=fresh; keys.Add(fresh);
      }
      doc.Nodes.Add(n);
    }
    foreach(var n in frag.Nodes)
      if((n.Type=="stackGroup"||n.Type=="condition"&&n.Check=="status") &&
         effects.TryGetValue(n.Status,out var key))n.Status=key;
    foreach(var l in frag.Links){
      if(!map.TryGetValue(l.To.Node,out var to))continue;
      if(!map.TryGetValue(l.From.Node,out var from)){
        if(ObjectNodes.IsReference(l)){
          if(sourceId==doc.Id&&doc.Nodes.Any(n=>n.Id==l.From.Node&&n.Type is "skillSlot" or "skillObjects"))
            doc.Links.Add(new(){Id=Blueprint.NewLinkId(),From=new(l.From.Node,"slot"),To=new(to,"slot")});
          continue;
        }
        if(!StackBindings.IsReference(l))continue;
        if(sourceId!=doc.Id || !doc.Nodes.Any(n=>n.Id==l.From.Node && n.Type=="stackGroup")){
          frag.Nodes.Single(n=>n.Id==to).MissingStack=l.From.Node;
          continue;
        }
        from=l.From.Node;
      }
      doc.Links.Add(new(){Id=Blueprint.NewLinkId(),From=new(from,l.From.Port),To=new(to,l.To.Port)});
    }
    return map.Values.ToList();
  }
}
