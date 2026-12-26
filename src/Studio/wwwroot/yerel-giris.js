// Yalnızca bu bilgisayarda denerken giriş formunu doldurur, siz "Sign in" düğmesine basarsınız.
// Bilgiyi veren uç canlı ortamda yoktur (Program.cs, YerelGiris). O zaman form boş gelir.
(async () => {
  const yanit = await fetch('yerel-giris').catch(() => null);
  if (!yanit?.ok || !yanit.headers.get('content-type')?.includes('json')) return;
  const { kullaniciAdi, sifre } = await yanit.json();
  const yaz = (kutu, deger) => {
    if (!kutu || kutu.value) return;
    kutu.value = deger;
    kutu.dispatchEvent(new Event('input', { bubbles: true }));
    kutu.dispatchEvent(new Event('change', { bubbles: true }));
  };
  const dolan = new WeakSet();
  const doldur = () => {
    const kutu = document.querySelector('input[type=password][autocomplete=current-password]');
    if (!kutu || dolan.has(kutu) || !location.pathname.startsWith('/login')) return;
    dolan.add(kutu);
    yaz(document.querySelector('input[autocomplete=username]'), kullaniciAdi);
    yaz(kutu, sifre);
  };
  new MutationObserver(doldur).observe(document.getElementById('app'), { childList: true, subtree: true });
  doldur();
})();
