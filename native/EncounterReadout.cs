namespace Rotation;

// row[3] and row[5] are native phase counters. Only a blueprint target
// interprets those same slots as shield and invulnerability.
static class EncounterReadout {
 internal static bool Duck(J t)=>t.At(18)?["duck"].Yes()==true;
 internal static bool Anchor(J t)=>t.At(18)?["cap"]!=null&&t.At(18)?["drinkIn"]!=null;
 internal static bool Special(J t)=>Duck(t)||Anchor(t);
 internal static bool Visible(J t)=>!Duck(t)||t[18]["slot"].I()==1||t.At(11).Yes()||t[18]["collisionIn"].I()>0;

 internal static string HpLabel(J m){
   var hp=m["targetHP"] as Arr;
   if(m["id"].I()==9&&hp?.Count==6&&hp.Skip(1).All(x=>x.D()==hp[1].D()))
     return $"本体 {F(hp[0].D())}　冲鸭机关 {F(hp[1].D())} × 5";
   return "初始生命值   "+(hp==null?F(m["hp"].D()):string.Join(" / ",hp.Select(v=>F(v.D()))));
 }
 internal static string RuleLabel(J m){
   var world=m["difficulty"].Str()=="W9";
   return m["id"].I() switch{
     9=>$"每只机关单独承伤。击破或积满 {m["gate"]} 点干扰就会冲撞本体。五只全部撞回后瘫痪 {m["window"]} 秒。"+(world?"雷伤也能积累干扰。":"感电和月感电可加快击破。"),
     16=>$"豪胆达到 {m["gate"]} 后进入奋勇，未满时本体仍可受伤。"+(world?"大世界仅提高抗性，不生成蓝盾。":"急袭时蓝盾承伤，豪胆耗尽或破盾时结算反噬，最多扣除本体生命上限的 15%。"),
     _=>$"阶段阈值 {m["gate"]}　持续 {m["period"]} 秒　窗口 {m["window"]} 秒"
   };
 }
 static string Seconds(J frames)=>$"{frames.I()/60d:0.##} 秒";
 internal static string Compact(J t){
   var s=t.At(18);string phase=t.At(4).Str();
   if(Anchor(t)){
     if(t[2].D()<=0)return "已击破";
     if(s["shield"].D()>0)return $"蓝盾 · 豪胆 {t[3].D():0.#}";
     if(t[7].I()>0)return $"奋勇 · 豪胆 {t[3].D():0.#}";
     return s["drinking"].I()>0?phase+" "+Seconds(s["drinking"]):$"豪胆 {t[3].D():0.#} / {s["cap"]}";
   }
   if(!Duck(t))return "";
   if(s["slot"].I()==1)return t[7].I()==1?$"机关 {s["live"]} / 5"+(s["pending"].I()>0?$" · 冲撞 {s["pending"]}":""):phase;
   if(s["collisionIn"].I()>0)return "冲撞 "+Seconds(s["collisionIn"]);
   return t.At(11).Yes()?$"干扰 {s["charged"]} / {s["needed"]}":phase;
 }
 internal static string Details(J t,bool withAura=true){
   var s=t.At(18);
   var items=new List<string>();
   var phase=t.At(4).Str();
   if(Anchor(t)){
     items.Add($"浪涛锚定者 · {phase}");
     items.Add($"生命 {F(t[2].D())}");
     if(t[2].D()>0){
       items.Add($"豪胆 {t[3].D():0.##} / {s["cap"]}");
       if(s["shieldMax"].D()>0){
         items.Add($"蓝盾 {F(s["shield"].D())} / {F(s["shieldMax"].D())}");
         items.Add($"待反噬 {F(t[8].D())}");
       }
       if(s["interference"].Yes())items.Add("星烁干扰");
       if(s["stunned"].I()>0)items.Add("麻痹剩余 "+Seconds(s["stunned"]));
       else if(s["stun"].D()>0)items.Add($"麻痹积累 {s["stun"].D():0.##} / {s["stunMax"]}");
       if(s["drinking"].I()>0)items.Add("饮用剩余 "+Seconds(s["drinking"]));
       else if(t[7].I()>0)items.Add("自然耗尽还需 "+Seconds(t[5]));
       else if(s["drinkIn"].I()>=0)items.Add("下次饮用 "+Seconds(s["drinkIn"]));
     }
   }else if(Duck(t)){
     bool main=s["slot"].I()==1;
     items.Add(t[10]+" · "+phase);
     items.Add($"生命 {F(t[2].D())} / {F(t[12].D())}");
     if(main){
       if(s["wave"].I()>0)items.Add($"第 {s["wave"]} 轮");
       if(t[7].I()==1||s["pending"].I()>0)items.Add($"在场 {s["live"]} / 5　冲撞中 {s["pending"]}");
       if(s["feedback"].D()>0)items.Add($"累计撞击 {F(s["feedback"].D(),1)}");
       if(t[5].I()>0)items.Add((t[7].I()==0?"下次歼灭 ":"剩余 ")+Seconds(t[5]));
     }else{
       items.Add($"干扰 {s["charged"]} / {s["needed"]}");
       items.Add($"本轮承伤 {F(s["recorded"].D(),1)}");
       if(s["collisionIn"].I()>0)items.Add(Seconds(s["collisionIn"])+"后撞击");
     }
   }
   if(withAura&&t.At(1).Str()!="")items.Add(t[1].Str());
   return string.Join("　",items);
 }
}

partial class MainWin {
 // Match the explicit legacy presets converted by core/monsters.js.
 // Do this only on the editable copy, so opening then cancelling is lossless.
 static void PrepareBossFields(J p){
   if(p?["monster"] is not Obj m)return;
   if(m["id"].I()==16&&m["gate"].D()==16&&m["period"].D()==12&&m["window"].D()==40&&m["weak"].D()==20&&m["back"].D()==55){
    m["gate"]=600;m["period"]=40;m["window"]=20;m["weak"]=0;m["back"]=60;
   }
   if(m["id"].I()!=9)return;
   p["targets"]=6;
   if(m["targetHP"] is Arr {Count:6})return;
   bool world=m["difficulty"].Str()=="W9";
   int hp=m["hp"].I(),piece=ChildHp(hp,world);
   m["targetHP"]=new Arr(hp,piece,piece,piece,piece,piece);
   if(m["gate"].D()<1000)return;
   m["gate"]=world?10:20;
   void Move(string k,int a,int b){if(m[k].D()==a)m[k]=b;}
   Move("armor",0,world?70:200);Move("weak",30,60);Move("back",65,world?5:20);
   Move("start",0,world?10:0);Move("period",18,world?45:60);Move("window",10,15);
 }
 static int ChildHp(int hp,bool world)=>Math.Max(1,(int)Math.Round(hp*(world ? .26 : .25),MidpointRounding.AwayFromZero));
}
