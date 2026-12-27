'use strict';
const roles = ['Talep Sahibi', 'Satın Alma Uzmanı', 'Üretim Müdürü', 'Satın Alma Müdürü', 'Genel Müdür'];
const names = ['Ayşe', 'Elif', 'Mehmet', 'Murat', 'Zeynep'];
const hints = ['Yeni bir ihtiyaç bildirin.', 'Talebi inceleyin veya teklif açın.', 'Ekibinizin talebini değerlendirin.', 'Tedarikçi teklifini inceleyin.', 'Talepleri ve yüksek tutarlı teklifleri onaylayın.'];
const view = document.querySelector('#view');
const money = new Intl.NumberFormat('tr-TR',{style:'currency',currency:'TRY'});
const records = [];
let role, focusId;
const route = r => !r.vendor ? [1,2,4] : r.price > 50000 ? [3,4] : [3];
const owner = r => r.vendor ? 1 : 0;
const approved = r => r.stage === route(r).length;
const convertible = r => !r.vendor && approved(r) && !records.some(x => x.source === r.id);
function next(r) {
  if (r.stage === -1) return owner(r);
  if (convertible(r)) return 1;
  return route(r)[r.stage];
}
function add(title, price, vendor='', stage=0, source) {
  const r = {title, price, vendor, stage, source, id:records.length+1, history:[]};
  r.history.push(names[owner(r)]+' belgeyi gönderdi.');
  for (const n of route(r).slice(0,stage)) r.history.push(names[n]+' onayladı.');
  records.push(r);
  return r;
}
add('Dizüstü bilgisayar',64500);
add('Atölye aydınlatması',34000,'',1);
add('Yedek motor',76000,'',2);
add('Hidrolik pompa',55000,'',3);
add('Ofis mobilyası',42500,'Örnek Mobilya');
add('Personel koruyucu ekipmanı',84000,'Örnek Teknik',1);

function escapeText(value) {
  return String(value).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
}
const button = (action,label,id='',style='') =>
  `<button type="button" data-action="${action}" data-id="${id}" class="${style}">${label}</button>`;
function start() {
  view.innerHTML = `<div class="hero"><h1>Satın alma sürecini keşfedin</h1>
    <p>Bir talep oluşturun, farklı rollerle onaylayın ve teklifi siparişe dönüştürün. Şifre gerekmez.</p>
    ${button('tour','Adım adım dene →')} <a class="designLink" href="#designer">Akış tasarla ve simüle et →</a></div>
    <h2>Bir rol seçin</h2><div class="grid">${roles.map((name,i)=>button('role',
      `<small>${names[i]} →</small>${name}<span>${hints[i]}</span>`,i,'card')).join('')}</div>`;
}
function card(r) {
  const n = next(r);
  const status = r.stage === -2 ? 'Reddedildi' : r.stage === -1 ? 'Revizyon bekliyor' :
    approved(r) ? (r.vendor ? 'Sipariş oluştu · Simülasyon' : convertible(r) ? 'Teklife hazır' : 'Teklife dönüştü') : 'Onay bekliyor';
  const actions = n === undefined ? '' : n !== role ? button('switch',names[n]+' rolüne geç →',r.id) :
    convertible(r) ? button('convert','Teklife dönüştür',r.id,'primary') :
    r.stage === -1 ? button('edit','Düzenle ve yeniden gönder',r.id,'primary') :
    button('approve','Onayla',r.id,'primary')+button('revise','Revizyon iste',r.id)+button('reject','Reddet',r.id);
  return `<article class="${role===n?'active':''}">
    <small>${r.vendor?'Teklif':'Talep'} #${r.id} · ${status}</small>
    <div class="line"><h3>${escapeText(r.title)}</h3><strong>${money.format(r.price)}</strong></div>
    ${r.vendor?`<p>${escapeText(r.vendor)} · ${r.source?'Talep #'+r.source:'Doğrudan teklif'}</p>`:''}
    ${n===undefined?'':`<p>Sırada ${names[n]} · ${roles[n]}</p><div class="actions">${actions}</div>`}
    <details><summary>İşlem geçmişi</summary><ol>${r.history.map(x=>'<li>'+x+'</li>').join('')}</ol></details>
  </article>`;
}
function dashboard() {
  const ordered = [...records].sort((a,b)=>score(b)-score(a));
  function score(r){ return r.id===focusId?2:Number(next(r)===role); }
  view.innerHTML = `<div class="hero"><h1>Merhaba, ${names[role]}</h1>
    <select aria-label="Rol değiştir">${roles.map((v,i)=>`<option value="${i}" ${i===role?'selected':''}>${v} · ${names[i]}</option>`).join('')}</select>
    <p>${hints[role]} ${role===1||role===3?'50.000 TL üzerindeki teklifler ayrıca genel müdüre gider.':''}</p>
    ${role<2?button('new',role?'+ Doğrudan teklif':'+ Yeni talep'):''}</div>
    <div class="line"><h2>Talep ve teklifler</h2>${button('home','Rol seçimine dön')}</div>
    ${ordered.map(card).join('')}`;
  window.scrollTo(0,0);
}
function editor(old, convert=false, tour=false) {
  const offer = role===1;
  view.innerHTML = `<form><h2>${offer?'Teklif':'Talep'} ${old&&!convert?'revizyonu':'oluştur'}</h2>
    <p>${offer?'50.000 TL üzerindeki teklifler genel müdür onayı da gerektirir.':'Gönderdikten sonra Elif rolüne geçerek talebi onaylayın.'}</p>
    <label>Başlık<input name="title" required pattern=".*\\S.*" maxlength="90" value="${escapeText(old?.title??(tour?'Üretim hattı için kompresör':''))}"></label>
    ${offer?`<label>Tedarikçi<input required name="vendor" maxlength="70" pattern=".*\\S.*" value="${escapeText(old?.vendor||'Örnek Makine')}"></label>`:''}
    <label>Toplam tutar (TL)<input required type="number" min="0.01" step="0.01" max="999999999" name="price" value="${old?.price??(tour?65000:'')}"></label>
    <div class="actions"><button class="primary">Onaya gönder</button>${button('cancel','Vazgeç')}</div></form>`;
  view.querySelector('form').onsubmit = e=>{
    e.preventDefault();
    const data = new FormData(e.target);
    const title=data.get('title').trim(), price=Number(data.get('price')), vendor=data.get('vendor')?.trim()||'';
    if (old&&!convert) {
      Object.assign(old,{title,price,vendor,stage:0});
      old.history.push(names[role]+' düzenleyip tekrar gönderdi.');
      focusId=old.id;
    } else focusId=add(title,price,vendor,0,old?.id).id;
    dashboard();
  };
  window.scrollTo(0,0);
}
view.onchange = e=>{
  if(e.target.matches('select')){role=Number(e.target.value);focusId=null;dashboard();}
};
view.onclick = e=>{
  const el=e.target.closest('button[data-action]');
  if(!el)return;
  const {action,id}=el.dataset;
  const r=records[Number(id)-1];
  if(action==='home')return start();
  if(action==='tour'){role=0;return editor(null,false,true);}
  if(action==='new')return editor();
  if(action==='role'){role=Number(id);focusId=null;}
  if(r && action==='switch'){role=next(r);focusId=r.id;}
  if(r && role===next(r)){
    if(action==='convert' && convertible(r))return editor(r,true);
    if(action==='edit' && r.stage===-1)return editor(r);
    if(['approve','revise','reject'].includes(action) && r.stage>=0 && !approved(r)){
      r.stage=action==='approve'?r.stage+1:action==='revise'?-1:-2;
      r.history.push(names[role]+({approve:' onayladı.',revise:' revizyon istedi.',reject:' reddetti.'})[action]);
      focusId=r.id;
    }
  }
  dashboard();
};
document.querySelector('#reset').onclick=()=>location.reload();
start();

function designer(){
 const panel=document.createElement('section');
 panel.id='designer';
 view.before(panel);
 const templates=()=>[{role:3},{limit:50000,skip:1},{role:4}];
 let steps=templates(),amount=65000,drag=null,at=-1,log=[],done=false;
 function show(){
   const open=location.hash==='#designer';
   view.hidden=!open;panel.hidden=!open;
   if(open)render();
   window.scrollTo(0,0);
 }
 function label(s){return 'limit' in s?'Tutar > '+money.format(s.limit)+' ?':roles[s.role]}
 function render(){
   const run=at>=0;
   const row=(s,i)=>{
     const condition='limit' in s;
     const opts=condition?steps.slice(i+1).map(label).concat('Sipariş'):roles;
     const select=`<select aria-label="${condition?'Hayır bağlantısı':'Onaylayan'} ${i+1}" data-i="${i}" data-key="${condition?'skip':'role'}">${opts.map((v,j)=>`<option value="${j}" ${j===(condition?s.skip:s.role)?'selected':''}>${condition?i+j+2+' · ':''}${v}</option>`).join('')}</select>`;
     return `<div class="node ${i===at?'now':''} ${condition?'branch':''}" data-node="${i}" draggable="${!run}">
     <div class="line"><b class="${run?'':'grip'}">${run?'':'⠿ '}${i+1} · ${condition?'KOŞUL':'ONAY'} ${i===at?' · SIRADAKİ ADIM':''}</b>
     ${run?'':`<div>${i?button('up','↑',i):''}${i<steps.length-1?button('down','↓',i):''}${button('remove','Sil',i)}</div>`}</div>
     ${run?`<strong>${label(s)}</strong>`:condition?`<label>Tutar bu değeri aşıyor mu? (TL)<input required type="number" min="0" max="999999999" step="0.01" value="${s.limit}" data-key="limit" data-i="${i}"></label>`:select}
     ${condition?`<p>Evet → ${i+2} · ${steps[i+1]?label(steps[i+1]):'Sipariş'}</p>Hayır → ${run?(i+2+s.skip)+' · '+opts[s.skip]:select}`:''}</div><div class="arrow">↓</div>`;
   };
   panel.innerHTML=`<div class="hero"><h1>Teklif akışı tasarla</h1><p>Elsa teklif sürecini tarayıcıda modelleyin. Değişiklikler şirket akışını etkilemez.</p><a href="#roles">← Rollere dön</a></div>
   <div class="workspace"><div class="board"><b>● Teklif oluşturuldu</b><div class="arrow">↓</div>${steps.map(row).join('')}<b data-node="${steps.length}">${steps.length+1} · Sipariş oluştu</b></div>
   <div class="tools">
   ${run?'':`<h2>Adım ekle</h2><p>Kartları akışa sürükleyin veya dokunarak ekleyin. Sıralamak için ⠿ simgesinden tutup taşıyın. Sıra değişince koşul bağlantılarını kontrol edin.</p>
   <div class="actions"><button draggable="true" data-action="approval">＋ Onay</button><button draggable="true" data-action="condition">＋ Koşul</button></div>`}
   <h2>Simülasyon</h2><label>Teklif tutarı (TL)<input type="number" id="amount" min="0.01" max="999999999" step="0.01" required value="${amount}" ${run?'disabled':''}></label>
   <div role="status">${log.length?`<ol>${log.map(x=>`<li>${x}</li>`).join('')}</ol>`:''}
   ${run&&!done?`<strong>${at+1} · ${label(steps[at])}</strong>`:''}</div>
   <div class="actions">${run?(done?'':'limit' in steps[at]?button('advance','Koşulu değerlendir','','primary'):button('advance','Onayla','','primary')+button('reject','Reddet'))+button('stop','Düzenle'):button('run','▶ Simülasyonu başlat','','primary')+button('restore','Örnek akış')}</div></div></div>`;
 }
 function change(action,i,j){
   if(at>=0)return;
   if(action==='remove')steps.splice(i,1);
   else if(action==='move')steps.splice(j,0,steps.splice(i,1)[0]);
   else if(action==='restore')steps=templates();
   else if(steps.length>=12)return alert('En fazla 12 adım ekleyebilirsiniz.');
   else steps.splice(j,0,action==='approval'?{role:3}:{limit:50000,skip:1});
   steps.forEach((s,k)=>{if('limit'in s)s.skip=Math.min(s.skip,steps.length-k-1)});
   render();
 }
  // Keep normal scrolling outside the grip. Mouse uses native HTML drag events.
 let touch=null;
 function highlight(){
   const hit=document.elementFromPoint(touch.x,touch.y)?.closest('[data-node]');
   if(touch.target!==hit){
     touch.target?.classList.remove('drop-zone');
     touch.target=hit;
     hit?.classList.add('drop-zone');
   }
 }
 function scrollEdge(){
   if(!touch || !touch.moving)return;
   const y=touch.y;
   if(y<60 || y>innerHeight-60){
     window.scrollBy(0,y<60?-9:9);
     highlight();
   }
   touch.frame=requestAnimationFrame(scrollEdge);
 }
 panel.onpointerdown=e=>{
   const grip=e.target.closest('.grip,.tools [draggable=true]');
   if(!grip || e.pointerType==='mouse' || !e.isPrimary || touch || at>=0)return;
   const source=grip.closest('[draggable=true]');
   touch={id:e.pointerId,source,x:e.clientX,y:e.clientY};
   grip.setPointerCapture(e.pointerId);
 };
 panel.onpointermove=e=>{
   if(touch?.id!==e.pointerId)return;
   if(!touch.moving){
     if(Math.hypot(e.clientX-touch.x,e.clientY-touch.y)<7)return;
     touch.moving=true;
     touch.source.classList.add('moving');
     scrollEdge();
   }
   touch.x=e.clientX;
   touch.y=e.clientY;
   highlight();
 };
 function finishTouch(e){
   if(touch?.id!==e.pointerId)return;
   const {source,target,moving,frame}=touch;
   touch=null;
   cancelAnimationFrame(frame);
   source.classList.remove('moving');
   target?.classList.remove('drop-zone');
   if(!moving)return;
   // A dragged palette button must not also append a step on its synthetic click.
   const suppress=ev=>{ev.preventDefault();ev.stopPropagation()};
   source.addEventListener('click',suppress,{capture:true,once:true});
   setTimeout(()=>source.removeEventListener('click',suppress,true),400);
   if(e.type==='pointerup' && target && source!==target){
     change(source.dataset.action||'move',Number(source.dataset.node),Number(target.dataset.node));
   }
 }
 panel.onpointerup=panel.onpointercancel=panel.onlostpointercapture=finishTouch;
 panel.oncontextmenu=e=>{if(touch)e.preventDefault()};
 panel.ondragstart=e=>{
   if(touch){e.preventDefault();return;}
   const el=e.target.closest('[draggable=true]');
   if(!el)return;
   drag=[el.dataset.action||'move',Number(el.dataset.node)];
   e.dataTransfer.setData('text/plain','step');
 };
 panel.ondragover=e=>{if(drag)e.preventDefault()};
 panel.ondragend=()=>drag=null;
 panel.ondrop=e=>{
   e.preventDefault();
   if(!drag)return;
   const target=e.target.closest('[data-node]');
   const j=target?Number(target.dataset.node):steps.length;
   change(...drag,j);drag=null;
 };
 panel.oninput=e=>{
   const t=e.target;
   if(t.tagName!=='INPUT')return;
   if(t.id==='amount')amount=t.value;
   else steps[t.dataset.i].limit=Number(t.value);
 };
 panel.onchange=e=>{
   const t=e.target;
   if(t.tagName==='SELECT'){steps[t.dataset.i][t.dataset.key]=Number(t.value);render()}
 };
 panel.onclick=e=>{
   const el=e.target.closest('button');
   if(!el)return;
   const a=el.dataset.action,i=Number(el.dataset.id);
   if(a==='run'){
     for(const input of panel.querySelectorAll('input'))if(!input.reportValidity())return;
     if(!steps.some(s=>'role'in s))return alert('En az bir onay adımı ekleyin.');
     at=0;done=false;log=[money.format(amount)+' tutarında teklif'];
   }else if(a==='stop'){at=-1;log=[];done=false}
   else if(a==='advance'||a==='reject'){
     const s=steps[at];
     if(a==='reject'){log.push(label(s)+' reddetti. Sipariş oluşturulmadı.');done=true;at=steps.length}
     else if('limit'in s){
       const yes=Number(amount)>s.limit;
       log.push(label(s)+(yes?' Evet':' Hayır'));
       at+=yes?1:1+s.skip;
     }else{log.push(label(s)+' onayladı.');at++}
     if(!done&&at>=steps.length){log.push('✓ Sipariş oluştu · Simülasyon');done=true}
   }else return change(a==='up'||a==='down'?'move':a,i,a==='up'?i-1:a==='down'?i+1:a==='condition'?Math.max(0,steps.length-1):steps.length);
   render();
   panel.querySelector('.tools').scrollIntoView({block:'nearest'});
 };
 window.addEventListener('hashchange',show);
 show();
}
designer();
