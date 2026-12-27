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
    ${button('tour','Adım adım dene →')}</div>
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
