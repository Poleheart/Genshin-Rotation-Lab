namespace Rotation;

// Stage 03: a character ability authored as a state machine. The editor exposes
// these numbers as a form; the compiler turns them into the character IR that
// engine/source/pkg/blueprint executes.
sealed class CharacterAbility {
  public void Validate() {
    if (Type != "charge") throw new Exception("角色蓝图目前仅支持重击。");
    if (FirstTick is < 0 or > 600 || Windup is < 0 or > 600 || OverdriveFirstTick is < 1 or > 600 ||
        BeamRate is < 1 or > 600 || MaxBeams is < 1 or > 12 || MaxBeamsC1 is < 1 or > 12)
      throw new Exception("重击帧数或束数超出范围。");
    if (SweepIntervals?.Count != 24 || SweepIntervals.Any(x => x is < 1 or > 600))
      throw new Exception("扫射需要 24 个 1 至 600 帧的间隔。");
    foreach (var table in new[] { BeamMult, SweepMult })
      if (table?.Count != 15 || table.Any(v => !double.IsFinite(v) || v is < 0 or > 100))
        throw new Exception("射线与扫射各需要 15 个有效的天赋倍率。");
    foreach (var v in new[] { HeatGain, BeamGain, CoolActive, CoolOffField })
      if (!double.IsFinite(v) || v is < 0 or > 100) throw new Exception("功率与冷却应为 0 至 100。");
  }

  public string Type { get; set; } = "charge";
  public int FirstTick { get; set; } = 18;
  public int OverdriveFirstTick { get; set; } = 21;
  public int Windup { get; set; } = 25;
  public int BeamRate { get; set; } = 60;
  public List<int> SweepIntervals { get; set; } = [24, 18, 25, 15, 18, 24, 18, 18, 22, 18, 18, 24, 18, 18, 24, 18, 18, 24, 18, 18, 24, 18, 18, 24];
  public int MaxBeams { get; set; } = 3;
  public int MaxBeamsC1 { get; set; } = 6;
  // Power values as they are shown to the user; the IR stores 10x fixed point.
  public double HeatGain { get; set; } = 3.2;
  public double BeamGain { get; set; } = 17;
  public double CoolActive { get; set; } = 2.5;
  public double CoolOffField { get; set; } = 7.5;
  public List<double> BeamMult { get; set; } = [
    1.2255, 1.32525, 1.425, 1.5675, 1.66725, 1.78125, 1.938, 2.09475,
    2.2515, 2.4225, 2.5935, 2.7645, 2.9355, 3.1065, 3.2775];
  public List<double> SweepMult { get; set; } = [
    0.43, 0.465, 0.5, 0.55, 0.585, 0.625, 0.68, 0.735,
    0.79, 0.85, 0.91, 0.97, 1.03, 1.09, 1.15];
}

static class AbilityIr {
  public const string AbilityFormat = BlueprintIr.Format;

  // Builds the spec shared with the engine. Gains are halved at C1 by the
  // expression, and the cooling tick is global so it runs outside a charge.
  public static Obj Compile(CharacterAbility a) {
    a.Validate();
    var spec = new Obj {
      ["id"] = "bp_character",
      ["name"] = "角色技能蓝图",
      ["character"] = new Obj {
        ["firstTick"] = a.FirstTick,
        ["overdriveFirstTick"] = a.OverdriveFirstTick,
        ["windup"] = a.Windup,
        ["beamRate"] = a.BeamRate,
        ["maxBeams"] = a.MaxBeams,
        ["maxBeamsC1"] = a.MaxBeamsC1,
        ["variables"] = new Arr(
          new Obj { ["id"] = "decode", ["initial"] = 0, ["max"] = 1000 },
          new Obj { ["id"] = "fagio", ["initial"] = 0, ["max"] = 2 },
          new Obj { ["id"] = "shots", ["initial"] = 0, ["max"] = 64 },
          new Obj { ["id"] = "casting", ["initial"] = 0, ["max"] = 1 }),
        ["rules"] = new Arr(
          Cooling(a),
          Heat(a),
          Beam(a),
          Sweep(a),
          Overdrive(a))
      }
    };
    return spec;
  }

  static Obj Cooling(CharacterAbility a) => new() {
    ["global"] = true, ["every"] = 30, ["after"] = 30,
    ["while"] = new Arr(
      new Obj { ["var"] = "fagio", ["eq"] = 0 },
      new Obj { ["var"] = "casting", ["eq"] = 0 }),
    ["do"] = new Arr(new Obj {
      ["type"] = "add", ["var"] = "decode",
      ["amount"] = new Obj {
        ["ifActive"] = new Obj { ["const"] = -Fixed(a.CoolActive) },
        ["ifOffField"] = new Obj { ["const"] = -Fixed(a.CoolOffField) }
      }
    })
  };

  static Obj Heat(CharacterAbility a) => new() {
    ["every"] = 12, ["after"] = 12,
    ["while"] = new Arr(
      new Obj { ["var"] = "fagio", ["eq"] = 1 },
      new Obj { ["var"] = "decode", ["below"] = 995 }),
    ["do"] = new Arr(new Obj {
      ["type"] = "add", ["var"] = "decode",
      ["amount"] = HalfAtC1(a.HeatGain)
    })
  };

  static Obj Beam(CharacterAbility a) => new() {
    ["every"] = a.BeamRate, ["after"] = a.BeamRate,
    ["while"] = new Arr(
      new Obj { ["var"] = "fagio", ["eq"] = 1 },
      new Obj { ["var"] = "decode", ["below"] = 995 }),
    ["do"] = new Arr(
      Hit(a.BeamMult, true),
      new Obj {
        ["type"] = "add", ["var"] = "decode",
        ["amount"] = HalfAtC1(a.BeamGain)
      },
      new Obj { ["type"] = "add", ["var"] = "shots", ["amount"] = new Obj { ["const"] = 1 } },
      new Obj {
        ["type"] = "finishCap", ["delay"] = 15,
        ["when"] = new Arr(
          new Obj { ["var"] = "shots", ["atLeastVar"] = "maxBeams" },
          new Obj { ["var"] = "decode", ["below"] = 1000 })
      },
      new Obj {
        ["type"] = "release", ["delay"] = 1,
        ["when"] = new Arr(new Obj { ["var"] = "shots", ["atLeastVar"] = "maxBeams" })
      })
  };

  static Obj Overdrive(CharacterAbility a) => new() {
    ["overdrive"] = true, ["every"] = 24, ["after"] = 0,
    ["while"] = new Arr(new Obj { ["var"] = "fagio", ["eq"] = 2 }),
    ["do"] = new Arr(Hit(a.SweepMult, false, overdrive:true))
  };

  static Obj Sweep(CharacterAbility a) => new() {
    ["intervals"] = new Arr(a.SweepIntervals.Select(i => (JsonNode)JsonValue.Create(i)).ToArray()), ["after"] = 0,
    ["while"] = new Arr(
      new Obj { ["var"] = "fagio", ["eq"] = 1 },
      new Obj { ["var"] = "decode", ["below"] = 995 }),
    ["do"] = new Arr(Hit(a.SweepMult, false))
  };

  static Obj Hit(List<double> table, bool beam, bool overdrive=false) => new() {
    ["type"] = "hit",
    ["hit"] = new Obj {
      ["mult"] = new Obj { ["talent"] = new Arr(table.Select(v => (JsonNode)JsonValue.Create(v)).ToArray()) },
      ["element"] = "cryo",
      ["tag"] = "charge",
      ["beam"] = beam,
      ["boxW"] = SandroneBlueprint.ShotWidth,
      ["boxL"] = SandroneBlueprint.ShotLength(beam,overdrive),
      ["offsetY"] = SandroneBlueprint.ShotOffsetY
    }
  };

  // The engine stores power as 10x fixed point.
  static int Fixed(double value) => (int)Math.Round(value * 10);
  static Obj HalfAtC1(double power) => new() {
    ["ifConsAtLeast"] = 1,
    ["then"] = new Obj { ["const"] = Fixed(power) / 2 },
    ["else"] = new Obj { ["const"] = Fixed(power) }
  };

  public static string Document(Obj spec, string who, string ability) => new Obj {
    ["format"] = BlueprintIr.Format,
    ["version"] = BlueprintIr.Version,
    ["items"] = new Arr(new Obj {
      ["who"] = who, ["kind"] = "character", ["ability"] = ability, ["spec"] = spec.Copy()
    })
  }.ToJsonString();
}
