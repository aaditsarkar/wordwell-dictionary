const $ = id => document.getElementById(id);
const colorPreference=matchMedia('(prefers-color-scheme: dark)');
let themeChoice=document.documentElement.dataset.themeChoice||'system';
function applyTheme(choice){
  themeChoice=['light','dark','system'].includes(choice)?choice:'system';
  const dark=themeChoice==='dark'||(themeChoice==='system'&&colorPreference.matches);
  document.documentElement.dataset.theme=dark?'dark':'light';
  document.documentElement.dataset.themeChoice=themeChoice;
  document.querySelector('meta[name="theme-color"]').content=dark?'#111111':'#F3EEE3';
  $('themeSelect').value=themeChoice;
}
applyTheme(themeChoice);
$('themeSelect').addEventListener('change',e=>{
  const choice=e.target.value;
  const change=()=>{
    applyTheme(choice);
    try{localStorage.setItem('wordwell-theme',themeChoice)}catch{}
  };
  if(document.startViewTransition&&!matchMedia('(prefers-reduced-motion: reduce)').matches)
    document.startViewTransition(change);
  else change();
});
colorPreference.addEventListener('change',()=>{if(themeChoice==='system')applyTheme('system')});
window.addEventListener('storage',e=>{if(e.key==='wordwell-theme'||e.key===null)applyTheme(e.newValue||'system')});
const esc = s => String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const icons = {
  bookmark:'<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 3h12v18l-6-4-6 4z"/></svg>',
  share:'<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 15V3m-5 5 5-5 5 5M5 12v8h14v-8"/></svg>',
  sound:'<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M3 9h4l5-5v16l-5-5H3zM16 8a6 6 0 0 1 0 8m3-11a10 10 0 0 1 0 14"/></svg>'
};
const storage = {
  read(){try{const value=JSON.parse(localStorage.getItem('wordwell-saved')||'[]');return Array.isArray(value)?[...new Set(value.filter(w=>typeof w==='string'&&/^[a-z][a-z '-]{0,65}$/.test(w)))]:[]}catch{return []}},
  write(v){try{localStorage.setItem('wordwell-saved',JSON.stringify(v));return true}catch{return false}}
};
let saved = storage.read();
if(!Array.isArray(saved)) saved=[];
let words=[], wordSet=new Set(), current='', view='word', request=0, selected=-1, installPrompt=null, toastTimer;
const shards=new Map();
const dailyWords=['serendipity','eloquent','resilient','luminous','mellifluous','verdant','ephemeral','benevolent','lucid','tranquil','sublime','vivid','harmony','fortitude','candid','radiant','nimble','solace','whimsical','prudent','eloquence','diligent','reverie','kindred','abundant','empathy','ingenious','curious','ardent','graceful','wonder'];
const dayWord=dailyWords[Math.floor(Date.now()/86400000)%dailyWords.length];
function toast(message){$('toast').textContent=message;$('toast').hidden=false;clearTimeout(toastTimer);toastTimer=setTimeout(()=>$('toast').hidden=true,3000)}
function title(s){return s.charAt(0).toUpperCase()+s.slice(1)}
function updateCount(){$('savedCount').textContent=saved.length}
window.addEventListener('storage',e=>{
  if(e.key!=='wordwell-saved'&&e.key!==null)return;
  saved=storage.read();updateCount();
  if(view==='saved')showSaved();
  else if($('saveWord')){
    const b=$('saveWord'),exists=saved.includes(current);
    b.setAttribute('aria-pressed',String(exists));
    b.title=exists?'Remove saved word':'Save word';b.setAttribute('aria-label',b.title);
  }
});
function nav(mode){view=mode;$('dictionaryNav').classList.toggle('active',mode!=='saved');$('savedNav').classList.toggle('active',mode==='saved')}
async function getShard(letter){
  if(!shards.has(letter)) shards.set(letter,fetch('./data/'+letter+'.json').then(r=>{if(!r.ok)throw Error('Dictionary unavailable');return r.json()}).catch(e=>{shards.delete(letter);throw e}));
  return shards.get(letter);
}
function setRoute(key,value){const hash='#'+key+'='+encodeURIComponent(value);if(location.hash!==hash)location.hash=hash;else route()}
function openWord(w){w=w.trim().toLowerCase();if(!w)return;hideSuggestions();$('searchInput').value=w;setRoute('word',w)}
function hideSuggestions(){$('suggestions').hidden=true;$('searchInput').setAttribute('aria-expanded','false');$('searchInput').removeAttribute('aria-activedescendant');selected=-1}
function revealPanel(){
  const panel=$('mainPanel');
  panel.classList.remove('is-entering');
  void panel.offsetWidth;
  panel.classList.add('is-entering');
}
function suggestions(){
  const q=$('searchInput').value.trim().toLowerCase();
  if(!q||!words.length){hideSuggestions();return}
  // The index is sorted. Find the first prefix match without scanning every word.
  let lo=0, hi=words.length;
  while(lo<hi){const mid=(lo+hi)>>>1;if(words[mid]<q)lo=mid+1;else hi=mid}
  const matches=[];
  for(let i=lo;i<words.length&&matches.length<8&&words[i].startsWith(q);i++)matches.push(words[i]);
  if(!matches.length){hideSuggestions();return}
  $('suggestions').innerHTML=matches.map(w=>'<button type="button" data-suggest="'+esc(w)+'">'+esc(w)+' <span aria-hidden="true">↗</span></button>').join('');
  $('suggestions').hidden=false;$('searchInput').setAttribute('aria-expanded','true');selected=-1;
  $('searchInput').removeAttribute('aria-activedescendant');
  $('suggestions').querySelectorAll('button').forEach((button,i)=>{
    button.id='suggestion-'+i;button.setAttribute('role','option');
    button.setAttribute('aria-selected','false');button.tabIndex=-1;
  });
}
function toggleSave(){
  if(!current)return;
  const exists=saved.includes(current);
  const next=exists?saved.filter(w=>w!==current):[current,...saved];
  if(!storage.write(next)){toast('Unable to save in this browser');return}
  saved=next;updateCount();const b=$('saveWord');b.setAttribute('aria-pressed',String(!exists));b.title=exists?'Save word':'Remove saved word';b.setAttribute('aria-label',b.title);toast(exists?'Removed from saved words':'Word saved');
}
function speak(w){
  if(!('speechSynthesis' in window)){toast('Pronunciation is unavailable in this browser');return}
  speechSynthesis.cancel();const u=new SpeechSynthesisUtterance(w);u.lang='en-US';u.onerror=()=>toast('Pronunciation unavailable');speechSynthesis.speak(u);
}
async function share(){
  const url=location.href;
  try{if(navigator.share){await navigator.share({title:title(current)+' · Wordwell',url});return}await navigator.clipboard.writeText(url);toast('Link copied')}catch(e){if(e.name!=='AbortError'){try{await navigator.clipboard.writeText(url);toast('Link copied')}catch{toast('Copy the address from your browser')}}}
}
async function showWord(w){
  const id=++request;nav('word');current=w;
  const panel=$('mainPanel');panel.innerHTML='<div class="section-label">DICTIONARY ENTRY</div><p class="empty">Loading entry…</p>';
  if(!/^[a-z][a-z '\-]{0,65}$/.test(w)){showMissing(w);return}
  try{
    const data=await getShard(w[0]);if(id!==request)return;
    let senses=Object.hasOwn(data,w)?data[w]:null;
    if(!senses){
      const variants=[w.replace(/ies$/,'y'),w.replace(/ing$/,''),w.replace(/ed$/,''),w.replace(/s$/,'')];
      const base=variants.find(v=>v!==w&&Object.hasOwn(data,v));
      if(base){openWord(base);return}
      showMissing(w);return;
    }
    const isSaved=saved.includes(w);
    const renderSenses=(limit)=>senses.slice(0,limit).map((s,i)=>'<div class="sense"><span class="part">'+esc(s.p)+' · '+(i+1)+'</span><p class="definition">'+esc(s.d)+'</p>'+s.e.map(e=>'<p class="example">“'+esc(e)+'”</p>').join('')+'</div>').join('');
    const syn=[...new Set(senses.flatMap(s=>s.s))].filter(s=>wordSet.has(s)).slice(0,14);
    panel.innerHTML='<div class="section-label">DICTIONARY ENTRY</div><div class="entry-head"><h2 class="entry-title">'+esc(title(w))+'</h2><div class="entry-actions"><button id="saveWord" class="icon-btn" aria-label="'+(isSaved?'Remove saved word':'Save word')+'" title="'+(isSaved?'Remove saved word':'Save word')+'" aria-pressed="'+isSaved+'">'+icons.bookmark+'</button><button id="shareWord" class="icon-btn" aria-label="Share word" title="Share word">'+icons.share+'</button></div></div><button id="speakWord" class="pronounce">'+icons.sound+' Listen</button><div id="senses">'+renderSenses(6)+'</div>'+(senses.length>6?'<button id="allSenses" class="more">Show all '+senses.length+' meanings</button>':'')+(syn.length?'<div class="synonyms"><div class="section-label">RELATED WORDS</div><div class="chips">'+syn.map(s=>'<button class="chip" data-word="'+esc(s)+'">'+esc(s)+'</button>').join('')+'</div></div>':'');
    revealPanel();
    $('saveWord').onclick=toggleSave;$('shareWord').onclick=share;$('speakWord').onclick=()=>speak(w);
    if($('allSenses')) $('allSenses').onclick=()=>{$('senses').innerHTML=renderSenses(senses.length);$('allSenses').remove()};
  }catch{if(id===request)panel.innerHTML='<div class="section-label">DICTIONARY ENTRY</div><p class="empty">Could not load this entry. Check your connection and try again.</p><button class="more" id="retry">Retry</button>';if($('retry'))$('retry').onclick=()=>showWord(w)}
}
function showMissing(w){
  const near=words.filter(x=>x.startsWith(w.slice(0,Math.min(3,w.length)))).slice(0,12);
  $('mainPanel').innerHTML='<div class="section-label">SEARCH RESULTS</div><h2 class="list-title">No exact match</h2><p class="empty">No entry found for “'+esc(w)+'”. Try another spelling.</p>'+rows(near);
  revealPanel();
}
function rows(list){return '<div class="result-list">'+list.map(w=>'<button class="result-row" data-word="'+esc(w)+'">'+esc(title(w))+'<span>→</span></button>').join('')+'</div>'}
function showSaved(){++request;nav('saved');current='';$('mainPanel').innerHTML='<div class="section-label">YOUR COLLECTION</div><h2 class="list-title">Saved words</h2>'+(saved.length?rows(saved):'<p class="empty">Save a word from its dictionary entry to find it here later.</p>');revealPanel()}
function showBrowse(letter,limit=50){
  ++request;nav('browse');current='';const list=words.filter(w=>w[0]===letter);
  $('mainPanel').innerHTML='<div class="section-label">BROWSE DICTIONARY</div><h2 class="list-title">'+esc(letter.toUpperCase())+'</h2><p class="muted">'+list.length.toLocaleString()+' entries</p>'+rows(list.slice(0,limit))+(list.length>limit?'<button class="more" id="moreWords">Show more</button>':'');
  revealPanel();
  if($('moreWords'))$('moreWords').onclick=()=>showBrowse(letter,limit+50);
}
function route(){
  hideSuggestions();
  const params=new URLSearchParams(location.hash.slice(1));
  if(params.has('saved'))showSaved();
  else if(params.has('letter')&&/^[a-z]$/.test(params.get('letter')))showBrowse(params.get('letter'));
  else {const w=params.get('word')||'eloquent';$('searchInput').value=params.has('word')?w:'';showWord(w.toLowerCase())}
}
document.addEventListener('click',e=>{
  const word=e.target.closest('[data-word]');if(word){openWord(word.dataset.word);return}
  const suggest=e.target.closest('[data-suggest]');if(suggest){openWord(suggest.dataset.suggest);return}
  const letter=e.target.closest('[data-letter]');if(letter){setRoute('letter',letter.dataset.letter);return}
  if(!e.target.closest('.search-area'))hideSuggestions();
});
$('searchForm').onsubmit=e=>{e.preventDefault();const v=$('searchInput').value.trim();if(v)openWord(v)};
$('searchInput').addEventListener('input',suggestions);
$('searchInput').addEventListener('keydown',e=>{
  const buttons=[...$('suggestions').querySelectorAll('button')];
  if(e.key==='Escape'){hideSuggestions();return}
  if(!buttons.length||$('suggestions').hidden)return;
  if(e.key==='ArrowDown'||e.key==='ArrowUp'){
    e.preventDefault();selected=selected<0?(e.key==='ArrowDown'?0:buttons.length-1):(selected+(e.key==='ArrowDown'?1:-1)+buttons.length)%buttons.length;
    buttons.forEach((b,i)=>{
      b.classList.toggle('selected',i===selected);
      b.setAttribute('aria-selected',String(i===selected));
    });
    $('searchInput').setAttribute('aria-activedescendant',buttons[selected].id);
  }else if(e.key==='Enter'&&selected>=0){e.preventDefault();openWord(buttons[selected].dataset.suggest)}
});
$('dictionaryNav').onclick=()=>{if(location.hash)location.hash='';else route()};
$('savedNav').onclick=()=>setRoute('saved','1');
$('alphabet').innerHTML=[...'abcdefghijklmnopqrstuvwxyz'].map(l=>'<button data-letter="'+l+'" aria-label="Browse '+l.toUpperCase()+'">'+l.toUpperCase()+'</button>').join('');
$('dayWord').textContent=title(dayWord);
$('dayOpen').onclick=()=>openWord(dayWord);
getShard(dayWord[0]).then(d=>{if(d[dayWord])$('dayDef').textContent=title(d[dayWord][0].d)}).catch(()=>{});
window.addEventListener('hashchange',route);
window.addEventListener('beforeinstallprompt',e=>{e.preventDefault();installPrompt=e});
$('installBtn').setAttribute('aria-label','Install app');
$('installBtn').onclick=async()=>{if(installPrompt){await installPrompt.prompt();installPrompt=null}else $('installDialog').showModal()};
$('closeDialog').onclick=()=>$('installDialog').close();
window.addEventListener('appinstalled',()=>toast('Wordwell installed'));
const windowsDesktop=/Windows/i.test(navigator.userAgentData?.platform||navigator.userAgent) && matchMedia('(pointer: fine)').matches;
if(windowsDesktop){
  $('desktopCard').hidden=false;
  $('desktopSetup').onclick=()=>$('desktopDialog').showModal();
  $('closeDesktop').onclick=()=>$('desktopDialog').close();
}
if('serviceWorker' in navigator){
  navigator.serviceWorker.register('./sw.js').catch(()=>{});
  navigator.serviceWorker.addEventListener('message',e=>{
    if(e.data.type==='progress')$('offlineBtn').textContent='Saving '+e.data.done+'/'+e.data.total+'…';
    if(e.data.type==='complete'){$('offlineBtn').disabled=false;$('offlineBtn').textContent='Offline dictionary ready';toast('All words are available offline')}
    if(e.data.type==='error'){$('offlineBtn').disabled=false;$('offlineBtn').textContent='Enable offline dictionary';toast('Offline download failed. Check storage and connection.')}
  });
}
$('offlineBtn').onclick=async()=>{
  if(!('serviceWorker' in navigator)){toast('Offline mode requires a supported browser and HTTPS');return}
  try{const reg=await navigator.serviceWorker.ready;const worker=reg.active;if(!worker)throw Error();$('offlineBtn').disabled=true;$('offlineBtn').textContent='Preparing…';worker.postMessage({type:'download'})}catch{toast('Offline mode unavailable')}
};
updateCount();
fetch('./data/index.json').then(r=>{if(!r.ok)throw Error();return r.json()}).then(v=>{words=v;wordSet=new Set(v);route()}).catch(()=>{route();toast('Search index unavailable. Check your connection.')});
