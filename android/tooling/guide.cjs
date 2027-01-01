'use strict'
// The mobile guide stays readable when the HTML file alone is copied to a phone.
// Convert the subset used in 安卓触控版.md. Unknown sections or markup fail the build.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const base=path.resolve(__dirname,'../..')
const esc=s=>s.replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;')
const read=n=>fs.readFileSync(path.join(base,n))
const inline=t=>esc(t).replace(/\x60([^\x60]+)\x60/g,'<code>$1</code>').replace(/\*\*([^\*]+)\*\*/g,'<strong>$1</strong>').replace(/\[([^\]]+)\]\(([^)]+)\)/g,(_,label,dest)=>{
  if(dest.includes('20%20倒下后换人接招'))return '<a href="#example">'+label+'</a>'
  throw Error('需要给手机手册添加离线目标 '+dest)
})
function picture(file,txt){
  assert.match(file,/^docs\/使用\/安卓触控版\/\d+-[^/\\]+\.png$/)
  const data=read(file)
  assert.equal(data.toString('hex',0,8),'89504e470d0a1a0a')
  const w=data.readUInt32BE(16),h=data.readUInt32BE(20)
  return '<figure class="'+(w>h?'wide':'portrait')+'"><img loading="lazy" width="'+w+'" height="'+h+'" alt="'+esc(txt)+'" src="data:image/png;base64,'+data.toString('base64')+'"><figcaption>'+esc(txt)+'</figcaption></figure>'
}
function renderSection(content){
  let html='', list='', pictures=false, table=false, columns=0
  function end(){
    if(list)html+='</'+list+'>'
    if(table)html+='</tbody></table>'
    list='';table=false
  }
  for(const raw of content){
    const t=raw.trim()
    if(!t){end();continue}
    if(t==='<p>'){assert(!pictures);end();pictures=true;html+='<div class="shots">';continue}
    if(t==='</p>'){assert(pictures);pictures=false;html+='</div>';continue}
    if(pictures||t.startsWith('<img ')){
      end()
      const m=t.match(/^<img src="([^"]+)" width="\d+" alt="([^"]+)">$/)
      assert(m,t);html+=picture('docs/使用/'+m[1],m[2]);continue
    }
    if(t.startsWith('|')){
      const cells=t.slice(1,-1).split('|').map(c=>inline(c.trim()))
      if(!table){
        end();columns=cells.length;html+='<table><thead><tr><th>'+cells.join('</th><th>')+'</th></tr></thead><tbody>';table=true
      }else if(!/^\|[- :|]+$/.test(t)){
        assert.equal(cells.length,columns)
        html+='<tr><td>'+cells.join('</td><td>')+'</td></tr>'
      }
      continue
    }
    if(t.startsWith('### ')){
      end();assert(t.slice(4).trim(),'小节缺少标题')
      html+='<h3>'+inline(t.slice(4))+'</h3>';continue
    }
    const match=t.match(/^(\d+\.|-)\s+(.+)/)
    if(match){
      const kind=match[1]==='-'?'ul':'ol'
      if(list!==kind){end();list=kind;html+='<'+list+'>'}
      html+='<li>'+inline(match[2])+'</li>';continue
    }
    assert(!/^(<|#|\x60\x60\x60)/.test(t),t)
    end();html+='<p>'+inline(t)+'</p>'
  }
  end();assert(!pictures);return html
}
function build(){
  const rows=read('docs/使用/安卓触控版.md').toString('utf8').split(/\r?\n/)
  const chapters=[]
  for(const line of rows){
    if(line.startsWith('## ')) chapters.push({id:'part'+(chapters.length+1),title:line.slice(3),content:[]})
    else if(chapters.length)chapters.at(-1).content.push(line)
  }
  const section=key=>{
    const found=chapters.find(c=>c.title.startsWith(key))
    assert(found,'未找到安卓指南章节 '+key)
    return '#'+found.id
  }
  const jump=(key,title)=>'<a href="'+section(key)+'">'+title+'</a>'
  const toc=chapters.map((c,i)=>'<a href="#'+c.id+'"><b>'+String(i+1).padStart(2,'0')+'</b>'+esc(c.title)+'</a>').join('')
  const body=chapters.map((c,i)=>'<section id="'+c.id+'"><div class="kicker">第 '+(i+1)+' 节　/　'+chapters.length+'</div><h2>'+esc(c.title)+'</h2>'+renderSection(c.content)+'<a class="return" href="#list">返回目录 ↑</a></section>').join('\n')
  const styles=read('android/tooling/touch.css').toString('utf8')
  const guide='<!doctype html><html lang="zh-CN"><head><meta charset="utf-8">'+
    '<meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover">'+
    '<meta http-equiv="Content-Security-Policy" content="default-src \'none\'; img-src data:; style-src \'unsafe-inline\'">'+
    '<title>原神排轴 · 安卓触控指南</title><style>'+styles+'</style></head><body id="top">'+
    '<header><div><a href="#top">原神排轴</a><span>安卓触控指南</span><a href="#list">目录 ☰</a></div></header><main>'+
    '<div class="hero"><div class="kicker">安卓测试版　/　0.11.1-dev.13</div><h1>先试一条排轴</h1>'+
    '<p>首次打开应用，点底部的<b>开始模拟</b>。点「队员贡献」里的雷电将军，查看她的逐击记录。回到排轴，点行秋的普攻，把次数改成 2 后再模拟，看看这一次伤害差了多少。</p>'+
    '<nav>'+jump('安装与资料','安装与导入')+jump('第一次','第一次模拟')+jump('导出按键','导出按键')+jump('核对开局面板','核对面板')+jump('敌人为什么换了招','练习 27')+'<a href="#example">练习 20</a>'+jump('从扫描','快速入队')+jump('武器与圣遗物','查看装备星级')+jump('外观','换主题与排法')+jump('用手指','改次数与插入')+jump('复盘、','个人逐击')+jump('分析当前','分析当前排轴')+jump('背包','试换装备')+jump('蓝图导入','导入蓝图')+jump('能力','功能对照')+'</nav></div>'+
    '<section id="example"><div class="kicker">练习 20　/　倒下后换人接招</div><h2>为什么战技没放出来？</h2>'+
    '<p>去「工具 → 随包练习 → 敌人」打开第 20 份练习。保留种子 74581 和 8 秒时长。这个练习调高了敌人的伤害，专门用来展示出手时机。</p>'+
    '<div class="pair"><div><em>原排轴 · F120</em><b>19,471</b>全队总伤</div><div><em>提前至 F60</em><b>39,541</b>全队总伤</div></div>'+
    '<ol><li>先模拟，点「复盘 → 概览 → 检查输入和换人记录」。第 70 帧，雷电将军已经倒下。</li>'+
    '<li>找到 F120 未执行的战技，把第一步提前到 F60。保留后面的换人和行秋战技。</li>'+
    '<li>重新模拟。F70 仍然倒下，已经施放的攻击还能继续结算。看 F150 的换人请求和 F162 真正上场之间隔了多少帧。</li></ol>'+
    jump('角色倒下','看换人记录与编辑入口 →')+'</section>'+
    '<section id="list"><div class="kicker">离线手册　/　'+chapters.length+' 节</div><h2>按问题查找</h2><nav>'+toc+'</nav></section>'+
    body+
    '</main><footer>原神排轴由粉丝制作，与米哈游无官方关联。</footer></body></html>'
  assert(!/<script\b|\b(?:href|src)="(?!#|data:image\/png;)/i.test(guide))
  for(const [,id] of guide.matchAll(/href="#([^"]+)"/g))assert(guide.includes('id="'+id+'"'),'缺少章节 '+id)
  return guide
}
module.exports={build}
if(require.main===module){
  if(!process.argv[2])throw Error('请提供一个新 HTML 文件名')
  const html=build()
  fs.writeFileSync(process.argv[2],html,{flag:'wx'})
  console.log('PASS 安卓单文件指南',html.match(/<img /g).length,'张截图')
}
