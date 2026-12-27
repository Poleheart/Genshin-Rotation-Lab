'use strict'
// 桌面桥只接受当前会话传入的内容；引擎侧不持有档案根目录与任何账号权限。
const reader=require('./inventory-read.cjs')
function handle(q) {
  switch(q.op) {
    case 'read':return reader.read(q.files,q.options)
    case 'trial':return require('./inventory-trial.cjs').trial(q.state,q.plans,q.options)
    case 'verify':{
      reader.check(q.candidate?.selection,'需要本机生成的候选')
      return require('./inventory-trial.cjs').trial(q.state,q.plans,q.options,q.candidate)
    }
    case 'materials':return reader.data.materials
    case 'csv':return {text:require('./inventory-merge.cjs').exportCsv(q.state)}
    case 'preview':{
      const {preview,apply}=require('./inventory-merge.cjs')
      const result=preview(q.state,q.files,q.options)
      if(result.batch.changes.length)result.state=apply(q.state,result,q.time)
      result.batch.changes=result.batch.changes.map(({item,...v})=>({...v,id:item.id}))
      return result
    }
    default:throw Error('未识别的背包操作')
  }
}
module.exports={handle}
