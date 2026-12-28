const CACHE='wordwell-v3';
const SHELL=['./','./index.html','./style.css','./app.js','./manifest.webmanifest','./icon.svg','./icon-192.png','./icon-512.png','./maskable-512.png','./data/index.json','./wordnet-license.txt'];
self.addEventListener('install',event=>event.waitUntil(caches.open(CACHE).then(c=>c.addAll(SHELL.map(url=>new Request(new URL(url,self.location.href),{cache:'reload'})))).then(()=>self.skipWaiting())));
self.addEventListener('activate',event=>event.waitUntil(caches.keys().then(keys=>Promise.all(keys.filter(k=>k.startsWith('wordwell-')&&k!==CACHE).map(k=>caches.delete(k)))).then(()=>self.clients.claim())));
self.addEventListener('fetch',event=>{
  if(event.request.method!=='GET'||new URL(event.request.url).origin!==self.location.origin)return;
  event.respondWith((async()=>{
    const cache=await caches.open(CACHE);
    if(event.request.mode==='navigate'){
      try{return await fetch(event.request)}catch{return (await cache.match('./index.html'))||Response.error()}
    }
    const hit=await cache.match(event.request);if(hit)return hit;
    const response=await fetch(event.request);
    if(response.ok)await cache.put(event.request,response.clone());
    return response;
  })());
});
self.addEventListener('message',event=>{
  if(event.data.type!=='download')return;
  event.waitUntil((async()=>{
    const client=event.source;
    try{
      const cache=await caches.open(CACHE), letters=[...'abcdefghijklmnopqrstuvwxyz'];
      let done=0;
      for(const letter of letters){
        const url='./data/'+letter+'.json';
        if(!(await cache.match(url)))await cache.add(url);
        client.postMessage({type:'progress',done:++done,total:letters.length});
      }
      client.postMessage({type:'complete'});
    }catch{client.postMessage({type:'error'})}
  })());
});
