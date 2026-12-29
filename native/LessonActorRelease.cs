using System.IO.Compression;
using System.Text;

namespace Rotation;

// Both payloads are standard workbench files. The optional zip simply keeps
// them and the two editable plans together for a student's own archive.
sealed record FrostDelivery(J Source,J Release,J Validation,string Note){
  internal void Write(Stream sink){
    using var zip=new ZipArchive(sink,ZipArchiveMode.Create,true,Encoding.UTF8);
    void Put(string file,string text){
      using var writer=new StreamWriter(zip.CreateEntry(file,CompressionLevel.Optimal).Open(),new UTF8Encoding(false));
      writer.Write(text);
    }
    Put("霜印.release.json",Release.ToJsonString(Pretty));
    Put("双目标.replay.json",Validation.ToJsonString(Pretty));
    Put("角色源图.actor.json",Source.ToJsonString(Pretty));
    Put("单桩训练轴.json",Release["example"]["plan"].ToJsonString(Pretty));
    Put("双桩验证轴.json",Validation["example"]["plan"].ToJsonString(Pretty));
    Put("结课记录.md",Note);
  }
  internal static string Temporary()=>Path.Combine(Home,"frost-lesson",Guid.NewGuid().ToString("N"));
}

sealed partial class FrostTrials {
  internal FrostDelivery Delivery {get;private set;}
  internal static J[] Training()=>[Step("burst"),Step("skill",2),Step("charge",2)];
  internal static J[] Validation()=>[Step("burst"),Step("skill"),Step("attack",1,1),Step("skill"),Step("charge")];
  static string Pattern(IEnumerable<J> list)=>string.Join(" → ",Expand(list).Select(row=>
      (row["who"].I()==1?"乙":"甲")+(row["key"].Str() switch{"burst"=>"Q","skill"=>"E","charge"=>"Z","attack"=>"A",_=>"?"})));
  async Task VerifyProof(ReleaseBundle incoming,string caption,CancellationToken ct){
    ct.ThrowIfCancellationRequested();
    var playback=await ReleaseCodec.Proof(incoming.Plan);
    int first=ReleaseCodec.FirstDifference(incoming.Proof,playback);
    Proof.Require(first<0,caption+" · 逐帧重放","完全一致",first<0?"完全一致":"首差 F"+first,first);
  }

  internal async Task VerifyDelivery(J package,J[] lesson,J[] challenge,string cause,CancellationToken ct,string evidence=""){
    Proof.Slot="burst";
    Proof.Equal(Pattern(lesson),Pattern(Training()),"单桩训练轴");
    Proof.Equal(Pattern(challenge),Pattern(Validation()),"双桩验证轴");
    Proof.Require(!string.IsNullOrWhiteSpace(cause),"结课排错记录","说明首差和修复",cause??"未填写");
    var workshop=FrostDelivery.Temporary();
    var library=new ActorLibrary(Path.Combine(workshop,"characters"));
    var registered=await library.Save(package);
    var actor=registered["actor"];
    var identifier=actor["id"].Str();
    var member=library.Members[identifier];
    var single=Grade(TestPlan(member,lesson),0);
    single["title"]="霜印 · 单桩训练";
    var dual=Pair(Grade(TestPlan(member,challenge),6));
    dual["title"]="霜印 · 双桩验证";
    dual["distance"]=4.5;dual["targets"]=2;dual["team"][1]["energy"]=59;
    var a=await Measure("训练 · 甲零命 · 3 米",single,ct,0,1,31,81,201,261,301);
    HitSequence(a,1,31,81,91,141,151,201,211,261,271);
    Stacks(a,0,(31,1),(81,3),(201,2),(261,1));
    ZoneLifetime(a);
    var b=await Measure("验证 · 双桩 4.5 米 · 乙 59 点能量",dual,ct,0,31,132,133,204,205,285,297,301);
    int normal=FrostGraphs.Read(package,"attack1").Tracks.SelectMany(t=>t.Events)
      .First(x=>x.Frame>0).Frame+133;
    HitSequence(b,2,31,81,91,normal,151,211,225,271,285,297);
    Stacks(b,0,(31,1),(81,3),(225,4),(285,3));Stacks(b,1,(133,0),(301,0));
    var start=Unit(b,0,1)[10].D();
    Em(b,1,(1,start),(133,start+80),(204,start+80),(205,start),(301,start));
    Proof.Near(Unit(b,0,1)[2].D(),59,"乙初始能量",0);
    Proof.Equal(Hits(b).Count(h=>h[1].I()==1),2,"乙只造成这一轮普攻");
    ZoneLifetime(b);
    ct.ThrowIfCancellationRequested();
    lab.Tell("正在封装源图、两条排轴和逐帧校验数据…");
    var catalog=new ModCatalog(workshop);
    var selected=catalog.Items.Single(x=>x.Registered&&x.Id==identifier&&x.Kind=="actor");
    var release=await ReleaseCodec.Build(catalog,[selected],single,false,lab.Catalog);
    var variant=await ReleaseCodec.Build(catalog,[],dual,true,lab.Catalog);
    // Exercise the normal import path in a second, empty practice library.
    // No active-home objects or login data participate in either package.
    var empty=FrostDelivery.Temporary();
    var opened=await ReleaseCodec.Open(empty,J.Parse(release.Document.ToJsonString()),lab.Catalog);
    var audit=await ReleaseCodec.Open(empty,J.Parse(variant.Document.ToJsonString()),lab.Catalog);
    var batch=await ReleasePreview.Import(new(empty),opened,ReleaseMode.Parallel,lab.Catalog);
    ct.ThrowIfCancellationRequested();
    var receipt=ReleaseStore.Commit(empty,batch);
    try{
      var reloaded=new ModCatalog(empty);
      Proof.Equal(reloaded.Items.Count(x=>x.Registered),1,"空库导入对象数");
      var saved=reloaded.Items.Single(x=>x.Registered&&x.Kind=="actor");
      Proof.Equal(saved.Revision,selected.Revision,"导入修订号");
      foreach(var slot in FrostGraphs.Slots){
        Proof.Slot=slot;
        var graph=FrostGraphs.Read(saved.Data,slot);
        Proof.Require(graph.Nodes.Count>0&&graph.Name.Length>0,slot+" · 可编辑源图","已命名且有节点",graph.Name);
      }
      var imported=ReleaseInputs.NewMember(await ActorLibrary.Compile(saved.Data));
      Proof.Slot="burst";
      var adjusted=imported.Copy();
      ReleaseInputs.Set(Input(adjusted,"burst",FrostGraphs.Power),120);
      var edited=await Measure("在导入后的挂载单独改为 120%",TestPlan(adjusted,Step("burst")),ct,31);
      Proof.Near(Uncrit(edited,Hits(edited)[0]),Uncrit(a,Hits(a)[0])*1.2,"可编辑导入副本",31,.05);
      Proof.Near(Input(imported,"burst",FrostGraphs.Power)["value"].D(),100,"原挂载值不变");
      await VerifyProof(opened,"导入后",ct);
    }finally{ReleaseStore.Commit(empty,ReleaseStore.Undo(empty,receipt));}
    Proof.Equal(new ModCatalog(empty).Items.Count(x=>x.Registered),0,"仅撤回本批次");
    await VerifyProof(opened,"撤回后单桩",ct);
    await VerifyProof(audit,"撤回后双桩",ct);
    string title=actor["name"].Str();
    var note="# "+title+"\n\n角色工坊教学对象，所有倍率和机制均为课堂设定。\n\n"+
      "## 使用\n\n在模组管理器导入 `霜印.release.json` 可继续编辑源图。独立回放 `双目标.replay.json` 不需要注册对象。"+
      "两份排轴单独提供，快照使用固定种子 "+Seed+"。\n\n"+
      "## 验证记录\n\n单桩 3 米，零命，"+Pattern(lesson)+"。双桩 4.5 米，六命，乙起始能量 59，"+Pattern(challenge)+"。"+
      "撤回本次导入后两份排轴逐帧重放均一致。独立挂载把脉冲倍率从 100% 改为 120% 不影响原版。\n\n"+
      "## 排错与回归\n\n"+cause.Trim()+"\n\n"+(evidence==""?"":"### D7 实测对照\n\n"+evidence+"\n\n")+
      "## 源图\n\n"+string.Join("\n",FrostGraphs.Slots.Select(k=>"- "+ActorLayout.Label(registered,k)+"　"+registered["sources"][k]["name"].Str()))+"\n";
    Delivery=new(await ActorLibrary.Portable(registered,ct),release.Document,variant.Document,note);
    Proof.Message="已用空白练习库导入、编辑并撤回。两条排轴在撤回后仍能按原修订逐帧重放。可另存毕业包。";
  }
}
