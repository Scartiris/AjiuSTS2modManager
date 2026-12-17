// There are three independent version numbers: the game, a MOD and its dependencies.
// Only explicit game requirements are compared with the game. A plain target is advisory.
function trackOf(value){
 const q=String(value||'').trim().toLowerCase().replace(/[\s_]+/g,'-');
 if(/^(?:public-beta|public-test|beta|testing|test|experimental|preview|nightly|alpha|beta-branch|test-branch|beta版|测试版?|公测版|テスト版|ベータ版?)$/.test(q))return 'test';
 if(/^(?:public|stable|release|stable-branch|public-branch|default|main|none|正式版?|稳定版?|通常版|安定版)$/.test(q))return 'stable';
 if(/^(?:both|any|all|通用|双分支|共通|\*)$/.test(q))return 'both';
 return ''
}
function gameTrack(){
 const d=state?.release||state||{};
 const raw=d.channel||d.branch||'';
 const known=trackOf(raw);
 if(known&&known!=='both')return known;
 // Unknown named Steam branches and bare release numbers have no safe mapping.
 if(d.origin==='mounted'||d.origin==='selected')return '';
 return /[-.](beta|alpha|preview|test|rc)(?:[.\d-]|$)/i.test(d.version||'')?'test':''
}
const trackLabel=k=>uiT(({test:'测试版',stable:'正式版',both:'双分支',unknown:'分支未知'})[k]||'分支未知');
// Keep the ST2- wire format and only add canonical, public branch names to the
// game-version field. A private or unrecognized Steam branch never enters a code.
function sharedGameVersion(){
 const v=state?.version||'',channel=gameTrack(),token=channel==='test'?'public-beta':channel==='stable'?'public':'';
 const tagged=v+' ['+token+']';
 return token&&numericGame(v)&&tagged.length<=96?tagged:v
}
function readGameVersion(value){
 const v=String(value||''),m=v.match(/^(.+?) \[(public-beta|public)\]$/);
 if(m&&numericGame(m[1]))return {v:m[1],track:trackOf(m[2])};
 return {v,track:''}
}
function displayGameVersion(value){
 const {v,track}=readGameVersion(value);
 return track?trackLabel(track)+' '+v:v
}
function releaseCaption(){
 const d=state?.release||{},raw=d.channel||d.branch;
 return [trackLabel(gameTrack()),state?.version,raw&&raw!==state?.version?raw:''].filter(Boolean).join(' · ')
}
function releaseSource(){
 const d=state?.release||{},s=d.origin==='mounted'?uiT('Steam 已安装分支'):d.origin==='selected'?uiT('Steam 已选分支'):uiT('游戏发行信息');
 return s+(d.build?' · Build '+d.build:'')+(d.pending?' · '+uiF('正在切换至 {0}，按已安装分支检查',d.requested):'')
}
function gameEditionBadge(){
 const k=gameTrack();
 return '<span class="edition '+(k||'unknown')+'" title="'+esc(releaseCaption()+'\n'+releaseSource())+'">'+icon(k==='test'?'flask':k==='stable'?'check':'info',13)+trackLabel(k)+'</span>'
}
function rangeTrack(lower,upper){
 const a=trackOf(lower),b=trackOf(upper);
 if((lower&&!a)||(upper&&!b)||a==='test'&&b==='stable')return '';
 if((a==='test'&&(!upper||b==='test')))return 'test';
 if(b==='stable'&&(!lower||a==='stable'))return 'stable';
 return a==='stable'&&b==='test'?'both':''
}
function unionTracks(list){
 const items=new Set(list.filter(Boolean));
 return items.size>1?'both':[...items][0]||''
}
function declaration(m){
 const values=[m.gameBranch,m.gameChannel,...(m.gameBranches||[])].filter(Boolean).flatMap(s=>String(s).split(/[,;、，/&|+]+/)).map(x=>x.trim()).filter(Boolean);
 const range=rangeTrack(m.minBranch,m.maxBranch);
 if(values.some(v=>!trackOf(v)))return {channel:'',ambiguous:true};
 const direct=unionTracks(values.map(trackOf));
 if(range&&direct&&range!==direct&&range!=='both'&&direct!=='both')return {channel:'',ambiguous:true};
 return {channel:range&&range!=='both'?range:direct||range};
}
function installedTrack(m){
 const ranges=m.workshopRanges||[];
 const matches=ranges.map(x=>rangeTrack(...x.split('|')));
 if(matches.some(k=>!k))return '';
 return unionTracks(matches)
}
function textTrack(m){
 // Titles such as "My MOD 1.0-beta", change logs and references to beta art are not
 // branch restrictions. Require explicit language. Text alone never produces a hard error.
 const txt=[m.name,m.description,m.online?.title,m.online?.description].filter(Boolean)
   .map(v=>String(v).slice(0,3000).replace(/\[\/?(?:[biu]|h[1-6]|list|\*|color|url|quote)(?:=[^\]]{0,120})?\]/gi,' ').replace(/[ \t]+/g,' ')).join('\n').toLowerCase();
 const beta=/(?:\brequires? (?:the )?(?:public[- ]?)?beta branch\b|\bonly (?:works (?:on|with) |supports |for )(?:the )?(?:public[- ]?)?beta(?: branch)?\b|\b(?:public[- ]?)?beta branch(?: \([^()\n]{1,26}\))? only\b|(?:仅限|仅支持|仅适用(?:于)?|仅兼容|需要|只支持|只适配)(?:《杀戮尖塔 ?2》|游戏的?|尖塔 ?2)?\s*(?:测试版(?:分支)?|测试分支|public-beta|beta版)|(?:测试版|测试分支|public-beta|beta版)(?:专用|限定)|(?:^|\n|[【(\[])\s*(?:public[- ]?)?beta only(?:\s*[)】\]]|[.!:。\n]|$)|(?:ベータ|テスト)版(?:のみ|専用))/i.test(txt);
 const stable=/(?:\brequires? (?:the )?(?:stable|public|main) branch\b|\bonly (?:works (?:on|with) |supports |for )(?:the )?(?:stable|public|main) branch\b|\b(?:stable|public|main) branch only\b|(?:仅限|仅支持|仅兼容|只支持|需要|只适配)(?:游戏的?)?\s*(?:正式版|稳定版)|(?:正式版|稳定版)(?:专用|限定)|(?:正式|安定)版(?:のみ|専用))/i.test(txt);
 const dual=/(?:\b(?:stable|public|default|main)(?: branch)?(?: v?\d[.\d]+)? (?:and|&|\/) (?:the )?(?:public[ -])?beta\b|\b(?:public[- ]?)?beta (?:and|&|\/) (?:stable|public|main)\b|(?:兼容|适配|支持|匹配).{0,18}(?:正式版|稳定版).{0,26}(?:与|和|、|或|\/).{0,24}(?:测试版|public-beta|beta版)|(?:正式版|稳定版)(?:与|和|、|\/)(?:测试版|beta版)(?:均|都|通用)|(?:正式版|安定版)とベータ版の両方|(?:适配|支持|匹配|兼容)(?:游戏)?(?:正式版|稳定版)(?:或|和|与)(?:测试版|beta版)|(?:正式版|稳定版)与(?:测试版|beta版)都能|(?:正式版|稳定版)[)）]\s*(?:和|与|、)\s*v?\d+(?:\.\d+){1,3}\s*[（(]public-beta\b)/i.test(txt);
 if(beta&&stable||dual&&(beta||stable))return {ambiguous:true,channel:''};
 return {channel:dual?'both':beta?'test':stable?'stable':''}
}
// A version beside an explicitly named branch in an author's support statement
// is a target, never an upper bound. Ignore changelogs and unrelated MOD versions.
function authorTarget(m,branch){
 if(!branch||m.workshopPending)return '';
 const label=branch==='test'?'(?:测试版|测试分支|public[- ]beta|beta branch)':'(?:正式版|稳定版|stable branch|default branch)';
 const support=/(?:兼容|支持|适配|\bcompatible with\b|\bsupports\b)/i;
 const pattern=new RegExp(label+'[ :：()（\\t]*v?(\\d{1,5}(?:\\.\\d{1,5}){1,3})(?![\\d.]|\\s*(?:[+＋~≥]|及以上|以上|或更|and (?:newer|later)|or (?:newer|later)))','ig');
 const versions=new Set();
 for(const desc of [m.description,m.online?.description]){
   if(!desc)continue;
   const text=String(desc).slice(0,900).replace(/\[\/?[^\]\n]{1,40}\]/g,' ');
   for(const line of text.split(/\r?\n/).slice(0,8)){
     if(!support.test(line)||/(?:不兼容|不支持|未适配|最低|至少|minimum|no longer|not (?:compatible|supported)|\bchangelog\b|更新日志)/i.test(line))continue;
     for(const match of line.matchAll(pattern))versions.add(match[1])
   }
 }
 return versions.size===1?[...versions][0]:''
}
function channelInfo(m){
 const manifest=declaration(m),steam=installedTrack(m),a=manifest.channel;
 if(manifest.ambiguous||steam&&a&&a!=='both'&&steam!=='both'&&a!==steam)return {channel:'',source:'conflict'};
 if(a&&a!=='both')return {channel:a,source:'manifest'};
 if(steam)return {channel:steam,source:'steam'};
 if(a)return {channel:a,source:'manifest'};
 // A new listing can describe a build which Steam has not installed yet.
 if(m.workshopPending)return {channel:'',source:''};
 const hint=textTrack(m);
 return {channel:hint.channel,source:hint.ambiguous?'conflict':hint.channel?'text':''}
}
function numericGame(v){
 const match=String(v||'').trim().match(/^v?(\d{1,6}(?:\.\d{1,6}){1,3})(?:[-+][a-z0-9.-]+)?$/i);
 return match?.[1]||''
}
function requiredRange(m){
 const raw=[...(m.gameVersions||[]),m.targetGame].filter(Boolean).map(v=>String(v).trim());
 let min=String(m.minGame||'').trim().replace(/^(?:>=|≥)\s*/,''),max=String(m.maxGame||'').trim().replace(/^(?:<=|≤)\s*/,'');
 const targets=[...new Set(raw)].slice(0,96);
 if(targets.length===1){
   const val=targets[0],r=val.match(/^v?(\d+(?:\.\d+){1,3})\s*(?:-|–|~|至|\.\.)\s*v?(\d+(?:\.\d+){1,3})$/i);
   if(r&&!min&&!max){min=r[1];max=r[2];targets.length=0}
   else if(/^(?:>=|≥)/.test(val)&&!min){min=val.replace(/^(?:>=|≥)\s*/,'');targets.length=0}
   else if(/^(?:<=|≤)/.test(val)&&!max){max=val.replace(/^(?:<=|≤)\s*/,'');targets.length=0}
 }
 return {min,max,targets}
}
const versionSource=s=>uiT(({manifest:'MOD 清单',steam:'Steam 已安装文件记录',text:'作者说明，仅作参考',conflict:'分支声明有出入'})[s]||'未声明');
const compatibilityLabel=k=>uiT(({outdated:'已过期',future:'游戏版本低',track:'分支不符',review:'建议核对',target:'目标版本不同',pending:'工坊待更新',unknown:'未声明',ok:'符合声明'})[k]||'未声明');
function assessCompatibility(m){
 const {channel,source}=channelInfo(m),gt=gameTrack(),current=numericGame(state?.version),{min,max,targets}=requiredRange(m);
 const checks=[],add=(kind,text,hard=false)=>checks.push({kind,text,hard});
 const auth=!min&&!max&&!targets.length&&source!=='conflict'&&(!channel||channel==='both'||channel===gt)?authorTarget(m,gt):'';
 const lo=numericGame(min),hi=numericGame(max);
 const targetList=targets.map(numericGame);
 const valid=(!min||lo)&&(!max||hi)&&!(lo&&hi&&compare(lo,hi)>0);
 if(!valid)add('review',uiT('清单中的游戏版本范围无法核实。'));
 if(valid&&current&&hi&&compare(hi,current)<0)add('outdated',uiF('最高支持 {0}，当前游戏为 {1}。',max,state.version),true);
 if(valid&&current&&lo&&compare(lo,current)>0)add('future',uiF('最低需要 {0}，当前游戏为 {1}。',min,state.version),true);
 if(channel&&channel!=='both'&&gt&&channel!==gt){
   const reason=uiF('这份 MOD 适用于{0}，当前游戏为{1}。',trackLabel(channel),trackLabel(gt));
   if(source==='text')add('review',uiF('作者说明指向{0}，当前为{1}，请核对。',trackLabel(channel),trackLabel(gt)));
   else add('track',reason,true)
 }
 if(source==='conflict')add('review',uiT('分支信息不一致，请核对清单与工坊说明。'));
 if(current&&!min&&!max&&targets.length&&targetList.every(Boolean)&&!targetList.some(v=>compare(current,v)===0)){
   add('target',uiF('目标游戏版本为 {0}，未声明兼容上限。',targets.slice(0,4).join(' / ')))
 }
 if(auth&&current&&compare(auth,current)!==0)add('target',uiF('作者说明中列出的{0}版本为 {1}，当前为 {2}。请核对是否仍可使用。',trackLabel(gt),auth,state.version));
 if(m.workshopPending&&!isUnsubscribed(m))add('pending',uiT('Steam 选中的文件与本机安装的不同，请查看工坊更新。'));
 const first=checks.find(x=>x.hard)||checks[0];
 const kind=first?.kind||'ok';
 const versionHint=[min&&'≥ '+min,max&&'≤ '+max,targets.length?targets.slice(0,4).join(' / ')+(targets.length>4?' …':''):''].filter(Boolean).join(' · ');
 const known=!!(channel||min||max||targets.length||auth);
 return {kind,channel,source,versionHint,known,checks,authorVersion:auth,hard:checks.some(x=>x.hard),warn:checks.length>0,trackConflict:checks.some(x=>x.kind==='track')||!!(channel&&channel!=='both'&&gt&&channel!==gt)}
}
// One pass per redraw. Translations and public metadata can change between scans.
let assessed=new WeakMap();
function resetCompatibility(){assessed=new WeakMap()}
function compatibility(m){
 if(!assessed.has(m))assessed.set(m,assessCompatibility(m));
 return assessed.get(m)
}
const compatibilityNotice=m=>compatibility(m).checks.filter(x=>x.hard).map(x=>x.text);
function matchesEdition(m,key){
 const c=compatibility(m);
 switch(key){
   case 'compat':return c.warn;
   case 'unmatched':return c.trackConflict;
   case 'expired':return c.checks.some(x=>x.kind==='outdated');
   case 'outdated':return c.checks.some(x=>x.kind==='outdated'||x.kind==='future'||x.kind==='pending'||x.kind==='target');
   case 'beta':return c.channel==='test';
   case 'stable':return c.channel==='stable';
   case 'dual':return c.channel==='both';
   case 'unlisted':return !c.channel;
   default:return false
 }
}
const editionFilters=()=>[['compat',uiT('版本提示')],['unmatched',uiT('分支不符')],['expired',uiT('已过期')],['outdated',uiT('版本差异')],['beta',uiT('测试版')],['stable',uiT('正式版')],['dual',uiT('双分支')],['unlisted',uiT('分支未知')]];
function compatibilityTitle(c){
 return [releaseCaption(),c.channel?trackLabel(c.channel)+' · '+versionSource(c.source):uiT('未声明适用分支'),c.versionHint,...c.checks.map(v=>v.text)].filter(Boolean).join('\n')
}
function compatibilityBadge(m){
 const c=compatibility(m);
 if(!c.warn&&!c.channel)return '';
 const mismatch=c.trackConflict&&c.channel;
 const label=mismatch?uiF('需{0}',trackLabel(c.channel)):c.warn?compatibilityLabel(c.kind):trackLabel(c.channel);
 const hint=c.source==='text'&&(!c.warn||mismatch)||c.authorVersion&&c.kind==='target';
 const ic=c.warn?'warn':c.channel==='test'?'flask':c.channel==='both'?'layers':'diamond';
 return '<span class="compat '+c.kind+' '+(c.hard?'hard':c.warn?'soft':c.channel)+'" title="'+esc(compatibilityTitle(c))+'">'+icon(ic,12)+esc(label)+(hint?'<i>*</i>':'')+'</span>'
}
function compatibilityDetails(m){
 const c=compatibility(m),host=gameTrack(),target=c.channel?trackLabel(c.channel):uiT('未声明');
 const reason=c.checks.map(x=>'<p class="'+(x.hard?'red':'amber')+'">'+esc(x.text)+'</p>').join('');
 const source=c.source?versionSource(c.source):uiT('未声明适用分支');
 const pairs=[['当前游戏',trackLabel(host)+' '+(state.version||'—')],['适用分支',target],['游戏版本要求',c.versionHint||uiT('未声明')]];
 return '<section class="editionDetail '+(c.hard?'danger':c.warn?'caution':'')+'">'+
  '<button type="button" data-do="editions">'+icon('layers',15)+uiT('游戏兼容性')+'<span></span>'+icon('link',13)+'</button>'+
  pairs.map(([l,r])=>'<div><span>'+uiT(l)+'</span><b>'+esc(r)+'</b></div>').join('')+
  '<small>'+esc(source)+'</small>'+(c.authorVersion?'<small>'+esc(uiF('作者标注的{0}目标版本为 {1}',trackLabel(host),c.authorVersion))+'</small>':'')+reason+'</section>'
}
function paintEdition(){
 const control=$('#gameEdition'),all=M.filter(m=>compatibility(m).warn).length;
 const active=order.filter(i=>compatibility(M[i]).hard).length;
 const hint=releaseCaption()+'\n'+releaseSource()+'\n'+uiF('全部 MOD 中有 {0} 项版本提示，已启用中有 {1} 项明确不符。',all,active);
 control.title=hint;control.setAttribute('aria-label',hint);
 control.className=active?'attention':'';
 control.innerHTML=gameEditionBadge()+'<span class="editionNumber">'+esc(state.version||'—')+'</span>'+(state.release?.pending||all?'<b>'+icon('warn',13)+(all||'')+'</b>':'')
}
function filterEditions(key){
 resetSelection();selected=-1;
 for(const side of ['off','on']){
   const deck=$('#'+side);
   deck.querySelector('select').value=key;deck.querySelector('.types').value='';
   deck.querySelector('input').value='';deck.querySelector('.scroll').scrollTop=0
 }
 draw()
}
async function editionPanel(){
 const all=M.map((m,i)=>i);
 let key=all.some(i=>compatibility(M[i]).warn)?'compat':'all';
 while(true){
  const tabs=[['all',uiT('全部')],...editionFilters()];
  const items=name=>all.filter(i=>name==='all'||matchesEdition(M[i],name));
  const groups=tabs.map(([k,t])=>[k,t,items(k)]),list=items(key);
  list.sort((a,b)=>Number(compatibility(M[b]).hard)-Number(compatibility(M[a]).hard)||Number(compatibility(M[b]).warn)-Number(compatibility(M[a]).warn)||Number(order.includes(b))-Number(order.includes(a))||a-b);
  const body='<section class="editionPanel" data-room><div class="editionHead">'+gameEditionBadge()+'<strong>'+esc(state.version||'—')+'</strong><span>'+esc(state.release?.channel||state.release?.branch||'')+'</span></div>'+
    '<div class="sub">'+esc(releaseSource())+'</div><p class="sub">'+uiT('红色表示超出清单范围或分支不符。金色表示建议核对。星号来自作者说明。未声明的项目不能确定兼容性。')+'</p>'+
    '<div class="tabs">'+groups.map(([k,t,g])=>choice('show:'+k,t+' '+g.length,(key===k?'here':'plain')+' small')).join('')+'</div>'+
    (list.map(i=>{
     const m=M[i],c=compatibility(m),num=order.indexOf(i);
     const info=[c.channel?trackLabel(c.channel):uiT('分支未知'),c.versionHint,c.source&&versionSource(c.source)].filter(Boolean).join(' · ');
     return '<button class="editionResult" data-choice="jump:'+i+'"><em>'+(num>=0?'#'+(num+1):'—')+'</em><div><strong>'+esc(m.name)+'</strong><div class="sub">'+esc(info)+'</div>'+
       c.checks.map(x=>'<div class="'+(x.hard?'red':'amber')+'">'+esc(x.text)+'</div>').join('')+'</div>'+compatibilityBadge(m)+'<i>›</i></button>'
    }).join('')||'<p class="sub">'+uiT('没有匹配的 MOD')+'</p>')+'</section>';
  const a=await box(uiT('游戏版本与分支'),body,[['close',uiT('关闭')],['clear',uiT('清除筛选')],['filter',uiT('在列表中筛选'),'gold']]);
  if(a==='close')return;
  if(a==='clear'||a==='filter')return filterEditions(a==='clear'?'all':key);
  if(a.startsWith('jump:'))return jump(+a.slice(5));
  if(a.startsWith('show:'))key=a.slice(5)
 }
}
