// Active Steam subscriptions have a separate life cycle from manager releases.
let workshopReport=null,workshopRun=null,workshopTimer=0,workshopNext=0,workshopRefresh=false,workshopReview=false,workshopReading=false;
let workshopDetached=new Set(),workshopLocalUntil=0,workshopReviewDisk='';
const isUnsubscribed=m=>!!m?.workshop&&workshopDetached.has(m.workshop);
let workshopNotice='',workshopRows=new Map(),workshopSession='',workshopEpoch=0,workshopLast=0,workshopPausedUntil=0;
const workshopMode=()=>['check','off','direct'].includes(prefs.workshopMode)?prefs.workshopMode:'auto';
const autoRequest=()=>['auto','direct'].includes(workshopMode());
const workshopChoices=()=>({auto:uiT('跟随 Steam 自动更新'),direct:uiT('主动请求更新'),check:uiT('仅检查，提醒我'),off:uiT('仅手动检查')});
const workshopInFlight=r=>['downloading','queued','finishing'].includes(r?.phase);
const workshopBlocked=r=>r?.waiting&&!r?.partialRefresh;
const workshopNeeds=r=>['available','retry','failed','waiting'].includes(r?.phase);
function workshopFlag(m){
 if(!m?.workshop)return false;
 const r=workshopRows.get(m.workshop);
 return r?workshopInFlight(r)||workshopNeeds(r):(!workshopReport?.items?.length&&!!((subscription(m)?.state||0)&56))
}
function workshopStats(){
 const rows=[...workshopRows.values()];
 return {total:rows.length,ok:rows.filter(r=>r.phase==='ok'||r.phase==='updated').length,
   downloading:rows.filter(workshopInFlight).length,need:rows.filter(workshopNeeds).length,
   failed:rows.filter(r=>r.phase==='failed'||r.phase==='retry').length,
   updated:rows.filter(r=>r.phase==='updated').length}
}
function workshopSummary(s=workshopStats()){
 if(state?.localOnly)return uiT('本地模式');
 const k=workshopReport?.status;
 if(workshopReview)return uiT('请核对变动');
 if(workshopReading)return uiT('刷新中');
 if(k==='game')return uiT('游戏中暂缓');
 if(k==='offline')return uiT('等待 Steam');
 if(k==='missing')return uiT('未找到游戏');
 if(workshopReport?.cached&&workshopReport.error)return uiT('连接已暂停');
 if(k==='cache')return uiT('等待本机记录');
 if(k==='error')return uiT('检查未完成');
 if(k==='busy'||k==='suspended')return uiT('稍后重试');
 if(s.downloading)return uiF('下载中 · {0}',s.downloading);
 if(workshopRun&&k!=='watch')return uiT('检查中…');
 if(s.need)return uiF('待更新 · {0}',s.need);
 if(workshopRefresh)return uiT('等待刷新');
 if(s.updated)return uiF('已更新 · {0}',s.updated);
 if(workshopDetached.size)return uiF('{0} 已订阅 · {1} 已退订',s.total,workshopDetached.size);
 if(s.total!==s.ok)return uiT('等待检查');
 if(k==='ready'&&workshopReport?.cached)return s.total?uiT('已同步本机记录'):uiT('本机无订阅记录');
 if(k==='ready'||k==='watch')return s.total?uiT('已是最新'):uiT('暂无订阅');
 if(workshopMode()==='off')return uiT('手动');
 return autoRequest()?uiT('自动更新'):uiT('自动检查')
}
function workshopTint(){
 const s=workshopStats();
 return workshopReview||s.failed?'red':workshopReport?.error||workshopDetached.size||s.downloading||s.need||workshopReport?.status==='error'?'amber':workshopReport?.status==='ready'&&s.total?'green':''
}
function workshopSetting(){
 return '<div class="setting"><div><h3>'+uiT('工坊 MOD 更新')+'</h3><div class="sub">'+esc(workshopChoices()[workshopMode()])+' · '+esc(workshopSummary())+'</div></div>'+choice('workshopUpdates',uiT('订阅更新'),'','steam')+'</div>'
}
function workshopStage(r){
 if(workshopReport?.cached&&r.phase==='ok')return uiT('本机已安装');
 const text={ok:'已是最新',updated:'已安装更新',available:'可更新',downloading:'正在下载',queued:'已排队',finishing:'等待 Steam 确认',retry:'等待重试',failed:'下载未完成',waiting:'等待安装'};
 return uiT(text[r.phase]||'等待检查')+(r.result>1?' · '+r.result:'')
}
function detachedBadge(m){
 if(!isUnsubscribed(m))return '';
 return btn('workshopUpdates',uiT('已退订'),'minus','wsRemoved',uiT('已退订，文件仍在。Steam 清理后会自动移出列表。'))
}
function detachedDetails(m){
 if(!isUnsubscribed(m))return '';
 return '<div class="wsDetachedDetail"><b>'+uiT('已退订，文件仍在')+'</b><p>'+uiT('这份文件不再参与自动更新。Steam 清理后会自动移出列表，播放集记录保留。')+'</p>'+btn('resubscribe',uiT('重新订阅…'),'steam','small')+'</div>'
}
function paintDetached(){
 if(drag>=0)return;
 for(const el of $$('.row[data-i]')){
    const m=M[+el.dataset.i],removed=isUnsubscribed(m);
    el.classList.toggle('wsRetired',removed);
    const badge=el.querySelector('.wsRemoved');
    if(removed&&!badge)el.querySelector('.tags')?.insertAdjacentHTML('afterbegin',detachedBadge(m));
    else if(!removed)badge?.remove()
 }
 if(M[selected]&&!!$('#detail .wsDetachedDetail')!==isUnsubscribed(M[selected])){
    let top=$('#detail .inset')?.scrollTop||0;details();
    if($('#detail .inset'))$('#detail .inset').scrollTop=top
 }
}
function workshopBadge(m){
 const r=workshopRows.get(m?.workshop);
 if(!r||r.phase==='ok'||r.phase==='updated')return '';
 return btn('workshopUpdates','','downfile','wsState '+(r.phase==='failed'?'red':'amber'),workshopStage(r))
}
let workshopListChanged=false;
function refreshDetachedRows(){
 if(!workshopListChanged||drag>=0||dragWriting)return;
 workshopListChanged=false;
 const panes=['#off .scroll','#on .scroll','#detail .inset'];
 const scroll=panes.map(k=>$(k)?.scrollTop||0);
 tagMods();draw();
 panes.forEach((k,i)=>{if($(k))$(k).scrollTop=scroll[i]})
}
function paintWorkshop(){
 refreshDetachedRows();
 const count=$('#detail .roomLink[data-do=workshopUpdates] b');
 if(count){count.textContent=workshopSummary();count.className=workshopTint()}
 const panel=$('#wsLive');
 if(modal.open&&panel)fillWorkshopPanel();
 if(drag>=0)return;
 paintDetached();
 for(const line of $$('.row[data-i]')){
   const r=workshopRows.get(M[+line.dataset.i]?.workshop);
   const old=line.querySelector('.wsState');
   if(!r||r.phase==='ok'||r.phase==='updated'){old?.remove();continue}
   if(old&&old.title===workshopStage(r))continue;
   old?.remove();
   line.querySelector('.wsShort')?.insertAdjacentHTML('beforebegin',workshopBadge(M[+line.dataset.i]))
 }
}
function workshopAccept(r){
 const prior=[...workshopDetached].join();
 workshopReport=r;
 if(['ready','pending','watch'].includes(r.status)){
   workshopRows=new Map((r.items||[]).map(x=>[x.id,x]));
   if(Array.isArray(r.detached)){
     workshopDetached=new Set(r.detached.filter(id=>M.some(m=>m.workshop===id)));
     for(const id of workshopDetached)if(state.subscribed)delete state.subscribed[id]
   }
   for(const [id,row] of workshopRows){
     const saved=state.subscribed?.[id];
     if(saved)saved.state=row.flags
   }
 }
 if(prior!==[...workshopDetached].join()){
   state.detached=[...workshopDetached];
   workshopListChanged=true
 }
 if(drag<0)refreshDetachedRows();
 paintWorkshop()
}
window.chrome.webview.addEventListener('message',e=>{
 if(e.data?.id==='workshopProgress'&&workshopRun&&workshopRun.epoch===workshopEpoch)workshopAccept(e.data.data)
});
function workshopDelay(ms){
 clearTimeout(workshopTimer);
 const follow=Date.now()<workshopLocalUntil;
 if(state&&!state.localOnly&&state.game&&(workshopMode()!=='off'||workshopDetached.size||workshopRefresh||follow))
   workshopTimer=setTimeout(()=>watchWorkshop().catch(()=>workshopDelay(30000)),Math.min(ms,follow?1500:workshopMode()==='off'||workshopReport?.status==='game'?20000:3200))
}
function workshopAfterScan(){
 const at=state.game+'\n'+state.settings;
 if(at!==workshopSession){
   workshopFacts.clear();downloadLabels.clear();
   connectedForArt=false;workshopLocalUntil=0;workshopPausedUntil=0;
   workshopSession=at;workshopNotice='';workshopRows.clear();workshopReport=null;workshopLast=0;workshopNext=0
 }
 workshopListChanged=false;
 workshopDetached=new Set(state.detached||[]);
 workshopEpoch++;workshopRefresh=false;workshopReview=false;workshopReviewDisk='';
 if(!workshopNext||Date.now()-workshopLast>30000||['suspended','busy'].includes(workshopReport?.status))workshopNext=0;
 workshopDelay(2200);paintWorkshop()
}
function workshopIdle(allowPanel=false){
 return !working&&!clientArtBusy&&!dragWriting&&drag<0&&$('#veil').hidden&&pop.hidden&&floatMenu.hidden&&
    (!modal.open||allowPanel&&!!$('#wsLive'))&&Date.now()>=workshopPausedUntil
}
async function watchWorkshop(){
 if(!state||state.localOnly||!state.game)return;
 if(workshopReading||workshopRun||!workshopIdle(true))return workshopDelay(4200);
 if(workshopRefresh&&!workshopReview&&workshopIdle()&&!workshopBlocked(workshopReport)){
   await refreshWorkshopFiles();
   return workshopDelay(workshopRefresh||!workshopNext?1200:3200)
 }
 const epoch=workshopEpoch;
 const probe=await api('workshopDisk');
 if(epoch!==workshopEpoch)return;
 if(!probe||workshopRun)return workshopDelay(5000);
 if(workshopReview&&probe.disk&&workshopReviewDisk&&probe.disk!==workshopReviewDisk){
   workshopReview=false;workshopNext=0
 }
 if(!probe.running&&probe.release?.stamp&&probe.release.stamp!==state.release?.stamp&&workshopIdle()&&!coverTask){
   if(probe.release.version||!state.version){
     state.release=probe.release;state.version=probe.release.version;
     draw();notify(uiT('游戏分支或版本已变化，已重新核对当前列表。'))
   }
 }
 if(probe.connected&&!connectedForArt){
    connectedForArt=true;
    if(prefs.clientAuto===true&&prefs.autoCovers!==false&&coverStats().missing&&!modal.open)planCovers()
 }else if(!probe.connected)connectedForArt=false;
 if(!probe.running&&!probe.settling&&!workshopReview&&probe.cleaned&&!workshopReport?.waiting){
   workshopRefresh=true;
   if(workshopIdle())await refreshWorkshopFiles();
   return workshopDelay(3200)
 }
 if(workshopMode()==='off'){
   if(Date.now()<workshopLocalUntil&&!probe.running&&probe.disk&&probe.disk!==state.workshopDisk)workshopRefresh=true;
   return workshopDelay(22000)
 }
 if(!gameTransition)gameStatus(probe.running);
 if(!probe.running&&!probe.steam&&!probe.settling&&probe.disk&&probe.disk!==state.workshopDisk&&!workshopReview){
   await checkWorkshop('background');return
 }
 if(probe.running||!probe.steam){
    const status=probe.running?'game':'offline';
    if(workshopReport?.status!==status){workshopAccept({status});workshopNext=0}
    return workshopDelay(17000)
 }
 const diskChanged=probe.disk&&probe.disk!==state.workshopDisk&&probe.disk!==workshopReport?.disk;
 if(diskChanged||Date.now()>=workshopNext||workshopReport?.status==='game'){
    if(!workshopIdle(true))return workshopDelay(3400);
    await checkWorkshop('background')
 }else workshopDelay(22000)
}
async function checkWorkshop(reason='check'){
 if(workshopRun||workshopReading||!state)return;
 if(reason==='background'&&workshopMode()==='off')return;
 clearTimeout(workshopTimer);
 const run={epoch:workshopEpoch};workshopRun=run;
 let delay=21000;
 paintWorkshop();
 try{
   const r=await api('workshopCheck',{reason,confirm:reason==='once'});
   if(run.epoch!==workshopEpoch)return;
   workshopRun=null;
   workshopLast=Date.now();
   workshopAccept(r);
   const s=workshopStats();
   if(r.status==='ready'||r.status==='cache'){
     const localWait=s.downloading?3500:s.need?8000:15000;
     workshopNext=Date.now()+(r.cached?localWait:s.failed?185000:s.need?180000:1200000);
     if(r.cached)delay=localWait;
     if(r.cached&&r.error)connectedForArt=false;
     if(!r.cached&&r.status==='ready'&&!connectedForArt){
        connectedForArt=true;
        if(prefs.clientAuto===true&&prefs.autoCovers!==false&&coverStats().missing&&!modal.open)planCovers()
     }
     if(!workshopReview&&!workshopBlocked(r)&&(r.changed||r.disk&&r.disk!==state.workshopDisk||r.newFiles)){
        workshopRefresh=true;
        if(workshopIdle()&&!r.settling)await refreshWorkshopFiles();
        else delay=1400
     }
     const pendingLabel=[...workshopRows.values()].filter(workshopNeeds).map(i=>i.id).sort().join(',');
     const lastNotice=workshopNotice;
     if(!modal.open&&!working&&!workshopRefresh){
       workshopNotice=pendingLabel;
       if(s.failed&&autoRequest())notify(uiT('部分工坊下载未完成，稍后自动重试。'),true);
       else if(s.need&&workshopMode()==='check'&&lastNotice!==pendingLabel)notify(uiF('有 {0} 个工坊项目待更新。',s.need),false,5000)
     }
   }else{
     const again={game:15000,offline:90000,busy:4500,suspended:5200,pending:45000,missing:60000,error:180000};
     const ms=again[r.status]||60000;
     workshopNext=Date.now()+ms;delay=Math.min(ms,22000);
   }
 }catch(e){
   if(run.epoch===workshopEpoch){
     workshopAccept({status:'error',error:e.message});workshopNext=Date.now()+180000
   }
 }finally{
   if(workshopRun===run)workshopRun=null;
   paintWorkshop();
   if(run.epoch===workshopEpoch)workshopDelay(delay)
 }
}
// Keep current config and edits in memory. The scan only commits if all identities
// can be mapped. An update that renames an ID must be reviewed explicitly.
function rebaseWorkshop(result){
 const map=result.indexMap;
 const kept=map.filter(n=>n>=0);
 if(map.length!==M.length||new Set(kept).size!==kept.length||
    map.some((n,i)=>n===-1?!M[i].workshop:!result.mods[n]||identity(M[i])!==identity(result.mods[n])))throw Error(uiT('请核对变动'));
 const remap=list=>list.map(i=>map[i]).filter(n=>n>=0);
 const b=JSON.parse(baseline);
 const newBase=JSON.stringify([b[0],...remap(b.slice(1))]);
 const tops=['#off .scroll','#on .scroll','#detail .inset'].map(k=>$(k)?.scrollTop||0);
 const focus=document.activeElement?.closest('.row')?.dataset.i;
 const mapUndo=list=>list.map(([on,indices,...extra])=>[on,remap(indices),...extra]);
 order=remap(order);undo=mapUndo(undo);redo=mapUndo(redo);baseline=newBase;
 if(selected>=0)selected=map[selected];
 if(anchor>=0)anchor=map[anchor];
 selection=new Set(remap([...selection]));
 if(!selection.size){selectionSide='';anchor=-1}
 M=state.mods=result.mods;
 if(result.release){state.release=result.release;state.version=result.release.version}
 workshopDetached=new Set(result.detached||[]);state.detached=[...workshopDetached];
 if(workshopReport)workshopReport.detached=state.detached;
 state.workshopDisk=result.disk;state.workshops=result.workshops;
 state.audit=result.audit;state.changes=result.changes;
 state.warnings=[...new Set([...(state.configNotes||[]),...result.warnings])];
 newItems=M.map((_,i)=>i).filter(i=>!state.config.items.some(x=>modKey(x)===modKey(M[i])));
 missing=state.config.items.filter(x=>!M.some(m=>modKey(m)===modKey(x)));
 indexDuplicates();warnings=scanNotices();setCovers(result.covers);tagMods();
 draw();
 if(focus!==undefined)$('.row[data-i="'+map[+focus]+'"]')?.focus({preventScroll:true});
 ['#off .scroll','#on .scroll','#detail .inset'].forEach((k,i)=>{if($(k))$(k).scrollTop=tops[i]});
 planCovers();
 if(changed()&&autoApplyOn())scheduleLayout();
}
async function refreshWorkshopFiles(){
 if(workshopReading||workshopRun||!workshopRefresh||workshopReview)return;
 // Cover queries operate on a snapshot. Slow artwork requests must not block new subscriptions.
 if(!workshopIdle()||[...requests.values()].some(r=>r.op!=='covers'&&r.op!=='managerCheck')||workshopBlocked(workshopReport))return;
 workshopReading=true;
 try{
   const result=await job(uiT('正在刷新已更新的工坊 MOD…'),'workshopRefresh');
   if(result.status==='later'||result.status==='game'){workshopNext=0;workshopRefresh=false;return}
   if(result.status!=='ready'){
     workshopReview=true;workshopReviewDisk=result.disk||'';notify(uiT(autoApplyOn()?'有 MOD 改名或移除。已先保留当前调整，请稍后再刷新核对。':'有 MOD 改名或移除。已保留当前列表，请保存后按 F5 核对。'),true);return
   }
   const priorIds=new Set(M.map(m=>m.workshop).filter(Boolean));
   const added=new Set(result.mods.map(m=>m.workshop).filter(id=>id&&!priorIds.has(id))).size;
   rebaseWorkshop(result);workshopRefresh=false;workshopReviewDisk='';
   const n=workshopStats().updated;
   if(added)notify(uiF('已发现 {0} 个新工坊项目。可在未启用列表查看。',added),false,5000);
   else if(result.indexMap.includes(-1))notify(uiT('Steam 已移除工坊文件，其他 MOD 的顺序已保留。'),false,4600);
   else if(n||result.changes?.pending)notify(n?uiF('Steam 已更新 {0} 个项目，已保留加载顺序。',n):uiT('已刷新工坊文件，加载顺序已保留。'),false,5200)
 }catch(e){
   workshopReview=true;
   notify(uiT(autoApplyOn()?'自动刷新未完成，当前调整已保留。请稍后重试。':'自动刷新未完成，请保存当前列表后按 F5。'),true)
 }finally{workshopReading=false;paintWorkshop()}
}
async function stopWorkshop(){
 workshopEpoch++;clearTimeout(workshopTimer);
 if(workshopRun)await api('workshopStop');
 workshopRun=null
}
function workshopAfterSteam(kind,r){
 const ids=r.successful||[];
 if(!ids.length)return;
 const active=Array.isArray(r.active)?new Set(r.active):null;
 for(const row of r.rows||[])workshopRows.set(row.id,row);
 if(active){
   for(const id of workshopRows.keys())if(!active.has(id))workshopRows.delete(id);
   for(const id of active)if(!workshopRows.has(id))workshopRows.set(id,{id,phase:'checking',flags:1})
 }
 for(const id of ids){
   if(kind==='unsubscribe'){
      workshopRows.delete(id);
      if(M.some(m=>m.workshop===id))workshopDetached.add(id);
      if(state.subscribed)delete state.subscribed[id]
   }else{
      workshopDetached.delete(id);
      workshopRows.set(id,{id,phase:'queued',flags:33})
   }
 }
 state.detached=[...workshopDetached];
 workshopReport={status:'ready',items:[...workshopRows.values()],detached:state.detached,checkedAt:''};
 workshopLocalUntil=Date.now()+90000;workshopNext=0;
 tagMods();draw();paintWorkshop();workshopDelay(550)
}
async function workshopBeforeLaunch(){
 const s=workshopStats();
 if(!s.downloading&&!workshopRefresh&&!workshopReview&&!s.need&&!order.some(i=>isUnsubscribed(M[i]))){
   workshopPausedUntil=Date.now()+18000;return true
 }
 const n=await box(uiT('检查工坊更新'),'<p>'+esc(workshopSummary())+'</p><p>'+(order.some(i=>isUnsubscribed(M[i]))?uiT('已启用列表中有已退订的工坊项目，文件可能随时被 Steam 移除。'):uiT('建议等 Steam 完成下载并刷新列表后再进游戏，尤其是准备联机时。'))+'</p>',[['close',uiT('返回')],['launch',uiT('仍然启动')],['show',uiT('查看更新'),'gold']]);
 if(n==='show')await workshopPanel();
 if(n!=='launch')return false;
 workshopPausedUntil=Date.now()+18000;return true
}

function workshopCard(r){
 const rows=M.filter(m=>m.workshop===r.id),m=rows.find(m=>m.image)||rows[0];
 const name=bestTitle(workshopFacts.get(r.id)?.title,m?.online?.title,state.subscribed?.[r.id]?.title,downloadLabels.get(r.id),m?.name)||uiF('工坊项目 {0}',r.id);
 const iconBox=m?thumb(m):'<div class="wsPlaceholder">'+icon('steam',19)+'</div>';
 const stage=workshopStage(r);
 const size=(workshopInFlight(r)&&r.total>0)?humanBytes(r.done)+' / '+humanBytes(r.total):'';
 const pct=size?Math.min(100,Math.floor(r.done*100/r.total)):0;
 const color=workshopInFlight(r)?'gold':r.phase==='failed'||r.phase==='retry'?'red':workshopNeeds(r)?'amber':'green';
 const ver=rows.map(x=>x.version?version(x):'').filter(Boolean).join(' · ');
 const line=size||r.phase==='updated'&&workshopRefresh?'':ver;
 return '<button class="wsItem" type="button" data-choice="page-'+esc(r.id)+'" title="'+esc(name+'  ·  '+uiT('在 Steam 中打开此 MOD'))+'">'+iconBox+
 '<span class="wsName"><b>'+esc(name)+'</b><small>#'+esc(r.id)+(line?'　'+line:'')+'</small>'+
 (size?'<progress value="'+pct+'" max="100"></progress>':'')+'</span>'+
 '<span class="wsPhase '+color+'">'+esc(stage)+(size?' '+pct+'%<small>'+esc(size)+'</small>':'')+'</span>'+icon('link',13)+'</button>'
}
function workshopHint(){
 const k=workshopReport?.status;
 if(workshopReview)return uiT(autoApplyOn()?'有 MOD 改名或移除。当前调整已保留，请稍后刷新核对。':'有 MOD 改名或移除。已保留当前列表，请保存后按 F5 核对。');
 if(k==='offline')return uiT('请保持 Steam 登录并联网。离线时仍能管理本地列表。');
 if(k==='game')return uiT('游戏运行期间不发起下载请求。退出游戏后将继续自动检查。');
 if(k==='missing')return uiT('请先在设置中选择游戏。');
 if(workshopReport?.error)return uiNative(workshopReport.error);
 if(k==='cache')return uiT('暂时无法确认本机订阅。请确认 Steam 已登录，也可点下方按钮实时检查。');
 if(k==='error')return uiT('暂时无法读取工坊下载状态。');
 if(workshopRefresh)return uiT('已检测到文件变动。关闭此窗口后自动刷新，保留加载顺序。');
 if(k==='pending'||k==='watch')return uiT('下载由 Steam 安排。可关闭此窗口，安装完成后列表会自动刷新。');
 if(k==='busy'||k==='suspended')return uiT('正在使用 Steam 的其他功能，稍后再查。');
 if(workshopRun)return uiT('正在读取 Steam 订阅和下载状态…');
 if(workshopStats().failed)return autoRequest()?uiT('部分工坊下载未完成，稍后自动重试。'):uiT('可在 Steam 下载页核对排队状态。');
 if(workshopMode()==='off')return uiT('管理器只在你点击检查时连接。Steam 自带的更新仍然有效。');
 if(workshopReport?.cached||!workshopReport&&autoRequest())return workshopMode()==='check'?
    uiT('根据本机记录提醒更新。点击检查可连接 Steam 核对订阅。'):
    uiT('Steam 负责自动下载，管理器跟踪本机记录并刷新列表。点击检查可连接客户端核对更新。');
 return autoRequest()?uiT('已订阅的项目有更新时，自动交给 Steam 下载并刷新列表。'):uiT('自动检查已有订阅。下载由你或 Steam 发起。')
}
function fillWorkshopPanel(){
 const live=$('#wsLive');if(!live)return;
 const summary=workshopStats(),r=workshopReport;
 const online=r&&['ready','watch','pending'].includes(r.status);
 const values=[summary.total,summary.ok,summary.downloading,summary.need];
 const labels=[r?.cached?'本机项目':'已订阅','已就绪','下载 / 排队','待处理'];
 live.querySelector('.wsStats').innerHTML=labels.map((t,n)=>'<div><b>'+(online?values[n]:'—')+'</b><small>'+uiT(t)+'</small></div>').join('');
 const status=live.querySelector('.wsSummary');status.className='wsSummary '+workshopTint();status.textContent=workshopSummary(summary);
 live.querySelector('.wsTime').textContent=r?.checkedAt?uiT(r.cached?'本机记录':'上次检查')+'　'+r.checkedAt:uiT('Steam 创意工坊');
 live.querySelector('.wsHint').textContent=workshopHint();
 const extra=$('#wsDetached');extra.hidden=!workshopDetached.size;
 if(workshopDetached.size){
    extra.innerHTML='<b>'+esc(uiF('已退订，文件仍在 · {0}',workshopDetached.size))+'</b>'+
     [...workshopDetached].map(id=>{
       const i=M.findIndex(m=>m.workshop===id);
       return i<0?'':choice('find-'+i,M[i].online?.title||M[i].name,'plain small')
     }).join('')
 }
 const grid=$('#wsResults'),top=grid.scrollTop,term=$('#wsFilter').value.toLowerCase().trim();
 const priority={downloading:0,queued:1,finishing:2,failed:3,retry:4,available:5,waiting:6,updated:7,ok:8};
 const results=online?[...workshopRows.values()].filter(i=>!term||i.id.includes(term)||[state.subscribed?.[i.id]?.title,workshopFacts.get(i.id)?.title,downloadLabels.get(i.id)].join(' ').toLowerCase().includes(term)||
     M.some(m=>m.workshop===i.id&&[m.name,m.id,m.online?.title].join(' ').toLowerCase().includes(term)))
    .sort((a,b)=>priority[a.phase]-priority[b.phase]):[];
 grid.innerHTML=results.length?results.map(workshopCard).join(''):'<div class="wsEmpty">'+icon('steam',24)+esc(online&&term?uiT('没有匹配的 MOD'):workshopSummary(summary))+'</div>';
 grid.scrollTop=top;
 const test=$('#wsCheck');
 test.disabled=!!workshopRun||workshopReading;
 test.textContent=workshopRun?uiT('检查中…'):autoRequest()?uiT('检查并更新'):uiT('检查更新');
 const once=$('#wsOnce');
 once.hidden=autoRequest()||!online||!summary.need;
 once.disabled=!!workshopRun||workshopReading;
 $('#wsMethod').value=workshopMode();
}
async function workshopPanel(){
 if(state?.localOnly)return startupReport();
 const options=Object.entries(workshopChoices()).map(([k,label])=>'<option value="'+k+'">'+esc(label)+'</option>').join('');
 const html='<div id="wsLive" data-room><div class="wsHeader"><div class="hubCat"></div><div class="grow"><small class="wsTime"></small><strong class="wsSummary" aria-live="polite"></strong></div><select id="wsMethod" aria-label="'+uiT('更新方式')+'">'+options+'</select></div>'+
 '<div class="wsStats"></div><p class="wsHint sub"></p><div id="wsDetached" hidden></div>'+
 '<div class="wsCommands"><div class="search">'+icon('search')+'<input id="wsFilter" aria-label="'+uiT('搜索订阅')+'" type="search" placeholder="'+uiT('搜索名称或工坊编号')+'"></div>'+
 '<button id="wsCheck" class="gold"></button><button id="wsOnce" class="primary" hidden>'+uiT('更新这些项目')+'</button></div><div id="wsResults"></div>'+
 '<p class="wsExplain sub">'+uiT('本机记录按所选游戏配置显示，未选账号时仅列出安装记录。实时检查会连接已登录的 Steam。')+'</p></div>';
 const prompt=box(uiT('工坊 MOD 更新'),html,[['history',uiT('更新记录')],['downloads',uiT('Steam 下载')],['close',uiT('完成'),'gold']]);
 modal.classList.add('wsDialog');
 fillWorkshopPanel();
 $('#wsFilter').oninput=()=>{$('#wsResults').scrollTop=0;fillWorkshopPanel()};
 $('#wsCheck').onclick=()=>checkWorkshop('check').catch(report);
 $('#wsOnce').onclick=()=>{
   const b=document.createElement('button');b.hidden=true;b.dataset.choice='once';$('#wsLive').append(b);b.click()
 };
 $('#wsMethod').onchange=async e=>{
   const mode=e.target.value;
   if(!['auto','off','check','direct'].includes(mode))return;
   if(mode==='direct'&&workshopMode()!=='direct'){
     e.target.value=workshopMode();
     const b=document.createElement('button');b.hidden=true;b.dataset.choice='direct';$('#wsLive').append(b);b.click();return
   }
   e.target.disabled=true;
   try{
     await stopWorkshop();
     await persist(profiles,hidden,{workshopMode:mode});
     workshopNext=0;
     if(mode!=='off')workshopDelay(200);
     else {
       if(workshopReport?.status==='watch')workshopReport.status='pending';
       if(workshopReport)workshopReport.waiting=false;
       workshopDelay(2000)
     }
   }catch(e){notify(e.message,true)}
   finally{const control=$('#wsMethod');if(control)control.disabled=false;paintWorkshop()}
 };
 const a=await prompt;
 if(a==='direct'){
   if(await confirmBox(uiT('允许后台连接 Steam？'),uiT('开启后，每次打开管理器都会连接 Steam 检查并请求下载。若 Steam 曾出现注册表权限提示，请保留默认的跟随更新方式。'),uiT('开启主动更新'))){
     await stopWorkshop();
     await persist(profiles,hidden,{workshopMode:'direct'});
     workshopNext=0;checkWorkshop('check').catch(report)
   }
   return workshopPanel()
 }
 if(a==='once'){
   if(await confirmBox(uiT('更新已订阅的工坊 MOD？'),uiT('仅请求 Steam 下载本游戏中需要更新的订阅。不改变自动更新设置。'),uiT('请求更新')))checkWorkshop('once').catch(report);
   return workshopPanel()
 }
 if(a.startsWith('find-')){jump(+a.slice(5));return}
 if(workshopRefresh&&!workshopReview&&!workshopRun)await refreshWorkshopFiles();
 if(connectedForArt&&prefs.autoCovers!==false&&prefs.clientAuto===true&&coverStats().missing)planCovers();
 if(a==='history')return changesBox();
 if(a==='downloads')return api('open',{kind:'downloads'});
 if(a.startsWith('page-'))return api('open',{kind:'externalWorkshop',id:a.slice(5)})
}
// Returning from Steam should catch an external subscription change sooner than the next
// periodic check, without opening a Steam session for every brief window switch.
let workshopAway=0;
window.addEventListener('blur',()=>{workshopAway=Date.now()});
window.addEventListener('focus',()=>{
 if(!state||!workshopAway||workshopMode()==='off'||workshopRun||workshopReading)return;
 const away=Date.now()-workshopAway;workshopAway=0;
 if(away<3500)return;
 if(Date.now()-workshopLast>75000)workshopNext=0;
 workshopDelay(1000)
});
