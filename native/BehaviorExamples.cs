namespace Rotation;

static partial class ObjectExamples {
  // This graph intentionally has no dependency on either a cast or gear
  // stats. Its identical source is tested on a character, weapon and set.
  internal static BlueprintDoc PortableField(){
    var d=ClockGroup(true);
    d.Name="05B.2 · 圈内精通与周期增益";
    d.Kind="modifier";d.Ability=null;
    var entry=d.Nodes.Single(n=>n.Id=="entry");
    entry.Y=-85;entry.Type="listen";entry.Name="战斗开始";entry.Signal=SharedNodes.Native["core.begin"].Copy();
    d.Nodes.RemoveAll(n=>n.Id=="shapeNumber");
    d.Links.RemoveAll(l=>l.To.Node=="shapeNumber");
    var display=d.Nodes.Single(n=>n.Id=="display");display.X=1177;display.Y=695;
    var input=Add(d,"bonus","input","圈内元素精通",304,-123);
    input.Value=100;input.Exposed=true;
    Wire(d,"bonus","value","grant","value");
    var read=d.Nodes.First(n=>n.Id=="read");read.Y=332;
    var amount=Add(d,"per","constant","每人精通",848,739);amount.Value=5;
    Add(d,"scale","multiply","人数 × 5",1177,492);
    Wire(d,"read","members","scale","a");Wire(d,"per","value","scale","b");
    var effect=Add(d,"effect","buffEffect","元素精通",1490,490);
    effect.BuffKind="stat";effect.Stat="em";
    Wire(d,"scale","product","effect","value");
    var spawn=Add(d,"pulse","createBuff","持有者 · 25 帧",1810,235);
    spawn.Formula=BuffClosure.New();spawn.Key="pulse";spawn.Duration=25;spawn.Max=1;
    Wire(d,"create","socket.clock_after","pulse");Wire(d,"effect","effect","pulse","first");
    return d;
  }

  internal static BlueprintDoc SkillBuff(){
    var d=Doc("05B.2 · 角色创建及移除 Buff");
    Add(d,"entry","skillEntry","战技起手",10,40).Event="begin";
    var v=Add(d,"em","skillParam","初始精通",10,260);
    v.Key="em";v.Value=60;v.ParameterHint="本次施放创建的元素精通增益";
    var effect=Add(d,"effect","buffEffect","元素精通",318,260);
    effect.BuffKind="stat";effect.Stat="em";
    var spawn=Add(d,"buff","createBuff","战技 · 元素精通",637,40);
    spawn.Formula=BuffClosure.New();spawn.Key="skillBonus";spawn.Duration=150;spawn.Max=1;
    Wire(d,"entry","then","buff");Wire(d,"em","value","effect","value");Wire(d,"effect","effect","buff","first");
    var read=Add(d,"read","readBuff","当前存储值",972,355);read.Key="first";
    Wire(d,"buff","created","read","target");
    var step=Add(d,"step","constant","精通增量",971,842);step.Value=15;
    Add(d,"add","add","当前值 + 15",1299,491);
    Wire(d,"read","stored","add","a");Wire(d,"step","value","add","b");
    var delta=Add(d,"delay","timer","30 帧后",970,-45);delta.Delay=30;
    Wire(d,"buff","then","delay");
    var write=Add(d,"write","writeBuff","增加精通",1612,100);write.Key="first";
    Wire(d,"delay","then","write");Wire(d,"buff","created","write","target");Wire(d,"add","sum","write","value");
    var end=Add(d,"end","timer","再过 65 帧",1958,100);end.Delay=65;
    Wire(d,"write","then","end");
    Add(d,"remove","removeBuff","移除本次实例",2265,110);
    Wire(d,"buff","created","remove","target");Wire(d,"end","then","remove");
    return d;
  }

  internal static BlueprintDoc PortableSummon(){
    var d=ClockGroup(false);
    d.Name="05B.2 · 战技触发的装备召唤物";
    d.Kind="weapon";d.Ability=null;
    var entry=d.Nodes.Single(n=>n.Id=="entry");
    entry.Y=-92;entry.Type="listen";entry.Name="施放元素战技";entry.Signal=SharedNodes.Native["core.skill"].Copy();
    return d;
  }
}
