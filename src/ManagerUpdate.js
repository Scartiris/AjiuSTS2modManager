// Desktop client updates are separate from Steam subscriptions and creator submissions.
let releaseState=null,releaseTask=null,releaseProgress=null,updateOpening=false;
const updateNotice=kind=>({updated:uiF('管理器已更新到 v{0}，播放集与设置已保留。',MANAGER_VERSION),restored:uiT('新版未正常打开，已恢复上一版。'),failed:uiT('管理器未能更新，已保留原版本。'),unconfirmed:uiT('尚未确认新版启动，上一版仍保存在更新目录中。')})[kind]||'';
function updateBadge(){
 const x=releaseState,s=$('header [data-do=settings]');
 if(!s)return;
 const available=x?.available&&!x.ignored;
 s.classList.toggle('managerDot',!!available);
 s.title=available?uiF('管理器 v{0} 可更新',x.version):uiT('设置');
 let flag=$('#updateFlag');
 if(!flag){
   flag=document.createElement('button');flag.id='updateFlag';flag.dataset.do='managerUpdates';
   $('header .tools.right').insertBefore(flag,$('#metrics'))
 }
 flag.hidden=!available;
 if(available){
   flag.innerHTML=icon(x.downloaded?'check':'downfile',15)+'<span>v'+esc(x.version)+'</span>';
   flag.title=s.title;flag.setAttribute('aria-label',s.title)
 }
}
function updateSettingRow(){
 const a=releaseState;
 let copy=a?.managedBy==='steam'?uiT('由 Steam 创意工坊更新'):a?.managedBy==='author'?uiT('工坊上传包已保护'):a?.available?uiF('管理器 v{0} 可更新',a.version):a?.connected?uiT('检查更新与设置自动更新'):uiT('连接作者的更新源');
 return '<div class="setting releaseSetting"><div><h3>'+uiT('管理器本体更新')+'</h3><div class="sub">'+esc(copy)+'</div></div>'+choice('manager',uiT('管理器更新'),a?.available?'gold':'','reload')+'</div>'
}
function syncReleaseStatus(data){releaseState=data;updateBadge();return data}
async function runRelease(op,value=''){
 if(releaseTask)return releaseTask;
 releaseProgress=null;
 const task=api(op,{value}).then(syncReleaseStatus).finally(()=>{releaseTask=null});
 releaseTask=task;
 return task
}
async function startManagerChecks(){
 if(state?.localOnly)return;
 await api('managerReady');
 let x=await runRelease('managerStatus');
 if(x.notice){
    notify(updateNotice(x.notice),x.notice!=='updated',5600);
    await api('managerNoted')
 }
 if(x.mode==='manual'||!x.connected)return;
 x=await runRelease('managerCheck','auto');
 if(x.available&&!x.ignored&&!modal.open&&!working){
   const msg=x.scheduled?uiF('v{0} 已就绪，下次启动时自动安装。',x.version):uiF('发现管理器 v{0}。点击设置中的“管理器更新”查看。',x.version);
   notify(msg,false,7000)
 }
}
window.chrome.webview.addEventListener('message',e=>{
 if(e.data?.id!=='managerProgress')return;
 releaseProgress=e.data.data;drawReleaseProgress()
});
function drawReleaseProgress(){
 const r=releaseProgress,box=$('#releaseRun');
 if(!r||!box||!modal.open)return;
 box.querySelector('strong').textContent=uiNative(r.label);
 const meter=box.querySelector('progress'),readout=box.querySelector('small');
 if(r.total>0){
   meter.max=r.total;meter.value=r.bytes;
   readout.textContent=humanBytes(r.bytes)+' / '+humanBytes(r.total)+'　'+Math.floor(r.bytes*100/r.total)+'%'
 }else{meter.removeAttribute('value');readout.textContent=uiT('可随时取消，现有程序会保留。')}
}
async function awaitRelease(task){
 let complete=false;
 let prompt=box(uiT('管理器本体更新'),'<div id="releaseRun"><div class="hubCat"></div><strong>'+uiT('正在检查管理器更新…')+'</strong><progress></progress><small>'+uiT('可随时取消，现有程序会保留。')+'</small></div>',[['close',uiT('取消')]]);
 drawReleaseProgress();
 prompt.then(()=>{if(!complete&&releaseTask)api('managerCancel').catch(()=>{})});
 try{return await task}finally{complete=true;if(modal.open&&$('#releaseRun'))$('#modal .modalFoot button').click()}
}
function channelSource(x){
 return '<div class="channelOrigin"><span>'+icon(x.local?'folder':'globe',16)+uiT(x.local?'同步目录':'主更新源')+'</span><code>'+esc(x.source)+'</code>'+
  (x.mirror?'<span>'+icon('link',16)+uiT('备用更新源')+'</span><code>'+esc(x.mirror)+'</code>':'')+'</div>'
}
async function setUpdateChannel(){
 let code='';
 while(true){
   let html='<div class="releaseLink"><div class="authorWelcome"><div class="hubCat"></div><div><div class="smallKicker">阿九大魔王　✦　Mod Manager</div><strong>'+uiT('一次连接，后续在原地更新')+'</strong></div></div><p>'+
    uiT('粘贴作者提供的更新码。随首次安装包附带更新源时，管理器会自动连接。')+'</p><label for="releaseCode">'+uiT('作者更新码')+'</label><textarea id="releaseCode" spellcheck="false" maxlength="16384" placeholder="SMD1-…">'+esc(code)+'</textarea><p class="sub">'+
    uiT('也可以选择已同步到本机的发版目录。只读取经过阿九签名的清单和更新包。')+'</p></div>';
   const prompt=box(uiT('连接更新源'),html,[['close',uiT('返回')],['pick',uiT('选择同步目录')],['code',uiT('验证更新码'),'gold']]);
   modal.classList.add('releaseDialog');
   const control=$('#releaseCode'),check=$('#modal [data-choice=code]');
   control.oninput=()=>{check.disabled=!control.value.trim()};control.oninput();
   const a=await prompt;
   code=control.value.trim();
   if(a==='close')return false;
   let origin;
   try{origin=await api(a==='pick'?'managerFolder':'managerPreview',{value:code})}
   catch(e){await box(uiT('无法连接此更新源'),'<p class="red">'+esc(e.message)+'</p>');continue}
   if(!origin)continue;
   const answer=await box(uiT('确认连接更新源'),'<div class="releaseLink"><div class="updateTrust">'+icon('shield',17)+uiT('已验证作者签名')+'</div>'+channelSource(origin)+'<p class="sub">'+uiT('只检查管理器版本，不上传 MOD 列表、Steam 账号或本机路径。可随时在这里断开。')+'</p></div>',[['close',uiT('返回')],['connect',uiT('连接并检查'),'gold']]);
   if(answer!=='connect')continue;
   await runRelease('managerBind',origin.id);
   await awaitRelease(runRelease('managerCheck'));
   return true
 }
}
function updateMethod(mode){
 return {notify:uiT('自动检查，提醒我'),auto:uiT('自动下载，下次启动安装'),manual:uiT('仅手动检查')}[mode]||''
}
function updateMethodNote(mode){
 return {notify:uiT('启动时检查，有新版时提醒你，何时安装由你决定。'),auto:uiT('启动时自动下载并校验。下次打开时安装，工作期间不会强制重启。'),manual:uiT('仅在你点击“检查更新”时连接更新源。')}[mode]
}
function releaseInfo(x){
 let sub=x.scheduled?uiT('下次启动时自动安装'):x.downloaded?uiT('更新已就绪'):x.ignored?uiT('已跳过此版'):x.available?uiT('发现新版本'):!x.connected?uiT('尚未连接更新源'):x.version===x.current&&!x.error?uiT('当前已是最新版'):uiT('等待检查');
 let main=x.available?'v'+esc(x.current)+' <i>→</i> <b>v'+esc(x.version)+'</b>':'v'+esc(x.current);
 const top='<div class="releaseHero"><div class="hubCat"></div><div class="grow"><div class="smallKicker">阿九大魔王　✦　Mod Manager</div><strong>'+main+'</strong></div><div class="releaseState'+(x.available?' hot':'')+'">'+icon(x.available?'downfile':x.connected?'check':'link',16)+sub+'</div></div>';
 let info='';
 if(x.error)info+='<div class="releaseError">'+icon('warn',18)+'<span>'+esc(uiNative(x.error))+'</span></div>';
 if(x.paused)info+='<div class="releaseError">'+icon('warn',18)+'<span>'+uiT('上次安装未完成。已暂停此版的自动重试，可手动再试。')+'</span></div>';
 if(x.available){
   const size=x.downloaded?uiT('新版文件已校验'):x.delta?uiF('增量下载 {0}，节省 {1}%',humanBytes(x.bytes),Math.floor((1-x.bytes/x.full)*100)):uiF('完整更新 {0}',humanBytes(x.full));
   info+='<section class="releaseNotes"><div><b>'+uiT('更新内容')+'</b><small>'+esc(x.date)+'</small><span>'+esc(size)+'</span></div><p>'+esc(x.notes)+'</p><div class="releaseMinor">'+icon('shield',15)+uiT('已验证作者签名')+' · '+uiT('保留播放集、收藏和设置')+'</div></section>';
 }else if(!x.connected)info+='<div class="releaseIntro"><b>'+uiT('在这里更新你的管理器')+'</b><p>'+uiT('首次连接作者的发布地址或同步目录后，就能在当前程序中获取新版。无需重新寻找下载链接。')+'</p></div>';
 else if(x.version===x.current&&x.notes)info+='<details class="releaseNotes"><summary>'+uiT('本版更新内容')+' · '+esc(x.date)+'</summary><p>'+esc(x.notes)+'</p></details>';
 const choices=['notify','auto','manual'].map(k=>'<option value="'+k+'"'+(k===x.mode?' selected':'')+'>'+esc(updateMethod(k))+'</option>').join('');
 let mode='<div class="updateModes"><label for="releaseMode">'+uiT('更新方式')+'</label><select id="releaseMode">'+choices+'</select></div><p id="releaseMethod" class="sub">'+updateMethodNote(x.mode)+'</p>';
 let bottom='<div class="releaseLine"><span>'+uiT('签名公钥')+' <code>'+esc(x.key)+'</code></span><span>'+uiT('上次检查')+'　'+esc(x.last||'—')+'</span></div>';
 const origin=x.connected?'<details class="releaseOrigin"><summary>'+icon(x.local?'folder':'globe',14)+uiT('更新源')+'　<small>'+esc(x.local?x.source.split('\\').pop():new URL(x.source).hostname)+'</small></summary>'+channelSource(x)+'<div class="chips">'+choice('source',uiT('更换更新源'),'small','exchange')+choice('disconnect',uiT('断开连接'),'small','close')+'</div></details>':'';
 return '<div class="releasePage">'+top+info+mode+origin+bottom+'</div>'
}
async function saveForRestart(){
 if(autoApplyOn())return preserveLayout();
 if(current()===baseline||!changed())return true;
 let ok=await box(uiT('请先保存加载顺序'),uiT('当前列表还有未保存的调整。另存一份播放集后可以继续更新，游戏配置保持原样。'),[['close',uiT('稍后再说')],['save',uiT('另存并继续'),'gold']]);
 if(ok!=='save')return false;
 let name=await ask(uiT('保存调整'),nameFor(profileName()+uiT(' 草稿')));
 if(!name)return false;
 await saveNew(profile(name),true);
 await writing;return current()===baseline||!changed()
}
async function managerUpdates(){
 if(state?.localOnly)return startupReport();
 if(updateOpening)return;
 updateOpening=true;
 try{
  if(releaseTask)try{await awaitRelease(releaseTask)}catch{}
  while(true){
   const x=await runRelease('managerStatus');
   if(x.managedBy){
     const steam=x.managedBy==='steam';
     const title=uiT(steam?'由 Steam 创意工坊更新':'工坊上传包已保护');
     const message=uiT(steam?'此副本位于订阅目录，Steam 会在作者更新工坊作品后同步文件。要单独更新，请先将管理器复制到普通文件夹。':'此副本与工坊清单放在一起。为避免版本和上传文件不一致，请从游戏根目录或普通文件夹打开管理器进行本体更新。');
     await box(title,'<div class="releasePage"><div class="releaseHero"><div class="hubCat"></div><strong>v'+esc(x.current)+'</strong></div><p>'+esc(message)+'</p></div>',[['close',uiT('关闭')]]);
     return
   }
   let actions=[['close',uiT('关闭')]];
   if(x.connected){
     if(x.available){
       actions.push(x.scheduled?['unschedule',uiT('取消预约')]:[x.ignored?'unskip':'skip',x.ignored?uiT('恢复提醒'):uiT('跳过此版')]);
       actions.push(['check',uiT('检查更新')]);
       if(!x.scheduled)actions.push(['later',uiT('下次启动安装'),'gold']);
       actions.push(['install',x.downloaded?uiT('重启并安装'):uiT('立即更新'),'primary'])
     }else actions.push(['check',uiT('检查更新'),'gold'])
   }else actions.push(['source',uiT('连接更新源'),'gold']);
   let prompt=box(uiT('管理器本体更新'),releaseInfo(x),actions);
   modal.classList.add('releaseDialog');
   const mode=$('#releaseMode');
   mode.onchange=()=>{const b=document.createElement('button');b.hidden=true;b.dataset.choice='mode';$('#modal .modalFoot').append(b);b.click()};
   const a=await prompt;
   if(a==='close')return;
   try{
     if(a==='mode'){
        if(mode.value==='auto'&&x.mode!=='auto'){
           if(!await confirmBox(uiT('开启自动安装？'),uiT('每次启动检查，后台下载并验证新版。下次打开时在原位置安装，失败时尝试恢复旧版。'),uiT('开启自动安装')))continue
        }
        const y=await runRelease('managerMode',mode.value);
        if(y.mode==='auto'&&y.connected)await awaitRelease(runRelease('managerCheck','auto'))
     }
     if(a==='source')await setUpdateChannel();
     if(a==='disconnect'&&await confirmBox(uiT('断开更新源？'),uiT('会取消待安装更新，保留当前程序和播放集。'),uiT('断开连接')))await runRelease('managerRemove');
     if(a==='check')await awaitRelease(runRelease('managerCheck'));
     if(a==='skip'||a==='unskip')await runRelease('managerSkip',a==='skip'?'yes':'no');
     if(a==='unschedule')await runRelease('managerUnschedule');
     if(a==='later'){
        await awaitRelease(runRelease('managerDownload','later'));
        notify(uiF('v{0} 已就绪，下次启动时自动安装。',x.version),false,5400)
     }
     if(a==='install'){
        if(!await saveForRestart())continue;
        if(!await confirmBox(uiF('更新到 v{0}？',x.version),uiT('验证成功后，管理器将关闭并在原位置重新打开。不会启动游戏或改动 MOD。'),uiT('确认更新并重启')))continue;
        if(!x.downloaded)await awaitRelease(runRelease('managerDownload','now'));
        await writing;
        await job(uiT('正在准备重启管理器…'),'managerInstall',{confirm:true});return
     }
   }catch(e){
     if(e.native!=='已取消本次更新。')await box(uiT('本次操作未完成'),'<p class="red">'+esc(e.message)+'</p>');
   }
  }
 }finally{updateOpening=false}
}
