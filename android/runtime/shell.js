// Generated into a closed bundle by bundle.cjs. No network, dynamic source or host filesystem.
(function () {
  'use strict'
  const modules = Object.create(null)
  const cache = Object.create(null)
  const examples = Object.create(null)
  const __dirname = '/core'
  const native = window.BattleNative
  const encoder = new TextEncoder()
  const Buffer = { byteLength: text => encoder.encode(text).byteLength }
  const structuredClone = window.structuredClone
    ? value => window.structuredClone(value)
    : function copy(value) {
      if (Array.isArray(value)) return value.map(copy)
      if (value && typeof value === 'object') return Object.fromEntries(Object.entries(value).map(([k,v]) => [k,copy(v)]))
      return value
    }

  // Older Android System WebViews lack several helpers used by the desktop core.
  const install = (obj, name, fn) => {
    if (!obj[name]) Object.defineProperty(obj, name, {value: fn, writable: true, configurable: true})
  }
  install(Object, 'hasOwn', (object, key) => Object.prototype.hasOwnProperty.call(object, key))
  install(Object, 'fromEntries', entries => {
    const obj = {}
    for (const [key, value] of entries) Object.defineProperty(obj, key, {value, writable:true, enumerable:true, configurable:true})
    return obj
  })
  install(Array.prototype, 'at', function (n) { return this[n < 0 ? this.length + n : n] })
  install(Array.prototype, 'findLast', function (fn, receiver) {
    for (let i = this.length - 1; i >= 0; i--) if (fn.call(receiver, this[i], i, this)) return this[i]
  })
  install(String.prototype, 'at', function (n) { return this[n < 0 ? this.length + n : n] })
  install(String.prototype, 'replaceAll', function (find, replacement) { return String(this).split(find).join(replacement) })
  install(String.prototype, 'matchAll', function* (pattern) {
    const re = new RegExp(pattern.source, pattern.flags)
    if (!re.global) throw new Error('逐项匹配需要全局表达式')
    let m
    while ((m = re.exec(this))) {
      if (!m[0]) re.lastIndex++
      yield m
    }
  })

  function require(name) {
    if (!Object.hasOwn(modules, name)) throw Error('未安装的离线模块 ' + name)
    if (!cache[name]) {
      const module = cache[name] = {exports:{}}
      modules[name](module, module.exports, require)
    }
    return cache[name].exports
  }

  // Placeholders replaced at build time with fixed modules and bundled examples.
  /* ROTATION_MODULES */
  /* ROTATION_EXAMPLES */

  async function sequential(items, fn) {
    const values = []
    for (const [index, item] of items.entries()) values.push(await fn(item, index))
    return values
  }

  function progress(message) {
    if (typeof window.labProgress === 'function') window.labProgress(message)
  }
  let token = 0, command = '', evaluations = 0
  let pending = null
  if (window.addEventListener) window.addEventListener('rotation-end', event => {
    if (event.detail === token && pending) pending()
  })
  function waitForResult(delay) {
    return new Promise(resolve => {
      const finish = () => {
        clearTimeout(timer)
        pending = null
        resolve()
      }
      const timer = setTimeout(finish, delay)
      pending = finish
    })
  }
  function check(value) {
    if (typeof value !== 'string') throw Error('本地引擎未返回有效状态')
    if (value[0] === '!') {
      const error = new Error(value.slice(1))
      if (!value.startsWith('!模拟失败（引擎退出码')) error.code = 'ROTATION_ENGINE'
      throw error
    }
    return value
  }
  function parts(text, send) {
    if (typeof text !== 'string') throw Error('模拟输入不是文本')
    let i = 0, result
    do {
      let end = Math.min(text.length, i + 65536)
      if (end < text.length && /[\uD800-\uDBFF]/.test(text[end-1])) end--
      result = check(send(text.slice(i, end), end === text.length))
      i = end
    } while (i < text.length)
    return result
  }
  function read(name) {
    const result = []
    for (;;) {
      const block = check(native.next(token, name))
      if (block === '.') return result.join('')
      if (block[0] !== '+') throw Error('本地引擎返回了无效数据块')
      result.push(block.slice(1))
    }
  }
  function createHash(algorithm) {
    if (algorithm !== 'sha256') throw Error('未知的摘要算法')
    return { update: text => ({ digest(format) {
      if (format !== 'hex') throw Error('无效的摘要格式')
      if (!native) throw Error('当前环境没有安卓离线引擎')
      return parts(text, (chunk, last) => native.digest(token, chunk, last))
    } }) }
  }
  function randomUUID() {
    const data = window.crypto.getRandomValues(new Uint8Array(16))
    data[6] = (data[6] & 15) | 64
    data[8] = (data[8] & 63) | 128
    return Array.from(data, (b,i) => ([4,6,8,10].includes(i) ? '-' : '') + b.toString(16).padStart(2,'0')).join('')
  }
  function randomInt(min, max) {
    const range = max - min, cap = 2 ** 32 - 2 ** 32 % range
    if (!(range > 0 && range <= 2 ** 32)) throw Error('无效随机范围')
    let value
    do { value = window.crypto.getRandomValues(new Uint32Array(1))[0] } while (value >= cap)
    return min + value % range
  }
  function same(a, b) {
    if (Object.is(a, b)) return true
    if (!a || !b || typeof a !== 'object' || typeof b !== 'object' || Array.isArray(a) !== Array.isArray(b)) return false
    const keys = Object.keys(a)
    return keys.length === Object.keys(b).length && keys.every(key => Object.hasOwn(b, key) && same(a[key], b[key]))
  }

  // Core paths are in-memory names only. Never pass a caller-supplied path to Java.
  const files = new Map()
  let sequence = 0
  const join = (...pieces) => pieces.join('/')
  const virtual = {
    mkdtempSync: () => 'request-' + (++sequence),
    writeFileSync(key, value) { files.set(key, value) },
    readFileSync(key) {
      if (Object.hasOwn(examples, key)) return examples[key]
      if (!files.has(key)) throw Error('缺少本次模拟数据 ' + key.split('/').pop())
      const source = files.get(key)
      return typeof source === 'function' ? source() : source
    },
    readdirSync: root => Object.keys(examples).filter(key => key.startsWith(root + '/')).map(key => key.slice(root.length + 1)),
    existsSync: key => files.has(key) || Object.hasOwn(examples, key),
    rmSync(dir) { for (const key of files.keys()) if (key.startsWith(dir + '/')) files.delete(key) }
  }
  // Each call is awaited by the generated adapter. Only the fixed engine operations
  // below can cross the app bridge. The desktop executable path is never executed.
  async function invoke(program, args, options) {
    if (!native) throw Error('当前环境没有安卓离线引擎')
    if (program !== '/core/../engine/gcsim.exe') throw Error('无效的模拟请求')
    const op = args.includes('-lab-rules') ? 'rules' : args.includes('-lab-eval') ? 'eval' :
      args.includes('-lab-live') ? 'live' : 'run'
    const flag = name => args.includes(name)
    const value = name => args[args.indexOf(name)+1]
    const seed = flag('-lab-seed') ? Number(value('-lab-seed')) : 0
    const input = op === 'run' ? JSON.stringify({
      seed, track: flag('-lab-track'), spatial: flag('-lab-spatial'), trace: flag('-lab-trace')
    }) : options.input
    check(native.reset(token))
    const put = (name, text) => parts(text, chunk => native.append(token, name, chunk))
    put('stdin', input)
    const from = name => virtual.readFileSync(join(options.cwd, name))
    if (op !== 'rules') put('config.txt', from(op === 'eval' ? 'case.txt' : 'config.txt'))
    if (flag('-blueprint')) put('blueprints.json', from('blueprints.json'))
    if (flag('-lab-trace')) put('query.json', from('query.json'))
    if (op === 'eval' && command === 'inventory') progress('试配测量 · 第 ' + (++evaluations) + ' 次')
    if (op === 'run' && (command === 'run' || command === 'debug')) progress('正在模拟战斗')
    check(native.launch(token, op))
    let status, delay = 8
    while ((status = check(native.poll(token))) === 'pending') {
      await waitForResult(delay)
      delay = Math.min(80, delay * 2)
    }
    const [code, ...names] = status.split(' ')
    if (code !== 'ok') throw Error('本地引擎状态无效')
    for (const name of names) {
      if (name === 'stdout' || name === 'stderr') continue
      files.set(join(options.cwd, name), () => read(name))
    }
    if (op === 'run' && (command === 'run' || command === 'debug')) progress('正在整理逐帧记录')
    return {status: 0, stderr: '', stdout: op === 'run' ? '' : read('stdout')}
  }

  const adapters = {
    'node:fs': virtual, 'node:path': {join,resolve:join}, 'node:os': {tmpdir:() => 'private'},
    'node:child_process': {spawnSync:invoke}, 'node:crypto': {createHash,randomInt,randomUUID},
    'node:util': {isDeepStrictEqual:same}
  }
  for (const [id, value] of Object.entries(adapters)) modules[id] = module => { module.exports = value }

  const bridge = require('./bridge.cjs')
  const liveEnemy = /* ROTATION_LIVE_ENEMY */
  async function trial(q) {
    const plan = {...q.plan, iterations:1}
    if (!Number.isSafeInteger(plan.fixedSeed)) throw Error('试演前请先设置固定种子')
    const driver = require('./live.cjs')
    const dir = virtual.mkdtempSync()
    try {
      virtual.writeFileSync(join(dir,'config.txt'),bridge.api.config(plan))
      const flags = ['-lab-live',...bridge.blueprintArgs(plan,dir)]
      const stops = q.requests || []
      if (!Array.isArray(stops) || stops.length > 600) throw Error('每次试演最多保留 600 个停点')
      const requests = stops.map(item => {
        const until = item.until === 'frames' ? '' : item.until || ''
        if (until === 'enemy' && !liveEnemy) throw Error('当前引擎尚不支持按敌人行动暂停')
        return {until, count:item.frames ?? 36000, next:item.next, who:item.who, detail:item.detail === true,
          ...(item.append ? driver.added(plan,item.append) : {})}
      })
      const input = JSON.stringify({seed:plan.fixedSeed,requests,compact:q.compact===true})
      const result = await invoke('/core/../engine/gcsim.exe',flags,{cwd:dir,input})
      const rows = result.stdout.trim().split('\n').map(line => driver.translate(plan,JSON.parse(line)))
      const last = rows.at(-1)
      if (!last || last.seq !== requests.length || last.id !== 'mobile') throw Error('试演停点与本次输入不一致')
      const response = {last, supportsEnemy:liveEnemy, ...(q.compact ? {} : {initial:rows[0],steps:rows.slice(1)})}
      if (q.describe) {
        const {inputLog,markerLog} = require('./input-report.cjs')
        response.events = [
          ...(last.receipts||[]).slice(-150).map(input => inputLog({frame:input.frame,logs:{input}})),
          ...(last.markers||[]).slice(-150).map(marker => markerLog({frame:marker.frame,char_index:last.row[0],logs:{marker}}))
        ].sort((a,b)=>a[0]-b[0])
      }
      return response
    } finally { virtual.rmSync(dir) }
  }
  // Price a shopping list using the same held stock, recipe costs and unknown
  // quantities as an inventory trial, without creating an artificial team.
  function budget(q) {
    const data = require('./inventory-read.cjs').data.materials
    const entries = Object.entries(q.cost || {})
    if (!Array.isArray(q.state?.items) || !entries.length) throw Error('请先填写材料需求')
    const valid = n => Number.isSafeInteger(n) && n >= 0 && n <= 2147483647
    for (const [key,n] of entries) {
      if (!Object.hasOwn(data,key) || !valid(n) || !n) throw Error('材料名称或需求数量不正确')
    }
    for (const item of q.state.items) {
      if (item.kind !== 'materials' || item.missing) continue
      if (!Object.hasOwn(data,item.key) || !['owned','expected','reserved'].includes(item.state) ||
          item.count !== null && !valid(item.count)) throw Error('库存中存在无效材料或数量')
    }
    return require('./inventory-budget.cjs').pay(q.state,[{cost:q.cost,xp:[]}],q.options)
  }
  const optimizer = ['panel-calibrate','levels','fields','bounds','optimize','fit-catalog','fit-measure','fit']
  const commands = ['capabilities','catalog','config','run','check','debug','manifest','rules','track','live',
    'enemy-behavior','artifact-stats','macro-source','macro','macro-probe','macro-compare','scene','tech','replay','inventory','avatarMember','mobile-character',
    'import','element-compare','release-proof','mobile-budget','rotation-advice',...optimizer]
  async function analyze(q) {
    const settings = q.settings || {}
    if (!['damage','timing','encounter'].includes(settings.focus) || q.desktopRecording || settings.events)
      throw Error('手机支持 DPS 对照、按键容错与走位复核')
    const track = !!q.plan?.interactive && q.plan.interactive.enabled !== false
    if (track && settings.focus !== 'encounter')
      throw Error('交互排轴请用走位复核或逐步试演')
    if (settings.focus === 'encounter' && (!track || settings.goal !== '走位规避'))
      throw Error('请在交互排轴上复核同一走位')
    return require('./rotation-advice.cjs').main(q, p => progress(p.stage + ' · ' + p.done + '/' + p.limit))
  }
  async function submit(q) {
    if (!q || !commands.includes(q.cmd)) throw Error('安卓离线版不支持此操作')
    if (q.cmd === 'capabilities') return {...await bridge.execute(q),runtime:'Android WebView',commands:commands.slice()}
    command = q.cmd
    evaluations = 0
    if (native) {
      token = native.begin()
      if (!token) throw Error('引擎忙或已关闭')
    }
    try {
      const result = q.cmd === 'rotation-advice' ? await analyze(q)
        : q.cmd === 'mobile-budget' ? budget(q) : q.cmd === 'live' ? await trial(q) : optimizer.includes(q.cmd)
        ? await require('./optimizer.cjs').main(q, p => progress(p.stage + ' · ' + p.done + '/' + p.limit))
        : await bridge.execute(q)
      if (native) check(native.poll(token))
      return result
    } finally {
      files.clear()
      if (native) native.release(token)
      token = 0
    }
  }
  // Requests are immutable snapshots. Serialize all operations because active
  // custom actors and sample files belong to a single desktop-core invocation.
  let tail = Promise.resolve()
  window.RotationCore = Object.freeze({
    execute(request) {
      let copy
      try { copy = structuredClone(request) } catch (e) { return Promise.reject(e) }
      const task = tail.then(() => submit(copy))
      tail = task.then(() => {}, () => {})
      return task
    }
  })
})()
