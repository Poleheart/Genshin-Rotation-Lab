'use strict';
// The Android views own all user interaction. Only data crosses this boundary.
(function () {
  const sink = window.RotationData;
  const chunk = 64 * 1024;
  let active = 0;
  window.labProgress = function (message) {
    if (active) sink.progress(active, String(message).slice(0, 128));
  };
  window.compute = async function (ticket) {
    active = ticket;
    try {
      let raw = '';
      for (let offset = 0; ;) {
        const part = sink.read(ticket, offset, chunk);
        if (part == null) return;
        if (part.length === 0) break;
        raw += part;
        offset += part.length;
      }
      const q = JSON.parse(raw);
      raw = '';
      const result = await window.RotationCore.execute(q);
      if (ticket !== active) return;
      const text = JSON.stringify(result === undefined ? null : result);
      if (text.length > sink.limit()) throw Error('本次逐帧详情超过设备内存预算，请缩短时长或在模拟设置关闭完整数据曲线后重试。');
      for (let at = 0; at < text.length;) {
        let end = Math.min(at + chunk, text.length);
        const ch = text.charCodeAt(end - 1);
        if (ch >= 0xD800 && ch < 0xDC00) end--;
        if (!sink.append(ticket, text.slice(at, end))) return;
        at = end;
      }
      sink.finish(ticket, '');
    } catch (error) {
      sink.finish(ticket, String(error && error.message || error).slice(0, 3000));
    } finally {
      if (ticket === active) active = 0;
    }
  };
  sink.ready(!!(window.RotationCore && window.RotationCore.execute));
})();
