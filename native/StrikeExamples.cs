namespace Rotation;

static class StrikeExamples {
  internal static BlueprintDoc Tide(string port="then"){
    var d=StrikeMigration.Template(ObjectExamples.ClockGroup(false));
    d.Name="05C.1 · 潮汐使者 · "+(port=="second"?"命中第二个目标时重排":StrikeNodes.Outputs[port]+"重排");
    var nodes=d.Nodes;
    BlueprintNode N(string id)=>nodes.First(x=>x.Id==id);
    BlueprintNode At(BlueprintNode n,int x,int y){n.X=x;n.Y=y;return n;}
    BlueprintNode Add(string type,string id,string name,int x,int y){
      var n=StrikeNodes.Make(type,id,name,x,y);nodes.Add(n);return n;
    }
    void Wire(string a,string k,string b,string p)=>BuffClosure.Link(d,a,k,b,p);
    d.Groups[0].Nodes.Single(x=>x.Type=="skillCycle").Table.Clear();
    At(N("entry"),0,16);At(N("slot"),0,150);At(N("first"),0,290);
    At(N("create"),330,16);At(N("read"),345,605);At(N("display"),710,836);
    At(N("area"),330,370);At(N("probe"),710,389);
    At(N("mult"),705,242);At(N("damage"),1030,233);
    var aura=At(nodes.First(x=>x.Type=="skillAura"),1030,455);aura.Shared=false;aura.Element="hydro";aura.Name="水元素附着";
    At(nodes.First(x=>x.Type=="skillICD"),705,675);
    var launch=At(N("launch"),1405,16);launch.Name="潮汐脉冲";
    var flight=Add("skillFlight","flight","飞行 8 帧",1030,653);
    flight.Delay=8;flight.Key="travel";
    StrikeNodes.Show(launch,"flight");Wire("flight","setting","launch","flight");
    var re=Add("skillRetime","retime","重排周期",1875,16);re.Duration=20;
    Wire("create","socket.clock_cycle","retime","slot");
    if(port=="second"){
      Add("skillResultItem","second","第 2 项结算",1830,360).Num=2;
      Add("skillTest","test","命中第二个目标",2210,183);
      At(re,2560,183);
      Wire("launch","result","second","ref");
      Wire("launch","complete","test","in");
      Wire("second","exists","test","test");
      Wire("test","then","retime","in");
    }else if(port=="complete"){
      Add("skillResultRead","summary","本次汇总",1840,327);
      Add("constant","zero","零",1840,638);
      Add("gt","ok","有目标命中",2160,360);
      Add("skillTest","test","有效时重排",2490,186);
      At(re,2810,186);
      Wire("launch","result","summary","ref");
      Wire("summary","count","ok","a");Wire("zero","value","ok","b");
      Wire("ok","value","test","test");Wire("launch",port,"test","in");
      Wire("test","then","retime","in");
    }else Wire("launch",port,"retime","in");
    StrikeMigration.Space(nodes);
    return d;
  }
  internal static BlueprintDoc Chain(bool positive=false,bool shared=false){
    var d=StrikeMigration.Template(SkillImpact.Example(shared));
    d.Name="05C.1 · "+(positive?"正伤害才计数":shared?"施放共享三击":"逐目标三击")+" · 追击";
    var group=d.Groups.Single();
    if(positive){
      var counter=group.Nodes.Single(x=>x.Type=="skillCounterWrite");
      var substitute=StrikeMigration.MakeFollow(counter,0,true);
      var call=d.Nodes.Single(n=>n.Type=="skillGroup");call.Key=substitute.Id;
      foreach(var l in d.Links.Where(x=>x.To.Node==call.Id)){
        if(l.To.Port=="in"){l.From.Port="contact";continue;}
        if(l.From.Port=="attack")l.From.Port="result";
        l.To.Port="socket."+substitute.Nodes.First(x=>x.Type==(l.From.Port=="result"?"strikeInResultRef":"strikeInDamage")).Id;
      }
      d.Groups=[substitute];
    }
    d.Nodes.First(n=>n.Type=="skillGroup").Name=d.Groups[0].Name;
    GroupInterface.Sync(d);
    void At(string type,int x,int y,int index=0){var n=d.Nodes.Where(n=>n.Type==type).ElementAt(index);n.X=x;n.Y=y;}
    At("skillEntry",0,8);At("skillPeriod",326,8);At("skillRange",0,164);At("skillSort",0,472);
    At("skillProbe",460,170);At("skillDamage",460,445);At("skillICD",0,674);At("skillAura",461,672);
    At("skillLaunch",890,10);At("skillLabels",890,660);At("skillDamage",1250,645,1);At("skillGroup",1630,70);
    StrikeMigration.Space(d.Nodes);return d;
  }
  internal static BlueprintDoc Record(){
    var d=Basic();d.Name="逐目标记录 · 冷却结束当帧再命中";
    BlueprintNode Add(string type,string id,string name,int x,int y){
      var n=StrikeNodes.Make(type,id,name,x,y);d.Nodes.Add(n);return n;
    }
    var gate=Add("gateSet","gate","检查当前敌人的计时",25,615);
    var record=Add("recordHit","stamp","每名敌人单独记录",1260,330);record.ICD=4;
    Add("objects","all","场上敌人",25,480).Text="enemies";
    Add("objects","one","命中时的当前对象",895,608).Text="current";
    void Wire(string a,string k,string b,string p)=>BuffClosure.Link(d,a,k,b,p);
    Wire("all","objects","gate","objects");Wire("one","objects","stamp","objects");
    Wire("launch","contact","stamp","in");Wire("stamp","record","gate","record");Wire("gate","ready","probe","objects");
    d.Links.RemoveAll(l=>l.From.Node=="entry");
    string previous="entry";
    foreach(int delay in new[]{2,4}){
      var task=Add("skillDelay","check"+delay,"第 "+delay+" 帧再检查",delay*170+20,-252);
      task.Text="independent";task.Num=delay;
      Wire(previous,"then",task.Id,"in");Wire(task.Id,"due","launch","in");previous=task.Id;
    }
    Wire(previous,"then","launch","in");
    return d;
  }
  internal static BlueprintDoc Window(){
    var d=Basic();d.Name="扫动与逐目标间隔";
    var area=d.Nodes.Single(n=>n.Id=="area");area.Text="box";area.Name="前方 12 米";area.BoxW=2;area.BoxL=12;area.OffsetY=0;
    var launch=d.Nodes.Single(n=>n.Id=="launch");
    launch.Name="水流扫动";StrikeNodes.Show(launch,"flight");
    var window=StrikeNodes.Make("skillSweep","window","检查 48 帧",735,675);
    window.Delay=10;window.Duration=48;window.ICD=16;window.Max=2;window.Shared=true;
    d.Nodes.Add(window);BuffClosure.Link(d,window.Id,"setting",launch.Id,"flight");
    return d;
  }
  internal static BlueprintDoc Basic(bool onlyAura=false){
    var d=new BlueprintDoc{Id=Blueprint.NewObjectId(),Name="05C.1 · "+(onlyAura?"单独附着":"发射攻击"),Kind="skill",Ability=new()};
    BlueprintNode Add(string type,string id,string name,int x,int y){
      var n=StrikeNodes.Make(type,id,name,x,y);d.Nodes.Add(n);return n;
    }
    void Wire(string a,string k,string b,string p)=>BuffClosure.Link(d,a,k,b,p);
    Add("skillEntry","entry","本动作起手",15,20).Event="begin";
    Add("skillRange","area","周围 8 米",15,180);
    Add("skillProbe","probe","命中时检查范围",380,180);
    Add("skillLaunch","launch","发射攻击",815,20);
    Wire("entry","then","launch","in");Wire("area","area","probe","area");Wire("probe","probe","launch","probe");
    if(!onlyAura){
      var dmg=Add("skillDamage","damage","战技伤害",380,478);
      dmg.Text="潮汐脉冲";dmg.HitTag="skill";dmg.Element="hydro";dmg.Value=1;
      Wire("damage","damage","launch","damage");
    }
    var aura=Add("skillAura","aura","元素附着",380,onlyAura?480:915);
    aura.Element=onlyAura?"pyro":"hydro";
    Wire("aura","aura","launch","aura");
    return d;
  }
}
