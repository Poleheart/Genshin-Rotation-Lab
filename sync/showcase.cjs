'use strict'
// The public profile is requested only after the user confirms a UID in the desktop app.
// No cookies, credentials, persistent cache, or redirects are used here.
function emit(type, data) {
  process.stdout.write(JSON.stringify({ type, data }) + '\n')
}
async function main(uid) {
  if (!/^[0-9]{9,10}$/.test(uid)) return emit('error', '请输入 9 或 10 位游戏 UID。')
  const signal = AbortSignal.timeout(18000)
  try {
    const res = await fetch('https://enka.network/api/uid/' + uid + '/', {
      headers: { 'User-Agent': 'RotationLab/0.8 (Windows; personal Genshin rotation planner)' },
      redirect: 'manual', signal
    })
    if (res.status !== 200) {
      await res.body?.cancel()
      const messages = {404:'未找到此 UID。', 429:'请求过于频繁，请稍后重试。', 424:'游戏服务暂时不可用。'}
      return emit('error', messages[res.status] || '展柜服务返回 ' + res.status + '，请稍后再试。')
    }
    let size = 0
    const chunks = []
    for await (const part of res.body) {
      size += part.byteLength
      if (size > 8 * 1024 * 1024) return emit('error', '展柜数据过大，已停止导入。')
      chunks.push(part)
    }
    const data = JSON.parse(Buffer.concat(chunks).toString('utf8'))
    const rows = data.avatarInfoList ?? []
    if (!Array.isArray(rows) || (data.uid != null && String(data.uid) !== uid))
      return emit('error', '返回数据与当前展柜不匹配。')
    emit('showcase', {uid, ttl:data.ttl ?? 60, rows})
  } catch (e) {
    emit('error', signal.aborted ? '请求超时，请稍后重试。' :
      e instanceof SyntaxError ? '展柜数据格式与当前版本不兼容。' : '无法连接数据源，请检查网络或稍后重试。')
  }
}
main(process.argv.length === 3 ? process.argv[2] : '')
