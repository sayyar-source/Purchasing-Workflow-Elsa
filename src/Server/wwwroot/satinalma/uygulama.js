const icerik = document.getElementById('icerik'), secim = document.getElementById('kullanici');
const durumAdi = {
  Onayda: 'Onay bekliyor', Revizede: 'Revizede', NetsisAktariliyor: "Netsis'e aktarılıyor", NetsisHatasi: 'Netsis hatası',
  Onaylandi: 'Onaylandı', Reddedildi: 'Reddedildi', AkisHatasi: 'Akış hatası'
};
let kullanicilar = [], belgeler = [], gorevler = [], sonVeri = '';

const ben = () => Number(secim.value);
const kisi = id => kullanicilar.find(k => k.id === id)?.ad ?? '';
const tl = n => n.toLocaleString('tr-TR', { style: 'currency', currency: 'TRY' });
const zaman = z => new Date(z.endsWith('Z') ? z : z + 'Z').toLocaleString('tr-TR', { dateStyle: 'short', timeStyle: 'short' });

/** Öğe oluşturur. Metinler textContent ile yazıldığı için kullanıcı girdisi HTML olarak çalışmaz. */
function el(ad, ozellik = {}, ...cocuk) {
  const e = document.createElement(ad);
  for (const [k, v] of Object.entries(ozellik)) k in e ? e[k] = v : e.setAttribute(k, v);
  e.append(...cocuk.flat().filter(c => c != null && c !== false));
  return e;
}

async function api(yol, govde) {
  const y = await fetch('/api' + yol, govde === undefined ? {} : {
    method: 'POST', headers: { 'Content-Type': 'application/json', 'X-User-Id': ben() }, body: JSON.stringify(govde)
  });
  if (!y.ok) throw new Error((await y.json().catch(() => ({}))).hata ?? 'İşlem tamamlanamadı. Komut penceresindeki hataya bakın.');
  return y.status === 204 ? null : y.json();
}

/** Düğmeye basılınca işi yapar, hatayı aynı kartın içinde gösterir. */
function gonder(kart, is) {
  return async olay => {
    olay?.preventDefault();
    kart.querySelector('.uyari.anlik')?.remove();
    const dugmeler = [...kart.querySelectorAll('button')];
    dugmeler.forEach(d => d.disabled = true);
    try { await is(); await yenile(true); }
    catch (e) { kart.append(el('p', { className: 'uyari anlik', role: 'alert' }, e.message)); }
    finally { dugmeler.forEach(d => d.disabled = false); }
  };
}

const alan = (etiket, name, value = '', ek = {}) => el('label', { className: ek.tam ? 'tam' : '' }, etiket,
  el('input', { name, value, type: ek.sayi ? 'number' : 'text', required: !ek.istege, ...(ek.sayi ? { min: ek.min ?? '0.01', step: ek.adim ?? '0.01' } : {}) }));

function duzeltme(form, b) {
  const v = Object.fromEntries(new FormData(form));
  return {
    stokKodu: v.stokKodu ?? b.stokKodu, miktar: Number(v.miktar ?? b.miktar), birimFiyat: Number(v.birimFiyat ?? b.birimFiyat),
    cariKodu: v.cariKodu ?? b.cariKodu, aciklama: v.aciklama ?? b.aciklama
  };
}

function gorevAlani(kart, b, g) {
  if (!g.adaylar.includes(ben())) {
    return el('div', { className: 'satir' },
      el('span', {}, `${g.ad}: ${g.adaylar.map(kisi).join(' veya ')} bekleniyor`),
      el('button', { onclick: () => { secim.value = g.adaylar[0]; kullaniciDegisti(); } }, `${kisi(g.adaylar[0])} olarak devam et`));
  }
  const karar = (k, not, d) => api(`/gorevler/${g.id}/karar`, { karar: k, not, duzeltme: d });
  if (g.tur === 'Onay') {
    const not = el('input', { placeholder: 'Açıklama (red ve revizede zorunlu)', ariaLabel: 'Açıklama' });
    const dugme = (yazi, k, sinif) => el('button', { className: sinif, onclick: gonder(kart, () => karar(k, not.value)) }, yazi);
    return el('div', { className: 'kart' }, el('h3', {}, g.ad), not, el('div', { className: 'satir' },
      dugme('Onayla', 'Onayla', 'onay'), dugme('Revize iste', 'Revize', 'revize'), dugme('Reddet', 'Reddet', 'ret')));
  }
  const revize = g.tur === 'Revize', form = el('form', { className: 'form' },
    alan('Stok kodu', 'stokKodu', b.stokKodu),
    b.tur === 'Teklif' && alan('Satıcı cari kodu', 'cariKodu', b.cariKodu),
    revize && alan('Miktar', 'miktar', b.miktar, { sayi: true, min: 1, adim: 1 }),
    revize && alan('Birim fiyat (TL)', 'birimFiyat', b.birimFiyat, { sayi: true }),
    revize && alan('Açıklama', 'aciklama', b.aciklama ?? '', { istege: true, tam: true }),
    el('div', { className: 'satir tam' },
      el('button', { className: 'ana' }, revize ? 'Düzelt ve tekrar gönder' : 'Düzelt ve tekrar dene'),
      !revize && el('button', { type: 'button', className: 'ret', onclick: gonder(kart, () => karar('Vazgeç')) }, 'Vazgeç')));
  form.onsubmit = gonder(kart, () => karar(revize ? 'Tekrar gönderildi' : 'Tekrar dene', null, duzeltme(form, b)));
  return el('div', { className: 'kart' }, el('h3', {}, g.ad), form);
}

function belgeKarti(b) {
  const g = gorevler.find(x => x.belgeId === b.id), sirada = g?.adaylar.includes(ben());
  const kart = el('section', { className: 'kart' + (sirada ? ' sirada' : '') });
  const gecmis = el('details', {}, el('summary', {}, 'Geçmiş'));
  gecmis.ontoggle = async () => {
    if (!gecmis.open) return;
    const liste = await api(`/belgeler/${b.id}/gecmis`);
    gecmis.querySelector('ol')?.remove();
    gecmis.append(el('ol', {}, liste.map(h => el('li', {},
      `${h.adim}: ${h.islem}${h.kullaniciId ? ', ' + kisi(h.kullaniciId) : ''}${h.not ? ` (${h.not})` : ''} `,
      el('span', { className: 'soluk' }, zaman(h.zaman))))));
  };
  kart.append(
    el('div', { className: 'satir' }, el('h3', {}, `${b.tur} ${b.id}: ${b.urun}`),
      el('span', { className: `durum ${b.durum}` }, durumAdi[b.durum]), el('strong', { className: 'sag' }, tl(b.tutar))),
    el('p', { className: 'soluk' }, [`${b.miktar} adet`, b.stokKodu, b.cariKodu && `Satıcı ${b.cariKodu}`, `Açan ${kisi(b.acanId)}`,
      b.durum === 'Onaylandi' && b.netsisNo && `Netsis no ${b.netsisNo}`].filter(Boolean).join(' · ')),
    b.aciklama ? el('p', {}, b.aciklama) : '');
  if (g) kart.append(gorevAlani(kart, b, g));

  const uzman = kullanicilar.find(k => k.id === ben())?.rol === 'SatinAlmaUzmani';
  const teklifVar = belgeler.some(t => t.talepId === b.id && !['Reddedildi', 'AkisHatasi'].includes(t.durum));
  if (b.tur === 'Talep' && b.durum === 'Onaylandi' && !teklifVar) {
    if (uzman) {
      const form = el('form', { className: 'form' }, alan('Satıcı cari kodu', 'cariKodu', '320-001'),
        alan('Birim fiyat (TL)', 'birimFiyat', b.birimFiyat, { sayi: true }), alan('Açıklama', 'aciklama', '', { istege: true }),
        el('button', { className: 'ana' }, 'Teklif aç'));
      form.onsubmit = gonder(kart, async () => {
        const v = Object.fromEntries(new FormData(form));
        await api(`/talepler/${b.id}/teklif`, { ...v, birimFiyat: Number(v.birimFiyat) });
        location.hash = '#teklifler';
      });
      kart.append(form);
    } else kart.append(el('p', { className: 'soluk' }, 'Teklif açmak için kullanıcıyı Elif Çelik veya Can Arslan yapın.'));
  }
  kart.append(gecmis);
  return kart;
}

function talepFormu() {
  const kart = el('details', { className: 'kart' }, el('summary', {}, 'Yeni talep aç'));
  const form = el('form', { className: 'form' }, alan('Ürün', 'urun'), alan('Stok kodu', 'stokKodu', 'STK-003'),
    alan('Miktar', 'miktar', 1, { sayi: true, min: 1, adim: 1 }), alan('Tahmini birim fiyat (TL)', 'birimFiyat', '', { sayi: true }),
    alan('Neden gerekli?', 'aciklama', '', { istege: true, tam: true }), el('button', { className: 'ana' }, 'Talep aç'));
  form.onsubmit = gonder(kart, () => {
    const v = Object.fromEntries(new FormData(form));
    return api('/talepler', { ...v, miktar: Number(v.miktar), birimFiyat: Number(v.birimFiyat) });
  });
  kart.append(form);
  return kart;
}

async function netsisSayfasi() {
  const y = await fetch('/api/sahte-netsis');
  if (!y.ok || !y.headers.get('content-type')?.includes('json'))
    return [el('h2', {}, 'Netsis'), el('p', {}, 'Gerçek Netsis servisi kullanılıyor. Belgeleri Netsis ekranından görebilirsiniz.')];
  const { acik, belgeler: kayitlar } = await y.json();
  const kart = el('section', { className: 'kart' });
  kart.append(el('div', { className: 'satir' },
    el('span', { className: 'durum ' + (acik ? 'Onaylandi' : 'Reddedildi') }, acik ? 'Sahte Netsis açık' : 'Sahte Netsis kapalı'),
    el('span', { className: 'soluk' }, 'Kapatıp bir belgeyi onaylayın, aktarım hatasını ve tekrar denemeyi görün.'),
    el('button', { className: 'sag', onclick: gonder(kart, () => api('/sahte-netsis/' + (acik ? 'kapat' : 'ac'), {})) }, acik ? 'Netsis\'i kapat' : 'Netsis\'i aç')));
  return [el('h2', {}, "Netsis'e yazılanlar"), kart,
    ...kayitlar.map(k => el('section', { className: 'kart' },
      el('div', { className: 'satir' }, el('h3', {}, k.faturaTip === 12 ? 'Satın alma talebi' : 'Satıcı siparişi'), el('span', {}, k.no),
        el('span', { className: 'soluk sag' }, zaman(k.zaman))),
      el('details', {}, el('summary', {}, 'Gönderilen veri'), el('pre', {}, JSON.stringify(JSON.parse(k.govde), null, 2))))),
    kayitlar.length ? '' : el('p', { className: 'bos' }, 'Henüz belge yazılmadı.')];
}

async function ciz() {
  const sayfa = location.hash.slice(1) || 'bekleyen';
  document.querySelectorAll('nav a').forEach(a => a.getAttribute('href') === '#' + sayfa ? a.setAttribute('aria-current', 'page') : a.removeAttribute('aria-current'));
  if (sayfa === 'netsis') return icerik.replaceChildren(...await netsisSayfasi());
  const [baslik, liste, bos] = {
    talepler: ['Talepler', belgeler.filter(b => b.tur === 'Talep'), 'Henüz talep yok.'],
    teklifler: ['Teklifler', belgeler.filter(b => b.tur === 'Teklif'), 'Henüz teklif yok. Onaylanmış bir talepten açabilirsiniz.']
  }[sayfa] ?? ['Sizi bekleyenler', belgeler.filter(b => gorevler.some(g => g.belgeId === b.id && g.adaylar.includes(ben()))), 'Sizi bekleyen iş yok.'];
  icerik.replaceChildren(el('h2', {}, baslik), ...(sayfa === 'talepler' ? [talepFormu()] : []),
    ...liste.map(belgeKarti), liste.length ? '' : el('p', { className: 'bos' }, bos));
}

/** Aktarım arka planda bittiği için ekran kendini yeniler. Yazı yazılırken yenilemez. */
async function yenile(zorla) {
  const veri = await api('/belgeler'), metin = JSON.stringify(veri);
  if (!zorla && (metin === sonVeri || icerik.contains(document.activeElement) || location.hash === '#netsis')) return;
  sonVeri = metin; belgeler = veri.belgeler; gorevler = veri.gorevler;
  await ciz();
}

function kullaniciDegisti() { sessionStorage.setItem('kullanici', secim.value); ciz(); }

async function basla() {
  // İlk açılışta kullanıcılar birkaç saniye içinde eklenir.
  while (!(kullanicilar = await api('/kullanicilar')).length) await new Promise(r => setTimeout(r, 500));
  secim.append(...kullanicilar.map(k => el('option', { value: k.id }, `${k.ad}, ${k.unvan}`)));
  secim.value = sessionStorage.getItem('kullanici') ?? 4;
  secim.onchange = kullaniciDegisti;
  window.onhashchange = ciz;
  await yenile(true);
  setInterval(() => yenile().catch(() => {}), 2000);
}
basla();
