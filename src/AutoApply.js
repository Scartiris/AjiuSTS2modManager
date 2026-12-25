// Apply only user edits. Simply scanning or opening a manager with a new mod
// must never modify the game's settings. A pending edit is flushed before launch.
let layoutTimer=0,layoutWrite=null,layoutTask=null,layoutError='',leavingWindow=false;
const autoApplyOn=()=>prefs.autoApply!==false;
const layoutNeeded=force=>changed()||!!(force&&M.length&&(newItems.length||master&&hasMLM()&&state.config.planDiff));
function autoApplySetting(){
 return '<div class="setting"><div><h3>'+uiT('自动应用 MOD 调整')+'</h3><div class="sub">'+uiT('开关、排序和切换播放集后自动写入游戏配置。写入前会备份，已命名的播放集单独保存。')+'</div></div>'+
   choice('autoApply',uiT(autoApplyOn()?'已开启':'已关闭'),autoApplyOn()?'gold':'')+'</div>'
}
function paintLayout(){
 const el=$('#apply'),auto=autoApplyOn(),pending=changed(),extra=layoutNeeded(true);
 const unavailable=!state.config.revision||!state.game||!M.length;
 let text=pending?'应用更改':'应用列表';
 if(auto)text=layoutWrite?'应用中':layoutError&&extra?'重试应用':pending?(state.running?'退出后应用':'待应用'):extra||unavailable?'自动应用':'已应用';
 el.innerHTML=icon(layoutError&&auto&&extra?'warn':layoutWrite?'reload':'check',17)+esc(uiT(text));
 el.disabled=unavailable||!!layoutWrite||auto&&(!extra||state.running);
 el.title=!auto?'':layoutError&&extra?layoutError:extra&&!pending?uiT('新增项目会在启动游戏前写入配置，也可以点击立即应用。'):uiT('开关和排序会自动应用，可在设置中关闭。');
 el.classList.toggle('pending',auto?pending||!!layoutError&&extra:extra);
 el.classList.toggle('autoSaved',auto&&!extra&&!layoutWrite);
 dirty(auto?pending||!!layoutWrite:pending&&current()!==baseline)
}
function scheduleLayout(){
 clearTimeout(layoutTimer);layoutError='';
 if(!autoApplyOn())return;
 paintLayout();
 if(changed()&&!state.running)layoutTimer=setTimeout(autoLayout,800)
}
function busyForLayout(){
 return [...requests.values()].some(r=>!['gameStatus','workshopInfo','covers','workshopDisk','workshopCheck','managerCheck'].includes(r.op))
}
function autoLayout(){
 if(!state||!autoApplyOn()||!changed()||state.running||layoutTask||layoutError)return;
 if(working||drag>=0||dragWriting||workshopReading||busyForLayout())return void(layoutTimer=setTimeout(autoLayout,400));
 flushLayout(false).catch(report)
}
async function commitLayout(force){
 const until=Date.now()+5000;
 while(layoutNeeded(force)){
   if(state.running)throw Error(uiT('游戏退出后将自动应用调整。'));
   if(!state.game||!state.config.revision||!M.length)throw Error(uiT('请在设置中确认游戏目录和游戏配置。'));
   while(busyForLayout()||workshopReading){
     if(Date.now()>until)throw Error(uiT('请等待上一项操作完成'));
     await new Promise(r=>setTimeout(r,70))
   }
   if(!layoutNeeded(force))break;
   if(state.running)throw Error(uiT('游戏退出后将自动应用调整。'));
   const snapshot=state,list=M,target=current();
   layoutWrite=api('applyFast',{revision:state.config.revision,enabled:master,order:order.slice()});
   paintLayout();
   let saved;
   try{saved=await layoutWrite}finally{layoutWrite=null}
   if(snapshot!==state||list!==M)throw Error(uiT('列表已变化，请重新扫描后核对。'));
   state.config=saved;
   newItems=[];missing=saved.items.filter(x=>!M.some(m=>modKey(m)===modKey(x)));
   if(live()!==target)throw Error(uiT('写入后的列表与目标不一致，请重新扫描后核对。'));
   layoutError='';force=false;
   // Keep the selection, scrolling, active playset and undo stack intact.
   if(active<0)baseline=live();
   if(current()===target){
     if(drag<0&&!dragWriting&&!modal.open){
       const y=$('#detail .inset')?.scrollTop||0;
       draw();if($('#detail .inset'))$('#detail .inset').scrollTop=y
     }
     break
   }
 }
 return true
}
async function flushLayout(force=false){
 clearTimeout(layoutTimer);
 if(layoutTask&&!await layoutTask)return false;
 if(!layoutNeeded(force))return true;
 if(layoutTask)return layoutTask;
 layoutError='';
 const task=commitLayout(force).catch(e=>{
   layoutError=e.message||uiT('写入游戏配置失败。');
   if(!state.running)notify(layoutError,true);
   return false
 }).finally(()=>{layoutTask=null;paintLayout()});
 layoutTask=task;
 return task
}
async function preserveLayout(alreadyTried=false){
 if(autoApplyOn()&&!layoutTask&&!changed())return true;
 // A pending in-game or externally edited list cannot be applied. Keep a
 // recoverable playset before leaving instead of overwriting somebody else's edits.
 if(!alreadyTried&&!layoutError&&await flushLayout()&&!changed())return true;
 if(!changed())return true;
 const stamp=current(),p=profile(nameFor(uiT('自动保留的调整')));
 const same=profiles.some(x=>x.enabled===p.enabled&&x.items.length===p.items.length&&
   x.items.every((m,i)=>identity(m)===identity(p.items[i])&&m.version===p.items[i].version));
 if(!same)await saveNew(p);
 if(current()!==stamp)return false;
 baseline=stamp;dirty(false);
 notify(uiT('调整已保留在播放集中，游戏配置未覆盖。'),false,5400);
 return true
}
async function refreshWithEdits(){
 if(!autoApplyOn()){
   if(!await mayLeave())return;
   adopt(await job(uiT('正在扫描 MOD…'),'scan'))
 }else{
   const prior=state;
   const retry=!await flushLayout()&&changed();
   const pending=retry?{items:order.map(i=>identity(M[i])),enabled:master}:null;
   if(retry&&!await preserveLayout(true))return;
   adopt(await job(uiT('正在扫描 MOD…'),'scan'));
   if(pending){
     const index=new Map(M.map((m,i)=>[identity(m),i]));
     if(prior.settings===state.settings&&prior.game===state.game&&state.config.modRevision&&
         prior.config.modRevision===state.config.modRevision&&pending.items.every(k=>index.has(k))){
       change(pending.items.map(k=>index.get(k)),pending.enabled)
     }else return notify(uiT('调整已保留在播放集中，游戏配置未覆盖。'),false,6000)
   }
 }
 notify(uiT('扫描完成 · ')+M.length+uiT(' 个 MOD')+(state.changes.pending?'　'+state.changes.history[0].total+uiT(' 项变化，可在工具中查看'):''))
}
window.chrome.webview.addEventListener('message',async e=>{
 if(e.data?.id!=='flushOnClose'||leavingWindow)return;
 leavingWindow=true;
 let ready=false;
 try{
   ready=await preserveLayout();
   await writing;
   ready=ready&&!layoutWrite&&(!changed()||baseline===current());
   if(ready)dirty(false)
 }catch(err){ready=false;report(err)}
 finally{leavingWindow=false;window.chrome.webview.postMessage({id:'',op:'closeReady',data:{ready}})}
});
