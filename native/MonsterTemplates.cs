namespace Rotation;

partial class MainWin {
  sealed partial class EnemyPane {
    void ChooseTemplate(){
      var choices=new List<(WorkshopTemplate Template,Action Open)>();
      void Add(string name,string type,string description,Action open){
        choices.Add((new("monster-"+choices.Count,name,type,description),open));
      }
      void Monster(string name,string type,string description,Func<BlueprintDoc> make)=>
        Add(name,type,description,()=>Create(make()));
      Monster("血线木桩","阶段","生命上限 10,000。半血进入第二阶段并获得护盾。",()=>EnemyGraph.Template("half"));
      Monster("护卫与转阶段","阶段","生命上限 150,000。包含增援、撤退和转阶段。",()=>EnemyGraph.Template("reinforce"));
      Monster("来古士","阶段","改编节点，生命上限 3,000,000。",EnemyGraph.LogicTrial);
      Monster("近战与落雷","独立行动","只替换行动，沿用原目标的属性和阶段。",()=>EnemyActions.Template(true));
      Monster("演练守卫","行动","按距离选招并统计命中次数。",()=>EnemyActions.Template());
      Monster("重刃教官","行动","设置霸体、破韧与恢复。",EnemyActions.PoiseTemplate);
      Monster("列阵哨卫","行动","多目标齐射与交替行动。",EnemyActions.CommandTemplate);
      Monster("应变守卫","行动","同级权重、行动记忆与兜底招式。",EnemyActions.StrategyTemplate);
      Monster("巡场守卫","行动","追击、停步与重新索敌。",EnemyActions.TargetingTemplate);
      Monster("轮换守卫","行动","招式记忆与换人。",EnemyActions.MemoryTemplate);
      Monster("试招守卫","行动","命中、规避与落空后的追击。",EnemyActions.ChainTemplate);
      foreach(var (number,title) in SceneGraph.Examples){
        if(number!=83)Add(title,"遭遇","在独立副本中编辑目标、阶段与招式。",()=>OpenScene(number));
        else for(int i=0;i<SceneGraph.Leaders.Length;i++){
          int first=i;
          Add(title,"遭遇",SceneGraph.Leaders[first]+"开场。",()=>OpenScene(number,first));
        }
      }
      ChooseWorkshopTemplate(Owner,"怪物",choices.Select(c=>c.Template).ToArray(),key=>
        Safe(choices.Single(c=>c.Template.Key==key).Open));
    }
  }
}
