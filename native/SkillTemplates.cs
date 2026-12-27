namespace Rotation;

// Stage 03B: the Sandrone charge rebuilt as a general skill node graph. The
// graph compiles to the same character IR as the 03A parameter template, which
// is what makes the node editor and the form interchangeable.
static class SkillTemplates {
  public static BlueprintDoc SandroneCharge() {
    var ability = new CharacterAbility();
    var doc = new BlueprintDoc {
      Id = Blueprint.NewObjectId(), Name = "模板 · 桑多涅重击（节点）",
      Kind = "skill", Ability = ability
    };
    BlueprintNode N(string type, double x, double y, Action<BlueprintNode> configure = null) {
      var node = new BlueprintNode { Id = Blueprint.NewNodeId(), Type = type, X = x, Y = y };
      configure?.Invoke(node);
      doc.Nodes.Add(node);
      return node;
    }
    void L(BlueprintNode from, string port, BlueprintNode to, string target) =>
      doc.Links.Add(new BlueprintLink {
        Id = Blueprint.NewLinkId(), From = new(from.Id, port), To = new(to.Id, target)
      });
    BlueprintNode Chain(BlueprintNode start, params BlueprintNode[] rest) {
      var previous = start;
      double x = start.X;
      foreach (var node in rest) {
        if (node.X == 0 && node.Y == 0) { x += 300; node.X = x; node.Y = start.Y; }
        L(previous, "then", node, "in"); previous = node;
      }
      return previous;
    }
    BlueprintNode Var(string key, int initial, int max) =>
      N("skillVar", 40, 40, n => { n.Key = key; n.Value = initial; n.Max = max; n.Name = key; });
    BlueprintNode Guard(string variable, string op, int value, string name) =>
      N("skillIf", 0, 0, n => { n.Status = variable; n.Check = op; n.Num = value; n.Name = name; });
    BlueprintNode Period(int every, string intervals, bool overdrive, string name) =>
      N("skillPeriod", 0, 0, n => { n.Num = every; n.Text = intervals; n.Overdrive = overdrive; n.Name = name; });
    BlueprintNode Add(string variable, double fallback, string name) =>
      N("skillAdd", 0, 0, n => { n.Stack = variable; n.Value = fallback; n.Name = name; });
    BlueprintNode Hit(List<double> table, bool beam, string name, bool overdrive=false) =>
      N("skillHit", 0, 0, n => {
        n.Table = new List<double>(table); n.Beam = beam; n.Element = "cryo"; n.HitTag = "charge";
        n.BoxW = SandroneBlueprint.ShotWidth; n.BoxL = SandroneBlueprint.ShotLength(beam,overdrive); n.OffsetY = SandroneBlueprint.ShotOffsetY; n.Name = name;
      });
    BlueprintNode Int(double value, string name) =>
      N("constant", 0, 0, n => { n.Value = value; n.Name = name; });

    Var("decode", 0, 1000);
    Var("fagio", 0, 2);
    Var("shots", 0, 64);
    Var("casting", 0, 1);

    // Cooling runs outside a charge, at most once per 30 frames.
    var coolEntry = N("skillEntry", 40, 40, n => { n.Event = "global"; n.Num = 30; n.Name = "常驻 · 每 30 帧"; });
    var coolIf1 = Guard("fagio", "eq", 0, "未在施放");
    var coolIf2 = Guard("casting", "eq", 0, "未在重击");
    var coolPeriod = Period(30, null, false, "每 30 帧");
    var coolAdd = Add("decode", 0, "降温");
    Chain(coolEntry, coolIf1, coolIf2, coolPeriod, coolAdd);
    var coolActive = N("activePick", 1080, 380, n => n.Name = "前台 / 后台降温");
    var coolOnField = Int(-25, "-2.5");
    var coolOffField = Int(-75, "-7.5");
    L(coolOnField, "value", coolActive, "then");
    L(coolOffField, "value", coolActive, "off");
    L(coolActive, "value", coolAdd, "value");

    // Decoding power rises every 12 frames while in Decoding mode.
    var heatEntry = N("skillEntry", 40, 560, n => { n.Event = "start"; n.Num = 12; n.Name = "开始 · 每 12 帧"; });
    var heatIf1 = Guard("fagio", "eq", 1, "解码模式");
    var heatIf2 = Guard("decode", "lt", 995, "未到过载");
    var heatPeriod = Period(12, null, false, "每 12 帧");
    var heatAdd = Add("decode", 0, "升温");
    Chain(heatEntry, heatIf1, heatIf2, heatPeriod, heatAdd);
    var heatValue = N("consPick", 1080, 900, n => { n.Num = 1; n.Name = "一命减半"; });
    var heatC0 = Int(32, "3.2");
    var heatC1 = Int(16, "1.6");
    L(heatC0, "value", heatValue, "else");
    L(heatC1, "value", heatValue, "then");
    L(heatValue, "value", heatAdd, "value");

    // Condensed beams every 60 frames, with the cap and release at the last beam.
    var beamEntry = N("skillEntry", 40, 1120, n => { n.Event = "start"; n.Num = 60; n.Name = "开始 · 每 60 帧"; });
    var beamIf1 = Guard("fagio", "eq", 1, "解码模式");
    var beamIf2 = Guard("decode", "lt", 995, "未到过载");
    var beamPeriod = Period(60, null, false, "每 60 帧");
    var beamHit = Hit(ability.BeamMult, true, "冷凝射线");
    var beamAdd = Add("decode", 0, "射线功率");
    var shotsAdd = Add("shots", 0, "累计射线");
    var beamCap = N("skillCap", 0, 0, n => {
      n.Num = 15; n.CondVar = "shots"; n.CondVarB = "maxBeams";
      n.CondVar2 = "decode"; n.CondOp2 = "lt"; n.CondValue2 = 1000; n.Name = "末束补满";
    });
    var beamRelease = N("skillRelease", 0, 0, n => {
      n.Num = 1; n.CondVar = "shots"; n.CondVarB = "maxBeams"; n.Name = "末束结束";
    });
    Chain(beamEntry, beamIf1, beamIf2, beamPeriod, beamHit, beamAdd, shotsAdd, beamCap, beamRelease);
    var beamTalent = N("talent", 1080, 1260, n => { n.Table = new List<double>(ability.BeamMult); n.Name = "射线倍率"; });
    var beamGain = N("consPick", 1340, 1260, n => { n.Num = 1; n.Name = "一命减半"; });
    var beamGainC0 = Int(170, "17");
    var beamGainC1 = Int(85, "8.5");
    var one = Int(1, "1");
    L(beamTalent, "value", beamHit, "value");
    L(beamGainC0, "value", beamGain, "else");
    L(beamGainC1, "value", beamGain, "then");
    L(beamGain, "value", beamAdd, "value");
    L(one, "value", shotsAdd, "value");

    // Sweeping fire uses the native 24 interval cycle.
    var sweepEntry = N("skillEntry", 40, 1540, n => { n.Event = "start"; n.Num = 0; n.Name = "开始 · 扫射"; });
    var sweepIf1 = Guard("fagio", "eq", 1, "解码模式");
    var sweepIf2 = Guard("decode", "lt", 995, "未到过载");
    var sweepPeriod = Period(0, string.Join(",", ability.SweepIntervals), false, "24 档间隔");
    var sweepHit = Hit(ability.SweepMult, false, "扫射");
    Chain(sweepEntry, sweepIf1, sweepIf2, sweepPeriod, sweepHit);
    var sweepTalent = N("talent", 820, 1660, n => { n.Table = new List<double>(ability.SweepMult); n.Name = "扫射倍率"; });
    L(sweepTalent, "value", sweepHit, "value");

    // Power Overdrive keeps firing at a longer interval.
    var overEntry = N("skillEntry", 40, 1900, n => { n.Event = "start"; n.Num = 0; n.Name = "开始 · 过载扫射"; });
    var overIf = Guard("fagio", "eq", 2, "功率过载");
    var overPeriod = Period(24, null, true, "每 24 帧");
    var overHit = Hit(ability.SweepMult, false, "过载扫射", true);
    Chain(overEntry, overIf, overPeriod, overHit);
    var overTalent = N("talent", 820, 2020, n => { n.Table = new List<double>(ability.SweepMult); n.Name = "过载倍率"; });
    L(overTalent, "value", overHit, "value");

    return doc;
  }
}
