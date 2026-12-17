// Keys in the dictionary are authored UI strings. Do not substitute in live DOM markup,
// mod descriptions, user notes, filenames, shared profiles or external Workshop content.
const languages = Object.freeze({zh:'简体中文',en:'English',ja:'日本語'});
const languageTags = {zh:'zh-CN',en:'en',ja:'ja'};
const uiWords=new Map(DESK_WORDS.trimEnd().split(/\r?\n/).map(s=>{const row=s.split('\t');return [row[0],row]}));
let language=Object.hasOwn(languages,DESK_LOCALE)?DESK_LOCALE:'zh';
const translated=new Map();
const wordAt=(key,lang)=>uiWords.get(key)?.[lang==='ja'?2:lang==='en'?1:0]??key;
const reservedTitle=name=>['当前游戏配置','启动器方案'].some(k=>uiWords.get(k).includes(name));
const uiAliases=key=>uiWords.get(key)||[key];
function uiT(source){
 if(language==='zh'||typeof source!=='string'||!source)return source;
 if(translated.has(source))return translated.get(source);
 const result=source.split(/([<>"\t\r\n])/).map(part=>{
   const s=part.trim();
   if(!s)return part;
   const target=wordAt(s,language);
   if(target===s){
     if(language==='en'&&/^[，、。！？：；（）]+$/.test(s))return part.replace(/[，、。！？：；（）]/g,c=>({'，':', ','、':', ','。':'.','！':'!','？':'?','：':': ','；':'. ','（':' (','）':')'}[c]));
     return part
   }
   if(!target)return '';
   let out=part.replace(s,()=>target);
   if(language==='en')out=out.replace(/　/g,' ').replace(/^ +([,.!?])/,'$1');
   return out
 }).join('');
 translated.set(source,result);
 return result
}
// Numeric placeholders let translators move names and numbers without changing them.
// Function replacement keeps $, braces and other user-provided text literal.
function uiF(template,...values){
 return uiT(template).replace(/\{(\d+)\}/g,(raw,n)=>Number(n)<values.length?String(values[Number(n)]):raw)
}
// Only the static, authored header, footer and startup text are captured.
// Nodes replaced by draw() no longer participate in future translations.
const languageNodes=[];
function setLanguageLabels(){
 document.documentElement.lang=languageTags[language];
 if(!languageNodes.length){
   for(const area of $$('header, footer, #veil')){
     const it=document.createTreeWalker(area,NodeFilter.SHOW_TEXT);
     let text;
     while(text=it.nextNode()){
       if(text.textContent.trim()&&!text.parentElement.closest('.brand'))
         languageNodes.push([text,null,text.textContent])
     }
     for(const el of area.querySelectorAll('[title],[aria-label],[placeholder]'))
       for(let k of ['title','aria-label','placeholder'])if(el.hasAttribute(k))languageNodes.push([el,k,el.getAttribute(k)])
   }
 }
 for(const [el,k,raw] of languageNodes){
   if(!el.isConnected)continue;
   const value=uiT(raw);
   if(k)el.setAttribute(k,value);
   else el.nodeValue=language==='en'&&raw==='与还原'?' '+value:value
 }
 const globe=$('header [data-do=language]');
 globe.title='简体中文  ·  English  ·  日本語';
 globe.setAttribute('aria-label',uiT('界面语言')+' · '+languages[language]);
}
function redrawLanguage(code){
 if(!languageTags[code]||language===code)return;
 const sides=['off','on'].map(side=>{
   const root=$('#'+side);
   return {side,source:root.querySelector('select')?.value,type:root.querySelector('.types')?.value,term:root.querySelector('input')?.value,top:root.querySelector('.scroll')?.scrollTop}
 });
 const detail=$('#detail .inset')?.scrollTop||0;
 const pending=coverMeter===uiT('读取中');
 language=code;translated.clear();
 setLanguageLabels();
 if(typeof updateBadge==='function')updateBadge();
 const diag=$('footer [data-do=startupInfo]');
 if(diag&&state?.localOnly){diag.innerHTML=icon('info',17)+uiT('启动诊断');diag.title=uiT('本地模式')}
 if(!state)return;
 if($('#locationHint'))showLocationAdvice(state.integrity);
 dismissMenus();
 $('#toast').className='';
 if(pending)coverMeter=uiT('读取中');
 coverMessage='';
 tagMods();
 for(let f of sides)filters(f.side);
 fillGroups();
 for(let f of sides){
   const root=$('#'+f.side);
   root.querySelector('select').value=f.source||'all';
   root.querySelector('.types').value=f.type||'';
   root.querySelector('input').value=f.term||''
 }
 warnings=scanNotices();
 draw();showProgress();
 for(let f of sides)$('#'+f.side+' .scroll').scrollTop=f.top||0;
 const inset=$('#detail .inset');if(inset)inset.scrollTop=detail
}
async function selectLanguage(){
 const options=Object.entries(languages).map(([code,label])=>
   '<button class="languageOption '+(code===language?'isCurrent':'')+'" data-choice="'+code+'" lang="'+languageTags[code]+'" aria-pressed="'+(code===language)+'">'+
   '<span>'+({zh:'简',en:'Aa',ja:'あ'}[code])+'</span><b>'+label+'</b>'+(code===language?icon('check',19):'')+'</button>').join('');
 let res=box(uiT('选择语言'),'<div class="languageList">'+options+'</div><p class="sub">'+uiT('立即切换，自动记住你的选择。')+'</p>',[['close',uiT('取消')]]);
 modal.classList.add('languageDialog');
 let code=await res;
 if(code!==language&&Object.hasOwn(languages,code)){
   const saved=await api('language',{code});
   redrawLanguage(saved)
 }
}


// Native diagnostics consist of stable authored messages and data such as file paths.
// Match the authored part of each diagnostic. Captured IDs and paths are opaque.
function uiNative(raw){
 if(language==='zh'||!raw||typeof raw!=='string')return raw;
 if(uiWords.has(raw))return wordAt(raw,language);
 if(raw.includes('\n'))return raw.split('\n').map(uiNative).join('\n');
 let m;
 if(m=raw.match(/^(.+)（(-?\d+)）$/))return uiNative(m[1])+' ('+m[2]+')';
 if(m=raw.match(/^(\d+　)(.+)$/))return m[1]+uiNative(m[2]);
 if(m=raw.match(/^(.+?) · (\d+%|.+)$/)){
   const a=uiWords.has(m[1])?uiT(m[1]):m[1],b=m[2];
   if(/^第 \d+ 页$/.test(b))return a+' · '+uiF('第 {0} 页',b.match(/\d+/)[0]);
   return a+' · '+(uiWords.has(b)?uiT(b):b.startsWith('此版本暂不支持')?uiNative(b):b)
 }
 if(m=raw.match(/^(.+)…$/))if(uiWords.has(m[1]))return uiT(m[1])+'…';
 if(m=raw.match(/^此版本暂不支持（PCK (\d+)）$/))return uiT('此版本暂不支持（PCK')+' '+m[1]+(language==='en'?')':'）');
 if(m=raw.match(/^(\d+) 个同名图块的位置或图集信息不同(?:，另有 (\d+) 个仅在一方出现)?。若游戏按整张图集加载，可能出现错图或缺图。$/))
   return m[1]+uiT(' 个同名图块的位置或图集信息不同')+(m[2]?uiT('，另有 ')+m[2]+uiT(' 个仅在一方出现'):'')+uiT('。若游戏按整张图集加载，可能出现错图或缺图。');
 if(m=raw.match(/^(本地化文本|JSON 数据)中 (\d+) 个同名键的值不同，另有 (\d+) 个键仅在一方出现。$/)){
   const [,kind,count,extra]=m;
   if(language==='en')return uiT(kind)+' · '+count+' shared keys have different values. '+extra+' keys appear on one side only.';
   return uiT(kind)+uiT('中 ')+count+uiT(' 个同名键的值不同，另有 ')+extra+uiT(' 个键仅在一方出现。')
 }
 if(m=raw.match(/^(Steam 未接受)(.+)(，请检查内容和权限。)$/))return uiT(m[1])+' '+uiT(m[2])+uiT(m[3]);
 if(m=raw.match(/^(前置 )(\d+)( 未确认添加成功。)(.*)$/))return uiT(m[1])+m[2]+uiT(m[3])+' '+uiNative(m[4]);
 if(m=raw.match(/^(已有同名 MOD ID「)(.*)(」。请先检查重复订阅或移出旧版。)$/))return uiT(m[1])+m[2]+uiT(m[3]);
 if(m=raw.match(/^(未找到配置文件 |未找到 |无法读取 |Steam 已创建项目 |工作目录中的 |workshop.json 的 |工坊前置 |游戏附带的 Steamworks 版本缺少 )(.+?)(，.+| 不可读或过大。| 应填写为文本。| 应填写为数组。| 不存在、不可访问或不属于本游戏。)$/)){
   const rest=m[3];
   return uiT(m[1])+m[2]+(uiWords.has(rest.trim())?uiT(rest):' · '+uiNative(rest.slice(1)))
 }
 if(m=raw.match(/^(无法读取工坊目录 |重复的 MOD ID |无法解析清单 |无法扫描 )(.+?)：(.+)$/))return uiT(m[1])+m[2]+' · '+(m[1].startsWith('重复')?m[3]:uiNative(m[3]));
 if(m=raw.match(/^(同步方案失败，配置未能自动回滚。请检查备份目录 )(.+?)(。原因：)(.+)$/))return uiT(m[1])+m[2]+uiT(m[3])+' '+uiNative(m[4]);
 if(m=raw.match(/^(无法保存本机变更记录。|无法同步 Mod Launch Manager 方案，原游戏设置已回滚。原因：)(.*)$/))return uiT(m[1])+' '+uiNative(m[2]);
 if(m=raw.match(/^(.+)( 的清单或主文件缺失，无法核对。| 已有更新，请先重新扫描。)$/))return m[1]+uiT(m[2]);
 if(m=raw.match(/^(请选择 )(.+)。$/))return uiT(m[1])+m[2]+uiT('。');
 if(m=raw.match(/^(核对主文件|正在处理工坊项目|作品已提交，正在添加前置|缺少文件|空文件|清单声明的文件缺失或为空，请检查) (.+)$/))return uiT(m[1])+' '+m[2];
 if(m=raw.match(/^(同一来源存在重复 MOD ID，无法安全应用：|MOD 目录不存在，请重新扫描：|找不到目录。|已跳过链接目录：|已跳过链接或嵌套过深的目录：|清单超过 1 MB，已跳过：|清单不是 JSON 对象：|清单缺少有效的 MOD ID：)(.+)$/))return uiT(m[1])+' '+m[2];
 return raw
}

