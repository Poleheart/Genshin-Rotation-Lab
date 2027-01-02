'use strict'
// Pack the desktop CommonJS graph statically. Browser builds contain no eval,
// dynamic imports or arbitrary native bindings. Fail on a changed adapter boundary.
const fs = require('node:fs')
const path = require('node:path')
const {execFileSync} = require('node:child_process')
const root = path.resolve(__dirname, '../..')
const out = path.join(root, 'android/out')
const assets = path.join(out, 'runtime/assets')
const read = relative => fs.readFileSync(path.join(root,relative), 'utf8').replace(/^\uFEFF/,'').replace(/\r\n/g,'\n')
const quote = JSON.stringify
const entries = ['bridge', 'optimizer', 'live', 'rotation-advice']
const visited = new Set()
const bundle = []
function modify(source, key, replacement) {
  const match = typeof key === 'string' ? source.includes(key) : key.test(source)
  if (!match) throw Error('Desktop adapter changed, review ' + key)
  return source.replace(key, () => replacement)
}

function adapt(name, source) {
  // This module also runs on Node worker threads. Its worker entry occurs
  // between reusable functions, unlike the standalone CLIs at end of file.
  if (name==='advice-comparison') {
    source=modify(source,'if(require.main===module)trials.serve(damageTrial)','')
  }
  let s = source.split('\nif(require.main===module)')[0]
  const edit = (needle, value) => { s = modify(s, needle, value) }
  // Carry asynchronous process completion through the specific desktop call
  // graphs. Do not change scoring, seeding, formulas, sample or report code.
  const asyncFunctions = list => {
    for (const fn of list.split(' ')) edit('function '+fn+'(', 'async function '+fn+'(')
  }
  const awaitCalls = list => {
    for (const fn of list.split(' ')) {
      const sites = new RegExp('(?<!function )(?<![\\w$.])'+fn+'\\(', 'g')
      if (!sites.test(s)) throw Error('Missing call in '+name+': '+fn)
      s = s.replace(sites, 'await '+fn+'(')
    }
  }
  switch (name) {
    case 'compute':
      // No Node process or environment in WebView. Match the native runner's
      // four-worker ceiling without launching extra lanes for a single sample.
      return 'module.exports={budget:n=>({workers:Number.isSafeInteger(n)&&n>0?Math.min(n,4):1,env:{}})}'
    case 'live': {
      // Only reuse input compilation and localization. Go owns the local
      // checkpoint driver and all session ids, sequence numbers and clocks.
      const first = s.indexOf('function added(')
      const last = s.indexOf('async function main(')
      if (first < 0 || last <= first || !s.includes('function translate(')) throw Error('Live adapter changed')
      s = "const {api}=require('./bridge.cjs')\n"+s.slice(first,last)+'\nmodule.exports={added,translate}'
      break
    }
    case 'bridge': {
      // The desktop CLI streams long replays through stdout. WebView calls
      // execute() directly and has no process streams or node:events.
      edit(/\nasync function output\(\)\{[\s\S]*$/,'')
      const match = s.match(/^const src=\[([^\]]+)\].*\nconst api=eval\(src\+'\\n;\(\{([\w,]+)\}\)'\);/m)
      if (!match) throw Error('Desktop core loader changed')
      const scripts = match[1].split(',').map(file => {
        if (!/^'[a-z-]+'$/.test(file)) throw Error('Unexpected core source')
        const script=read('core/'+file.slice(1,-1)+'.js')
        // Android imports frozen actors. Omit the desktop template factory.
        return file==="'avatars'" ? modify(script,/^function newAvatar\([\s\S]*?(?=^function checkAvatar\()/m,'') : script
      }).join('\n')
      const names=match[2].split(',').filter(key=>key!=='newAvatar')
      edit(match[0], 'const api=(()=>{\n'+scripts+'\n;return {'+names.join(',')+'};\n})();')
      edit("if(q.cmd==='newAvatar')return api.newAvatar(q.id,q.base);",'')
      edit('process.versions.node', "'Android WebView'")
      // The mobile adapter calls the asynchronous analysis worker with progress.
      edit(",'rotation-advice','lunaris']", "]")
      edit("if(q.cmd==='lunaris')return require('./lunaris.cjs').handle(api,execute,q)", '')
      edit("if(q.cmd==='rotation-advice')return require('./rotation-advice.cjs').main(q)", '')
      asyncFunctions('execute ruleTools')
      edit('const t=spawnSync(', 'const t=await spawnSync(')
      awaitCalls('ruleTools invoke')
      break
    }
    case 'element-rules':
      asyncFunctions('compare')
      edit('const ref=run(null),local=run(', 'const ref=await run(null),local=await run(')
      break
    case 'macro-compare':
      asyncFunctions('compare one')
      awaitCalls('execute one')
      break
    case 'rotation-advice':
      // Keep the shared option checks, fixed-seed setup, baselines and scoring.
      // Phone requests always have an explicit focus. Exclude desktop
      // workers before walking the dependency graph, including their Node imports.
      edit("const energy=require('./advice-energy.cjs')\n",'')
      edit('module.exports={main,parse,classify,readTarget,prepareConditions}', 'module.exports={main}')
      edit(/function classify\(goal,events\)\{[\s\S]*?(?=function readTarget\()/,'')
      edit(/ const validation=focus==='video'[\s\S]*?(?= const samples=)/," const validation=null\n")
      edit(/ if\(focus==='energy'\)\{[\s\S]*?(?= if\(\(s.repeat\?\?o.repeat\))/,'')
      edit(" if(options.focus==='energy')plan=energy.prepare(plan,summary)\n",'')
      edit("  if(options.focus==='energy')energy.analyze(ctx)\n",'')
      edit(/ const run=options.focus==='energy'[\s\S]*?(?=plan=>execute\(\{cmd:'run')/," const run=")
      edit(/ const visible=recording[\s\S]*?(?= const explicitStep=)/,
        " const focus=s.focus\n check(['damage','timing','encounter'].includes(focus),'请先选择手机分析方向')\n")
      edit(/ if\(options.focus==='video'&&options.events==null&&q.desktopRecording\)[\s\S]*?(?= let plan=prepareConditions)/,'')
      // Validate parsed options, including counts inferred from human-readable goals.
      edit('const options=parse(p,q.settings,!!q.desktopRecording)',
        "const options=parse(p,q.settings,!!q.desktopRecording)\n check(options.samples<=3&&options.budget<=(options.focus==='timing'?40:options.focus==='encounter'?8:12),'请减少本次手机分析的候选数或种子数')")
      edit("if(options.focus==='video')require('./video-rotation.cjs').analyze(ctx)\n else{",'{')
      asyncFunctions('main')
      awaitCalls('run runTiming runDamage runEncounter')
      break
    case 'advice-timing':
      asyncFunctions('runTiming')
      awaitCalls('probe')
      break
    case 'advice-comparison':
      // Android sends one job at a time to the native bridge. Await both
      // individual and paired comparisons before ranking or publishing results.
      edit("const trials=require('./trial-pool.cjs')",'')
      edit("index,run=require('./bridge.cjs').damageReplay)",'index,run)')
      edit(/ const lanes=run===[^\n]+\n const pool=trials\.parallel[^\n]+/,' const pool=null')
      edit(/ \/\/ The arrival order[\s\S]*?(?=\n}\nfunction runDamage\()/,'')
      asyncFunctions('runDamage verifyCutoff runEncounter comparePhase damageTrial')
      edit('const left=run(extend).hits','const left=(run(extend)).hits')
      edit('const right=run({...extend,steps:worst.steps}).hits','const right=(run({...extend,steps:worst.steps})).hits')
      edit('const add=(report,m)=>{','const add=async (report,m)=>{')
      edit('clearance.collect(ctx,','await clearance.collect(ctx,')
      edit('add(base,mode)','await add(base,mode)')
      edit('add(alt,other)','await add(alt,other)')
      edit("add(run(alternate('auto'))","await add(run(alternate('auto'))")
      edit('s.walk=walk.study(ctx,','s.walk=await walk.study(ctx,')
      awaitCalls('verifyCutoff run execute comparePhase damageTrial')
      // Cancellation is a property of the entire operation, never one bad candidate.
      edit('}catch{return {seed:fixedSeed,failed:true}',"}catch(err){if(err.code==='ROTATION_ENGINE')throw err;return {seed:fixedSeed,failed:true}")
      edit("catch{summary.notes.push('未能复核末秒命中", "catch(err){if(err.code==='ROTATION_ENGINE')throw err;summary.notes.push('未能复核末秒命中")
      edit("catch{summary.notes.push('插入冲刺", "catch(err){if(err.code==='ROTATION_ENGINE')throw err;summary.notes.push('插入冲刺")
      break
    case 'encounter-clearance':
      asyncFunctions('collect')
      awaitCalls('run')
      break
    case 'encounter-walk':
      asyncFunctions('study')
      edit('ctx.run(base)','await ctx.run(base)')
      edit(/ctx\.execute\(/g,'await ctx.execute(')
      edit(/catch\{/g,"catch(err){if(err.code==='ROTATION_ENGINE')throw err;")
      break
    case 'artifact-panel':
      asyncFunctions('calibrate')
      edit('const read=()=>{','const read=async ()=>{')
      awaitCalls('evaluate read')
      break
    case 'optimizer':
      asyncFunctions('main search evaluate')
      edit('const measure=(', 'const measure=async (')
      awaitCalls('spawnSync evaluate measure search')
      break
    case 'inversion':
      asyncFunctions('enumerate attempt project run tryMeasure')
      edit('const read=(', 'const read=async (')
      edit('const evaluateAt=(', 'const evaluateAt=async (')
      edit('s.budget,s.seed,(z,seq,limit,distance)=>', 's.budget,s.seed,async (z,seq,limit,distance)=>')
      awaitCalls('evaluate read enumerate probe attempt project tryMeasure evaluateAt')
      break
    case 'inventory-trial':
      asyncFunctions('measure evidence search consider searchCombinations visit verify trial')
      edit('return plans.map((p,team)=>{', 'return sequential(plans,async (p,team)=>{')
      edit('singles.walk(consider,', 'await singles.walk(consider,')
      awaitCalls('evaluate execute measure evidence consider searchCombinations tryVacancies visit verify search')
      break
    case 'inventory-gaps':
      asyncFunctions('tryVacancies')
      edit('walk(consider,done){', 'async walk(consider,done){')
      awaitCalls('consider')
      break
    case 'replay':
      asyncFunctions('handle')
      awaitCalls('simulate')
      break
  }
  return s
}

function pack(file) {
  if (visited.has(file)) return
  if (!/^[a-z-]+\.(?:cjs|json)$/.test(file)) throw Error('Unexpected module '+file)
  visited.add(file)
  const raw = read('core/'+file)
  const source = file.endsWith('.json') ? 'module.exports=JSON.parse('+quote(raw)+')' : adapt(file.slice(0,-4), raw)
  bundle.push('modules['+quote('./'+file)+']=function(module,exports,require){\n'+source+'\n};')
  for (const [,child] of source.matchAll(/require\(['"\x60]\.\/([a-z-]+\.(?:cjs|json))['"\x60]\)/g)) pack(child)
}
for (const entry of entries) pack(entry+'.cjs')
for (const file of visited) {
  if (/^(?:video-|advice-energy|energy-|trial-pool\.|lunaris\.)/.test(file)) throw Error('Desktop worker in mobile bundle: '+file)
}
const examples = []
for (const [folder, pattern] of [
  ['7.3',/^(?:anastasya-glory|anastasya-mercy|danica-cleaner|danica-guard|danica-trial|anastasya-706k)-plan\.json$/],
  ['交互排轴', /^(?:09|10|11) .+\.json$/]
]) {
  const base = 'examples/'+folder+'/'
  for (const file of fs.readdirSync(path.join(root,base)).filter(name=>pattern.test(name)).sort()) {
    const source = read(base+file)
    JSON.parse(source)
    examples.push('examples['+quote('/core/../'+base+file)+']='+quote(source)+';')
  }
}
if (examples.length !== 9) throw Error('Missing bundled practice or calibration plan')
let source = read('android/runtime/shell.js')
source = modify(source, '/* ROTATION_MODULES */', bundle.join('\n'))
source = modify(source, '/* ROTATION_EXAMPLES */', examples.join('\n'))
source = modify(source, '/* ROTATION_LIVE_ENEMY */', String(read('engine/source/cmd/gcsim/lab_live.go').includes('EnemyActions')))
if (/\beval\s*\(|\bnew Function\s*\(|\bprocess\.(?:env|versions|stdout|stderr)\b/.test(source))
  throw Error('Unsupported browser dependency')
fs.mkdirSync(path.join(assets,'licenses'), {recursive:true})
const input = path.join(out,'rotation-core.raw.js')
fs.writeFileSync(input, source)
const esbuild = path.join(out,'engine-tools/package/esbuild.exe')
execFileSync(esbuild, [input,'--charset=utf8','--target=chrome70','--log-level=error',
  '--outfile='+path.join(assets,'rotation-core.js')], {windowsHide:true})
for (const [name, relative] of Object.entries({
  engine:'engine/LICENSE', mit:'engine/LICENSE-MIT', app:'LICENSE.txt', inventory:'core/inventory-data.LICENSE.txt'
})) fs.copyFileSync(path.join(root,relative), path.join(assets,'licenses',name+'.txt'))

const go = JSON.parse(read('third_party/go-notices.json'))
const notices = list => list.map(n=>n.name+'\n\n'+n.text).join('\n\n')
const modules = go.modules.filter(x=>[
  'github.com/aclements/go-moremath','github.com/josharian/intern','github.com/mailru/easyjson',
  'github.com/philhofer/fwd','github.com/tinylib/msgp','google.golang.org/protobuf'
].includes(x.module))
if (modules.length !== 6) throw Error('Review Go runtime license list')
fs.writeFileSync(path.join(assets,'licenses/go.txt'), ['Go\n'+notices(go.notices),
  ...modules.map(m=>m.module+' '+m.version+'\n'+notices(m.notices))].join('\n\n'))
console.log('Packed '+visited.size+' offline modules, '+examples.length+' exercise resources and license notices.')
