// Per-run counters only. No PC name, account, selected mods, full paths or window text.
function levelText(code){
 return uiT(({untrusted:'不受信任',low:'低完整性',medium:'中等完整性',high:'高完整性',system:'系统完整性',default:'默认标签'})[code]||'无法确认')
}
function locationName(info){
 return uiT(info?.location==='downloads'?'下载目录':info?.location==='temp'?'临时目录':'其他目录')
}
function showLocationAdvice(info){
 $('#locationHint')?.remove();
 if(!info||info.location==='normal'&&info.process!=='unknown')return;
 const tip=document.createElement('div');tip.id='locationHint';tip.setAttribute('role','status');
 const notice=info.process==='unknown'?uiT('无法核实管理器的运行权限，已暂停调用 Steam。请从普通文件夹重新打开。'):uiF('管理器位于{0}，建议将原 ZIP 解压到“文档”中的独立文件夹。',locationName(info));
 tip.innerHTML=icon('folder',22)+'<span>'+esc(notice)+'</span><button type="button">'+uiT('更换目录')+'</button><button type="button" aria-label="'+esc(uiT('关闭'))+'">'+icon('close')+'</button>';
 tip.querySelector('button').onclick=()=>api('managerLocation').catch(report);
 tip.lastElementChild.onclick=()=>tip.remove();
 document.body.append(tip)
}
function startupChoice(){
 return '<div class="setting"><div><h3>'+uiT(state?.localOnly?'本地模式':'Steam 启动排查')+'</h3><div class="sub">'+uiT(state?.localOnly?'已暂停客户端连接和联网功能，仍可管理列表及分享联机码。':'查看弹窗来源和本次启动记录')+'</div></div>'+choice('startupInfo',uiT('启动诊断'),'','info')+'</div>'+
 '<div class="setting"><div><h3>'+uiT('运行位置')+'</h3><div class="sub">'+locationName(state?.integrity)+' · '+levelText(state?.integrity?.process)+'</div></div>'+choice('managerLocation',uiT('更换目录'),'','folder')+'</div>'
}
function startupOwner(r){
 return !r.owner?uiT('尚未观察到 Steam 错误窗口'):r.owner==='self'?uiT('管理器进程'):r.owner==='other'?uiT('其他进程'):r.owner==='unknown'?uiT('无法确认'):r.owner
}
async function startupReport(){
 let access=null;
 while(true){
   const r=await api('startupAudit');
   const lines=[
      [uiT('管理器版本'),'v'+MANAGER_VERSION+' · '+uiT(r.localOnly?'本地模式':'标准模式')],
      [uiT('弹窗所属进程'),startupOwner(r)]
   ];
   if(r.when>=0)lines.push([uiT('第一次观察到'),r.initial?uiT('打开主界面前已存在'):uiF('启动后约 {0} 秒',r.when)]);
   const data=r.when>=0?r.before:r;
   const actions=[
      [uiT('读取 Steam 注册表'),data.registry],[uiT('加载客户端组件'),data.native],[uiT('调用 Steam 协议'),data.links],[uiT('查询公开封面'),data.art]
   ];
   const webLines=[[uiT('通过浏览器打开工坊'),data.web||0],[uiT('拦截外部跳转'),data.refused||0]];
   const levels=r.integrity||{};
   const detail=[
     [uiT('当前窗口与进程'),uiF('{0} 个窗口 · {1} 个进程',r.windows||0,r.processes||0)],
     ...(r.windows?[[uiT('当前所属进程'),(r.owners||[]).map(owner=>startupOwner({owner})).join(' / ')]]:[]),
     ...(r.when>=0?[[uiT('最多同时出现的窗口'),r.peak||0],[uiT('当前 Steam 协议与组件调用'),(r.links||0)+' / '+(r.native||0)]]:[]),
     [uiT('运行位置'),locationName(levels)],
     [uiT('进程完整性'),levelText(levels.process)],
     [uiT('程序文件与所在目录'),levelText(levels.file)+' / '+levelText(levels.directory)]
   ];
   const accessName={ok:'可用',absent:'未找到',denied:'访问受限',different:'不一致',unknown:'无法确认'};
   const checks=access?['Steam','ActiveProcess','Apps','Apps / 2868840'].map((key,i)=>[key,uiT(accessName[access.access[i]])]):[];
   if(access){
     const info={offline:'未检测到 Steam',identified:'已识别本机会话',unverified:'正在运行，登录状态待核实',denied:'访问受限',different:'运行会话不同'};
     checks.push([uiT('Steam 登录记录'),uiT(info[access.session]||'无法确认')],[uiT('运行账号与权限'),uiT(accessName[access.context])])
   }
   const table=pairs=>pairs.map(([k,v])=>'<div class="startupLine"><span>'+esc(k)+'</span><b>'+esc(v)+'</b></div>').join('');
   const caption=uiT(r.when>=0?'发现窗口时管理器已执行的操作':'本次启动至今的操作');
   const html='<div class="startupReport" data-room><div class="wsHeader"><div class="hubCat"></div><div><small class="wsTime">'+uiT('本次运行')+'</small><strong class="wsSummary">'+esc(startupOwner(r))+'</strong></div></div>'+
      table(lines.filter((a,i)=>i!==1))+
      '<h3>'+caption+'</h3><div class="startupGrid">'+actions.map(([k,v])=>'<div><b class="'+(v?'amber':'green')+'">'+v+'</b><small>'+esc(k)+'</small></div>').join('')+'</div>'+table(webLines)+'<h3>'+uiT('当前运行环境')+'</h3>'+table(detail)+
      '<p class="sub">'+uiT('只识别“Steam 错误”窗口及其所属进程。计数只反映管理器自己的请求，无法据此断定故障原因。')+'</p>'+
      (r.localOnly?'<p class="sub">'+uiT('本地模式已暂停联网和 Steam 操作。需要这些功能时，请关闭本地版并打开标准版。')+'</p>':'')+
      (access?'<h3>'+uiT('当前用户的 Steam 权限')+'</h3>'+table(checks)+'<p class="sub">'+uiT('未找到的项可能尚未创建。本次检查没有写入注册表，结果不代表所有 Steam 路径。')+'</p>':'')+
      '<p class="sub">'+uiT('摘要不含账号、个人路径、存档或 MOD 名单。仅在你点击复制时写入剪贴板。')+'</p></div>';
   const choices=[['close',uiT('关闭')],['again',uiT('刷新')]];
   if(!r.localOnly)choices.push(['access',uiT('检查权限')]);
   choices.push(['copy',uiT('复制诊断摘要'),'gold']);
   const a=await box(uiT('启动诊断'),html,choices);
   if(a==='again'){if(access)try{access=await api('steamPermissionCheck')}catch(e){access=null;notify(e.message,true)}continue}
   if(a==='access'){
     if(await confirmBox(uiT('检查 Steam 权限？'),uiT('检查当前用户能否访问几个常用注册表位置及运行权限是否一致。不会修改权限、打开客户端或重启 Steam。'),uiT('检查权限'))){
       try{access=await api('steamPermissionCheck')}catch(e){notify(e.message,true)}
     }
     continue
   }
   if(a==='copy'){
     const text=['阿九的尖塔Mod管理器',...lines.map(x=>x.join(' · ')),caption,...[...actions,...webLines,...detail].map(x=>x.join(' · ')),...checks.map(x=>x.join(' · '))].join('\r\n');
     await api('copy',{text});notify(uiT('已复制诊断摘要'))
   }
   return
 }
}
